using System;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Xunit;

namespace Thirdiplorer.Tests.Support
{
    /// <summary>
    /// 테스트 본문을 WPF의 UI 스레드처럼 돌린다 — STA 스레드 하나에 Dispatcher를 두고,
    /// <c>await</c> 뒷부분과 <see cref="Progress{T}"/> 콜백이 모두 그 스레드로 돌아오게 한다.
    ///
    /// ViewModel은 "화면을 만지는 코드는 UI 스레드에서 돈다"를 전제로 쓰였다. xUnit의 기본 환경에서는
    /// await 뒷부분이 스레드 풀 여기저기서 이어져, 목록 보기(CollectionView)가 다른 스레드의 변경을 거부하는 등
    /// 실제 앱에서는 일어나지 않는 일이 생긴다.
    /// </summary>
    internal static class UiThread
    {
        private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(15);

        public static void Run(Func<Task> test)
        {
            ExceptionDispatchInfo? failure = null;

            Thread thread = new Thread(() =>
            {
                Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));

                try
                {
                    Task task = test();
                    DispatcherFrame frame = new DispatcherFrame();

                    // 본문이 끝날 때까지 메시지 펌프를 돌린다. 그동안 await 뒷부분이 이 스레드에서 이어진다.
                    task.ContinueWith(finished => frame.Continue = false, TaskScheduler.Default);
                    Dispatcher.PushFrame(frame);

                    task.GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    failure = ExceptionDispatchInfo.Capture(ex);
                }
                finally
                {
                    dispatcher.InvokeShutdown();
                }
            });

            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            failure?.Throw();
        }

        /// <summary>
        /// 조건이 참이 될 때까지 기다린다. 사용자 조작은 <c>async void</c>로 돌아 끝을 기다릴 Task가 없으므로
        /// 결과가 화면 상태에 나타날 때까지 지켜본다. <see cref="Run"/> 안에서 부른다.
        /// </summary>
        public static async Task WaitAsync(Func<bool> condition, string what)
        {
            Stopwatch clock = Stopwatch.StartNew();

            while (!condition())
            {
                Assert.True(clock.Elapsed < WaitLimit, "기다리던 일이 일어나지 않았습니다: " + what);
                await Task.Delay(10);
            }
        }
    }
}
