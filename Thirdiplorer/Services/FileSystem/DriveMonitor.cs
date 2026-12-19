using System;
using System.Collections.Generic;
using System.IO;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Services.FileSystem
{
    /// <summary>
    /// 드라이브 목록을 2초마다 다시 읽어 바뀌면 알린다.
    ///
    /// 장치 변경 창 메시지(WM_DEVICECHANGE)를 받으려면 서비스가 창을 알아야 하므로 주기적으로 읽는다(<see cref="ChangePoll{T}"/>).
    /// 읽기(<see cref="DriveInfo.IsReady"/>는 연결이 끊긴 네트워크 드라이브에서 몇 초 걸린다)는 백그라운드에서 하고,
    /// 알림은 <see cref="Start"/>를 부른 스레드로 돌아와서 한다.
    /// 첫 읽기도 백그라운드다 — 동기로 읽으면 끊긴 네트워크 드라이브 하나 때문에 창이 몇 초 늦게 뜬다.
    /// 그래서 <see cref="ReadyDrives"/>는 빈 목록으로 시작하고, 첫 읽기가 끝나면 <see cref="DrivesChanged"/>로 알린다.
    /// </summary>
    public sealed class DriveMonitor : IDriveMonitor, IDisposable
    {
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

        private readonly ChangePoll<IReadOnlyList<string>> _poll;

        public DriveMonitor()
        {
            _poll = new ChangePoll<IReadOnlyList<string>>(Interval, ReadyDrives, Scan, SameDrives, OnDrivesRead);
        }

        public IReadOnlyList<string> ReadyDrives { get; private set; } = Array.Empty<string>();

        public event EventHandler? DrivesChanged;

        public void Start()
        {
            _poll.Start();
        }

        public void Dispose()
        {
            _poll.Dispose();
        }

        private void OnDrivesRead(IReadOnlyList<string> ready)
        {
            ReadyDrives = ready;
            DrivesChanged?.Invoke(this, EventArgs.Empty);
        }

        private static IReadOnlyList<string> Scan()
        {
            List<string> ready = new List<string>();
            DriveInfo[] drives;

            try
            {
                drives = DriveInfo.GetDrives();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // 2초마다 도는 읽기다. 같은 실패가 되풀이될 수 있어 파일에는 남기지 않는다.
                AppLog.Trace(ex);

                return ready;
            }

            foreach (DriveInfo drive in drives)
            {
                // 매체가 없는 광학·카드 드라이브는 읽으려 하면 오래 기다리거나 실패하므로 올리지 않는다.
                if (drive.IsReady)
                    ready.Add(drive.Name);
            }

            ready.Sort(StringComparer.OrdinalIgnoreCase);

            return ready;
        }

        private static bool SameDrives(IReadOnlyList<string> a, IReadOnlyList<string> b)
        {
            if (a.Count != b.Count)
                return false;

            for (int i = 0; i < a.Count; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        }
    }
}
