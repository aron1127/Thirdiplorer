using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.ViewModels.Sharing;

namespace Thirdiplorer.Tests.Support
{
    /// <summary>
    /// 메모리 안의 FTP 서버. 폴더 · 파일 경로만 들고 있고, 실패 · 취소를 일부러 일으킬 수 있다.
    /// </summary>
    internal sealed class FakeFtpService : IFtpService
    {
        private readonly object _gate = new object();

        public HashSet<string> Directories { get; } = new HashSet<string> { "/" };

        public Dictionary<string, long> Files { get; } = new Dictionary<string, long>();

        public string StartPath { get; set; } = "/";

        public Exception? ConnectError { get; set; }

        /// <summary>목록을 읽으면 권한 오류가 나는 폴더.</summary>
        public HashSet<string> BrokenFolders { get; } = new HashSet<string>();

        /// <summary>올리면 실패하는 서버 경로.</summary>
        public HashSet<string> FailingUploads { get; } = new HashSet<string>();

        /// <summary>대소문자를 가리지 않는 서버처럼 있는지 답한다.</summary>
        public bool CaseInsensitive { get; set; }

        /// <summary>파일을 옮기기 직전에 불린다(취소를 거는 데 쓴다).</summary>
        public Action<string>? BeforeTransfer { get; set; }

        public List<string> Uploaded { get; } = new List<string>();

        public List<string> Downloaded { get; } = new List<string>();

        public List<string> Deleted { get; } = new List<string>();

        public List<(string From, string To)> Renamed { get; } = new List<(string From, string To)>();

        public bool Disconnected { get; private set; }

        /// <summary>
        /// 넣어 두면 접속이 이것이 끝날 때까지 기다린다(응답 없는 서버 흉내). 기다리는 동안 취소하면 취소로 끝난다.
        /// </summary>
        public TaskCompletionSource<bool>? ConnectGate { get; set; }

        /// <summary>서버가 알려 주는 수정 시각. 넣지 않은 경로는 모르는 것(null)으로 돌려준다.</summary>
        public Dictionary<string, DateTime> ModifiedTimes { get; } = new Dictionary<string, DateTime>();

        public async Task<string> ConnectAsync(string host, int port, string user, string password, CancellationToken cancellationToken = default)
        {
            TaskCompletionSource<bool>? gate = ConnectGate;

            if (gate != null)
            {
                using (cancellationToken.Register(() => gate.TrySetCanceled(cancellationToken)))
                {
                    await gate.Task;
                }
            }

            if (ConnectError != null)
                throw ConnectError;

            Disconnected = false;

            return StartPath;
        }

        public void Disconnect()
        {
            Disconnected = true;
        }

        public Task<IReadOnlyList<FtpEntry>> ListAsync(string remotePath, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (BrokenFolders.Contains(remotePath))
                return Task.FromException<IReadOnlyList<FtpEntry>>(new FtpReplyException("550", "Permission denied."));

            List<FtpEntry> entries = new List<FtpEntry>();

            lock (_gate)
            {
                foreach (string directory in Directories.Where(d => d != "/" && SharingViewModel.ParentOf(d) == remotePath))
                {
                    entries.Add(new FtpEntry { Name = directory.Substring(directory.LastIndexOf('/') + 1), Kind = FileEntryKind.Directory, FullPath = directory });
                }

                foreach (KeyValuePair<string, long> file in Files.Where(f => SharingViewModel.ParentOf(f.Key) == remotePath))
                {
                    entries.Add(new FtpEntry
                    {
                        Name = file.Key.Substring(file.Key.LastIndexOf('/') + 1),
                        Kind = FileEntryKind.File,
                        FullPath = file.Key,
                        SizeBytes = file.Value,
                        Modified = ModifiedTimes.TryGetValue(file.Key, out DateTime modified) ? modified : (DateTime?)null
                    });
                }
            }

            return Task.FromResult<IReadOnlyList<FtpEntry>>(entries);
        }

        public Task<bool> ExistsAsync(string remotePath, CancellationToken cancellationToken = default)
        {
            StringComparer comparer = CaseInsensitive ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

            lock (_gate)
            {
                return Task.FromResult(Directories.Contains(remotePath, comparer) || Files.Keys.Contains(remotePath, comparer));
            }
        }

        public Task CreateDirectoryAsync(string remotePath, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                for (string? path = remotePath; path != null; path = SharingViewModel.ParentOf(path))
                {
                    Directories.Add(path);
                }
            }

            return Task.CompletedTask;
        }

        public Task<bool> UploadFileAsync(string localPath, string remotePath, IProgress<long>? progress, CancellationToken cancellationToken = default)
        {
            BeforeTransfer?.Invoke(remotePath);
            cancellationToken.ThrowIfCancellationRequested();

            if (FailingUploads.Contains(remotePath))
                return Task.FromException<bool>(new FtpReplyException("553", "Could not create file."));

            long length = new FileInfo(localPath).Length;

            lock (_gate)
            {
                Files[remotePath] = length;
                Uploaded.Add(remotePath);
            }

            progress?.Report(length);

            return Task.FromResult(true);
        }

        public Task<bool> DownloadFileAsync(string remotePath, string localPath, IProgress<long>? progress, CancellationToken cancellationToken = default)
        {
            BeforeTransfer?.Invoke(remotePath);
            cancellationToken.ThrowIfCancellationRequested();

            File.WriteAllText(localPath, remotePath);

            lock (_gate)
            {
                Downloaded.Add(remotePath);
            }

            return Task.FromResult(true);
        }

        public Task DeleteAsync(string remotePath, bool isDirectory, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                Deleted.Add(remotePath);
                Files.Remove(remotePath);
                Directories.Remove(remotePath);
            }

            return Task.CompletedTask;
        }

        public Task RenameAsync(string remotePath, string newRemotePath, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                Renamed.Add((remotePath, newRemotePath));

                if (Files.Remove(remotePath, out long size))
                    Files[newRemotePath] = size;
            }

            return Task.CompletedTask;
        }
    }
}
