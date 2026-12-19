using System;
using System.Threading;
using System.Threading.Tasks;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 일을 <b>STA 스레드</b>에서 하고 결과를 <see cref="Task{T}"/>로 돌려준다.
    ///
    /// <b>왜 <c>Task.Run</c>이면 안 되는가.</b> 스레드 풀 스레드는 MTA다. 셸 아이콘을 꺼내는
    /// <c>Icon.ExtractAssociatedIcon</c>은 확장자에 따라 셸 확장(COM)을 거치는데, 그중 일부
    /// (예: <c>.url</c>)는 MTA에서 실패하고 조용히 일반 문서 아이콘으로 떨어진다.
    /// 휴지통으로 보내기(<c>SHFileOperation</c>)도 같은 이유로 STA에서 한다.
    ///
    /// 조작 한 번에 스레드 하나를 만든다. 사람이 누르는 속도로만 생기므로 풀을 쓸 필요가 없다.
    /// </summary>
    internal static class StaTask
    {
        public static Task<T> Run<T>(Func<T> work)
        {
            // RunContinuationsAsynchronously가 없으면 await 뒷부분이 이 STA 스레드에서
            // 그대로 이어질 수 있다. 화면을 만지는 코드가 UI 스레드로 확실히 돌아가게 한다.
            TaskCompletionSource<T> completion =
                new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

            Thread thread = new Thread(() =>
            {
                try
                {
                    completion.SetResult(work());
                }
                catch (OperationCanceledException)
                {
                    completion.SetCanceled();
                }
                catch (Exception ex)
                {
                    completion.SetException(ex);
                }
            });

            // 앱을 끌 때 이 스레드가 남아 종료를 막지 않도록 배경 스레드로 둔다.
            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();

            return completion.Task;
        }
    }
}
