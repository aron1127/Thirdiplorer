using System;
using System.IO;
using System.Threading.Tasks;
using Thirdiplorer.Services.FileSystem;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class DriveMonitorTests
    {
        /// <summary>
        /// 만들 때는 드라이브를 읽지 않는다(끊긴 네트워크 드라이브가 창 뜨기를 늦추지 않게).
        /// 시작하면 곧바로 백그라운드에서 읽고 알린다 — 첫 주기(2초)를 기다리지 않는다.
        /// </summary>
        [Fact]
        public async Task FirstScanRunsInBackgroundRightAfterStart()
        {
            using DriveMonitor monitor = new DriveMonitor();

            Assert.Empty(monitor.ReadyDrives);

            TaskCompletionSource<bool> changed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            monitor.DrivesChanged += (sender, e) => changed.TrySetResult(true);

            monitor.Start();

            Task finished = await Task.WhenAny(changed.Task, Task.Delay(TimeSpan.FromSeconds(1.5)));

            Assert.Same(changed.Task, finished);

            string systemDrive = Path.GetPathRoot(Environment.SystemDirectory)!;
            Assert.Contains(monitor.ReadyDrives, drive => string.Equals(drive, systemDrive, StringComparison.OrdinalIgnoreCase));
        }
    }
}
