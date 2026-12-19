using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Models;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>
    /// FTP 서버와의 통신. 네트워크 일만 하고 화면·설정·안내는 모른다 — 그것은 ViewModel의 몫이다.
    ///
    /// 모든 메서드는 백그라운드에서 돌고, 실패하면 예외를 그대로 올린다. 취소되면 <see cref="OperationCanceledException"/>이다.
    /// 연결 하나를 세션 내내 공유하므로 <b>한 번에 한 호출만</b> 해야 한다(부르는 쪽이 직렬화한다).
    /// </summary>
    public interface IFtpService
    {
        /// <summary>
        /// 서버에 접속하고, 로그인 직후 서버가 보여주는 폴더(작업 폴더)의 경로를 돌려준다.
        /// 접속은 그 뒤로 유지되고, 끊기면 다음 호출에서 다시 붙는다.
        /// 비밀번호는 클라이언트로 넘어가고 서비스에는 남지 않는다.
        /// </summary>
        Task<string> ConnectAsync(string host, int port, string user, string password, CancellationToken cancellationToken = default);

        /// <summary>유지하던 연결을 닫는다. 접속한 적이 없으면 아무 일도 하지 않는다.</summary>
        void Disconnect();

        /// <summary>서버 폴더의 목록을 읽는다.</summary>
        Task<IReadOnlyList<FtpEntry>> ListAsync(string remotePath, CancellationToken cancellationToken = default);

        /// <summary>그 경로에 파일이나 폴더가 있는지.</summary>
        Task<bool> ExistsAsync(string remotePath, CancellationToken cancellationToken = default);

        /// <summary>서버에 폴더를 만든다(상위 폴더까지). 이미 있으면 그대로 둔다.</summary>
        Task CreateDirectoryAsync(string remotePath, CancellationToken cancellationToken = default);

        /// <summary>
        /// 로컬 파일을 서버로 올린다(있으면 덮어쓴다). 성공하면 true.
        /// 도중에 취소되면 서버에 남은 반쪽 파일을 지운다.
        /// </summary>
        /// <param name="progress">지금까지 보낸 바이트. 전송 스레드에서 불린다.</param>
        Task<bool> UploadFileAsync(string localPath, string remotePath, IProgress<long>? progress, CancellationToken cancellationToken = default);

        /// <summary>
        /// 서버 파일을 내려받는다(있으면 덮어쓴다). 성공하면 true.
        /// 임시 이름으로 받아 끝나면 바꿔 끼운다 — 도중에 실패하거나 취소돼도 원래 파일은 그대로이고 임시 파일은 지운다.
        /// </summary>
        /// <param name="progress">지금까지 받은 바이트. 전송 스레드에서 불린다.</param>
        Task<bool> DownloadFileAsync(string remotePath, string localPath, IProgress<long>? progress, CancellationToken cancellationToken = default);

        /// <summary>파일을 지우거나, 폴더면 안의 내용까지 함께 지운다.</summary>
        Task DeleteAsync(string remotePath, bool isDirectory, CancellationToken cancellationToken = default);

        /// <summary>이름을 바꾼다.</summary>
        Task RenameAsync(string remotePath, string newRemotePath, CancellationToken cancellationToken = default);
    }
}
