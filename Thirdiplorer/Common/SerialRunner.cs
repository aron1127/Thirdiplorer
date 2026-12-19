using System;
using System.Threading.Tasks;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 사용자 조작 하나를 시작하고, 그것이 끝날 때까지 다음 것을 받지 않는다.
    ///
    /// 조작이 백그라운드에서 도는 동안에도 창은 살아 있으므로, 직렬화하지 않으면 같은 대기 목록을
    /// 두 번 겹쳐 복사하거나 스레드 안전하지 않은 FTP 연결을 둘이 함께 만진다.
    ///
    /// 사용자 조작으로 시작되어 기다릴 사람이 없으므로 <c>async void</c>이고, 본문 전체를 감싼다.
    /// 각 조작은 자기 실패를 안내창으로 바꾸므로 여기 <c>catch</c>는 예상 밖의 예외를 받는 안전망이다 —
    /// 로그에만 남기면 사용자는 아무 일도 없었던 것처럼 보므로 부른 쪽에 넘겨 알리게 한다.
    /// </summary>
    internal sealed class SerialRunner
    {
        private readonly Action<Exception>? _onUnexpectedFailure;

        private bool _busy;

        /// <param name="onUnexpectedFailure">
        /// 안전망 catch에 걸렸을 때 할 일(안내 · 표시줄 정리). 없으면 null.
        /// </param>
        public SerialRunner(Action<Exception>? onUnexpectedFailure = null)
        {
            _onUnexpectedFailure = onUnexpectedFailure;
        }

        /// <summary><see cref="IsBusy"/>가 바뀌었을 때. <see cref="Run"/>을 부른 스레드에서 난다.</summary>
        public event EventHandler? BusyChanged;

        /// <summary>조작이 돌고 있는지. 부르는 쪽은 확인창을 띄우기 전에 이것을 보고 안내한다.</summary>
        public bool IsBusy
        {
            get { return _busy; }
        }

        /// <summary>조작 하나를 시작한다. 앞의 것이 아직 돌고 있으면 시작하지 않는다.</summary>
        public async void Run(Func<Task> operation)
        {
            if (_busy)
                return;

            SetBusy(true);

            try
            {
                await operation();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex);

                _onUnexpectedFailure?.Invoke(ex);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            BusyChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
