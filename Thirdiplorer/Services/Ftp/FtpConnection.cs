using System;
using System.Threading;
using System.Threading.Tasks;
using FluentFTP;
using Thirdiplorer.Common;

namespace Thirdiplorer.Services.Ftp
{
    /// <summary>
    /// 서버와의 연결 하나를 열고 · 살아 있는지 확인하고 · 닫는다.
    /// <b>스레드 안전하지 않다</b>(<see cref="AsyncFtpClient"/>가 그렇다). 한 번에 한 조작만 이것을 쓰도록
    /// 부르는 쪽이 직렬화한다.
    /// </summary>
    internal sealed class FtpConnection
    {
        /// <summary>
        /// 접속 제한 시간. FluentFTP의 기본값(0 = OS에 맡김)은 응답 없는 주소에서 20초 넘게 기다린다.
        /// </summary>
        private const int ConnectTimeoutMilliseconds = 15000;

        /// <summary><see cref="AsyncFtpClient.IsStillConnected"/>가 NOOP 응답을 기다리는 시간.</summary>
        private const int AliveCheckMilliseconds = 10000;

        private AsyncFtpClient? _client;

        /// <summary>
        /// 로그인 정보로 접속한다. 이미 열려 있던 연결은 먼저 닫는다.
        /// 실패하면 예외를 올리고 "접속 안 됨" 상태로 남는다 — 이전 서버로 계속 조작하지 않게 하기 위해서다.
        /// </summary>
        public async Task OpenAsync(string host, int port, string user, string password, CancellationToken cancellationToken)
        {
            Close();

            // 끊긴 연결을 다시 붙일 때도 이 자격 증명을 쓴다.
            AsyncFtpClient client = new AsyncFtpClient(host, user, password, port);

            try
            {
                client.Config.ConnectTimeout = ConnectTimeoutMilliseconds;

                // 닫을 때 QUIT 왕복을 기다리지 않는다. 응답 없는 서버에서 창 닫기가 멈추지 않게 한다.
                client.Config.DisconnectWithQuit = false;

                await client.Connect(cancellationToken);
            }
            catch
            {
                client.Dispose();
                throw;
            }

            _client = client;
        }

        /// <summary>
        /// 조작에 쓸 연결. 아직 접속하지 않았으면 예외를 던지고, 끊겨 있으면 다시 붙인다.
        /// <see cref="AsyncFtpClient.IsStillConnected"/>는 NOOP를 보내 서버의 유휴 끊김까지 확인한다.
        /// </summary>
        public async Task<AsyncFtpClient> GetAsync(CancellationToken cancellationToken)
        {
            AsyncFtpClient? client = _client;

            if (client == null)
                throw new InvalidOperationException("FTP 서버에 접속하지 않았습니다.");

            if (!await client.IsStillConnected(AliveCheckMilliseconds, cancellationToken))
                await client.Connect(cancellationToken);

            return client;
        }

        /// <summary>
        /// 취소된 전송 뒤에 연결을 새로 붙인다. 중간에 끊긴 데이터 채널의 응답이 제어 연결에 남아
        /// 다음 명령이 엉키는 것을 막는다(내려받기를 취소한 직후의 목록 읽기가 실패하는 것을 실측했다).
        /// 뒷정리 단계라 취소 토큰을 받지 않는다.
        /// </summary>
        public async Task ResetAsync()
        {
            AsyncFtpClient? client = _client;

            if (client == null)
                return;

            try
            {
                await client.Disconnect(CancellationToken.None);
            }
            catch (Exception ex)
            {
                // 이미 망가진 연결을 끊는 중의 예외. 다시 붙이는 것이 목적이므로 기록만 한다.
                AppLog.Trace(ex);
            }

            await client.Connect(CancellationToken.None);
        }

        public void Close()
        {
            AsyncFtpClient? client = _client;
            _client = null;

            if (client == null)
                return;

            try
            {
                client.Dispose();
            }
            catch (Exception ex)
            {
                // 이미 끊어진 소켓을 닫는 중의 예외. 닫는 것이 목적이므로 기록만 한다.
                AppLog.Trace(ex);
            }
        }
    }
}
