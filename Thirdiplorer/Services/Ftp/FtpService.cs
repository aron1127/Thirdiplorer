using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FluentFTP;
using FluentFTP.Exceptions;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Services.Ftp
{
    /// <summary>
    /// FTP 접속·목록·업로드·다운로드·폴더 만들기·이름 변경·삭제. 네트워크 일은 전부 스레드 풀에서 한다.
    /// 연결은 <see cref="FtpConnection"/>이 조작마다 살아 있는지 확인하고, 끊겨 있으면 다시 붙인다.
    /// 앱이 끝날 때 DI 컨테이너가 <see cref="Dispose"/>를 불러 연결을 닫는다.
    /// </summary>
    public sealed class FtpService : IFtpService, IDisposable
    {
        private readonly FtpConnection _connection = new FtpConnection();

        public Task<string> ConnectAsync(string host, int port, string user, string password, CancellationToken cancellationToken = default)
        {
            return Run(async () =>
            {
                await _connection.OpenAsync(host, port, user, password, cancellationToken);

                AsyncFtpClient client = await _connection.GetAsync(cancellationToken);
                string directory = await client.GetWorkingDirectory(cancellationToken);

                return string.IsNullOrEmpty(directory) ? "/" : directory;
            });
        }

        public void Disconnect()
        {
            _connection.Close();
        }

        public void Dispose()
        {
            Disconnect();
        }

        public Task<IReadOnlyList<FtpEntry>> ListAsync(string remotePath, CancellationToken cancellationToken = default)
        {
            return Run<IReadOnlyList<FtpEntry>>(async () =>
                await FtpListingReader.ReadAsync(await _connection.GetAsync(cancellationToken), remotePath, cancellationToken));
        }

        public Task<bool> ExistsAsync(string remotePath, CancellationToken cancellationToken = default)
        {
            return Run(async () =>
            {
                AsyncFtpClient client = await _connection.GetAsync(cancellationToken);

                return await client.FileExists(remotePath, cancellationToken) || await client.DirectoryExists(remotePath, cancellationToken);
            });
        }

        public Task CreateDirectoryAsync(string remotePath, CancellationToken cancellationToken = default)
        {
            return Run(async () =>
            {
                AsyncFtpClient client = await _connection.GetAsync(cancellationToken);

                await client.CreateDirectory(remotePath, true, cancellationToken);
            });
        }

        public Task<bool> UploadFileAsync(string localPath, string remotePath, IProgress<long>? progress, CancellationToken cancellationToken = default)
        {
            return Run(async () =>
            {
                AsyncFtpClient client = await _connection.GetAsync(cancellationToken);
                ByteProgress reporter = new ByteProgress(progress);

                try
                {
                    FtpStatus status = await client.UploadFile(localPath, remotePath, FtpRemoteExists.Overwrite, false, FtpVerify.None, reporter, cancellationToken);

                    return status == FtpStatus.Success;
                }
                catch (OperationCanceledException)
                {
                    await ResetQuietlyAsync();

                    // 보내기 시작한 뒤에만 지운다. 시작 전이면 서버의 파일은 원래 것 그대로다.
                    if (reporter.Started)
                        await DeleteQuietlyAsync(remotePath);

                    throw;
                }
            });
        }

        public Task<bool> DownloadFileAsync(string remotePath, string localPath, IProgress<long>? progress, CancellationToken cancellationToken = default)
        {
            return Run(async () =>
            {
                AsyncFtpClient client = await _connection.GetAsync(cancellationToken);

                // 같은 폴더의 임시 이름으로 받고 다 받은 뒤에 바꿔 끼운다. 제자리에 받으면 도중에 끊겼을 때
                // 덮어쓰기로 한 원래 파일까지 잃는다. 난수는 사용자의 "x.partial" 파일과 겹치지 않게 붙인다.
                string temporary = string.Format("{0}.{1}.partial", localPath, Guid.NewGuid().ToString("N").Substring(0, 8));

                try
                {
                    FtpStatus status = await client.DownloadFile(temporary, remotePath, FtpLocalExists.Overwrite, FtpVerify.None, new ByteProgress(progress), cancellationToken);

                    if (status != FtpStatus.Success)
                    {
                        DeleteLocalQuietly(temporary);

                        return false;
                    }

                    File.Move(temporary, localPath, true);

                    return true;
                }
                catch (Exception ex)
                {
                    DeleteLocalQuietly(temporary);

                    if (ex is OperationCanceledException)
                        await ResetQuietlyAsync();

                    throw;
                }
            });
        }

        public Task DeleteAsync(string remotePath, bool isDirectory, CancellationToken cancellationToken = default)
        {
            return Run(async () =>
            {
                AsyncFtpClient client = await _connection.GetAsync(cancellationToken);

                if (isDirectory)
                {
                    await client.DeleteDirectory(remotePath, cancellationToken);
                }
                else
                {
                    await client.DeleteFile(remotePath, cancellationToken);
                }
            });
        }

        public Task RenameAsync(string remotePath, string newRemotePath, CancellationToken cancellationToken = default)
        {
            return Run(async () =>
            {
                AsyncFtpClient client = await _connection.GetAsync(cancellationToken);

                await client.Rename(remotePath, newRemotePath, cancellationToken);
            });
        }

        // ================= 스레드 풀 · 예외 바꾸기 =================

        /// <summary>
        /// 조작 하나를 스레드 풀에서 돌리고, 서버가 거절한 것(4xx · 5xx)은 <see cref="FtpReplyException"/>으로 바꿔 올린다.
        /// 부르는 쪽(ViewModel)이 FluentFTP의 타입이나 예외 문구에 기대지 않게 하는 경계다.
        /// </summary>
        private static Task<T> Run<T>(Func<Task<T>> operation)
        {
            return Task.Run(async () =>
            {
                try
                {
                    return await operation();
                }
                catch (Exception ex) when (!(ex is OperationCanceledException) && FindReply(ex) is FtpReplyException reply)
                {
                    throw reply;
                }
            });
        }

        private static Task Run(Func<Task> operation)
        {
            return Run(async () =>
            {
                await operation();

                return true;
            });
        }

        /// <summary>
        /// 예외(또는 그 안쪽 예외) 가운데 서버 응답을 찾아 바꾼다. 없으면 null.
        /// FluentFTP는 올리기 · 내려받기의 실패를 "See InnerException" 문구의 예외로 한 번 감싸 올리므로 안쪽까지 본다.
        /// </summary>
        internal static FtpReplyException? FindReply(Exception exception)
        {
            for (Exception? current = exception; current != null; current = current.InnerException)
            {
                if (current is FtpCommandException command)
                    return new FtpReplyException(command.CompletionCode ?? string.Empty, ReplyText(command), exception);
            }

            return null;
        }

        /// <summary>
        /// 서버가 보낸 문구. FluentFTP는 <c>Message</c>를 "Code: 550 Message: No such file" 꼴로 돌려주므로(실측) 앞머리를 뗀다.
        /// 코드는 문구가 아니라 <c>CompletionCode</c>에서 얻으므로, 이 모양이 바뀌어도 문구가 길어질 뿐 코드는 맞는다.
        /// </summary>
        private static string ReplyText(FtpCommandException command)
        {
            string message = command.Message ?? string.Empty;
            string prefix = string.Format("Code: {0} Message: ", command.CompletionCode);

            return (message.StartsWith(prefix, StringComparison.Ordinal) ? message.Substring(prefix.Length) : message).Trim();
        }

        // ================= 뒷정리 =================

        /// <summary>
        /// 취소 뒤 연결을 새로 붙인다. 실패해도(서버가 사라짐 등) 취소로 끝난 것은 그대로 알려야 하므로 기록만 한다 —
        /// 다음 조작이 다시 붙어 보고, 안 되면 그때 실패를 알린다.
        /// </summary>
        private async Task ResetQuietlyAsync()
        {
            try
            {
                await _connection.ResetAsync();
            }
            catch (Exception ex)
            {
                AppLog.Warn(ex);
            }
        }

        /// <summary>취소된 업로드의 반쪽 파일을 지운다. 뒷정리라 실패해도 기록만 한다.</summary>
        private async Task DeleteQuietlyAsync(string remotePath)
        {
            try
            {
                AsyncFtpClient client = await _connection.GetAsync(CancellationToken.None);

                await client.DeleteFile(remotePath, CancellationToken.None);
            }
            catch (Exception ex)
            {
                AppLog.Warn(ex);
            }
        }

        private static void DeleteLocalQuietly(string localPath)
        {
            try
            {
                File.Delete(localPath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppLog.Warn(ex);
            }
        }

        /// <summary>
        /// FluentFTP의 진행 보고를 바이트 수로 바꿔 넘기고, 전송이 시작됐는지 기억한다.
        /// 전송 스레드에서 바로 부르므로 <see cref="Progress{T}"/>처럼 한 번 더 옮기지 않는다.
        /// </summary>
        private sealed class ByteProgress : IProgress<FtpProgress>
        {
            private readonly IProgress<long>? _target;

            public ByteProgress(IProgress<long>? target)
            {
                _target = target;
            }

            public bool Started { get; private set; }

            public void Report(FtpProgress value)
            {
                Started = true;
                _target?.Report(value.TransferredBytes);
            }
        }
    }
}
