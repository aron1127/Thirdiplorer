using System.Threading;
using Thirdiplorer.Common;
using Thirdiplorer.ViewModels;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class StatusViewModelTests
    {
        [Fact]
        public void IdleTextShowsUntilProgressAndComesBackAfterIt()
        {
            StatusViewModel status = new StatusViewModel();

            status.SetIdleText("3 Items");
            Assert.Equal("3 Items", status.Text);

            status.ShowProgress("복사 중 1/2  a.txt");
            Assert.Equal("복사 중 1/2  a.txt", status.Text);

            status.ClearProgress();
            Assert.Equal("3 Items", status.Text);
        }

        /// <summary>알림은 곧이어 목록을 다시 읽어도(평소 문구가 바뀌어도) 가려지지 않는다.</summary>
        [Fact]
        public void NoticeSurvivesAListReloadAndAFinishedProgress()
        {
            StatusViewModel status = new StatusViewModel();
            status.SetIdleText("3 Items");

            status.ShowNotice("1개 항목을 복사했습니다");
            status.SetIdleText("4 Items");
            Assert.Equal("1개 항목을 복사했습니다", status.Text);

            status.ShowProgress("휴지통으로 보내는 중  a.txt");
            status.ClearProgress();
            Assert.Equal("1개 항목을 복사했습니다", status.Text);
        }

        [Fact]
        public void NewIdleTextReplacesProgressLeftOnScreen()
        {
            StatusViewModel status = new StatusViewModel();

            status.ShowProgress("Loading...");
            status.SetIdleText("0 Items");

            Assert.Equal("0 Items", status.Text);
        }
    }

    public class ReportThrottleTests
    {
        [Fact]
        public void OnlyOneReportPassesPerIntervalUnlessForced()
        {
            ReportThrottle throttle = new ReportThrottle();

            Assert.True(throttle.TryPass(false));
            Assert.False(throttle.TryPass(false));
            Assert.True(throttle.TryPass(true));
            Assert.False(throttle.TryPass(false));

            Thread.Sleep(ReportThrottle.IntervalMilliseconds * 2);

            Assert.True(throttle.TryPass(false));
        }
    }
}
