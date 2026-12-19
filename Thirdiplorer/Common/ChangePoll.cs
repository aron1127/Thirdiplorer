using System;
using System.Threading;
using System.Threading.Tasks;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 무언가를 주기적으로 다시 읽어 바뀌었을 때만 알린다. 드라이브 목록(<c>DriveMonitor</c>)과
    /// 지금 폴더(<c>DirectoryWatcher</c>)가 함께 쓴다.
    ///
    /// 읽기는 느릴 수 있어(끊긴 네트워크 드라이브는 몇 초 걸린다) 스레드 풀에서 하고,
    /// 비교와 알림은 <see cref="Start"/>를 부른 스레드로 돌아와서 한다. 다음 읽기는 앞의 것이 끝난 뒤에야 시작한다.
    /// 첫 읽기는 기다리지 않고 바로 한다.
    /// </summary>
    internal sealed class ChangePoll<T> : IDisposable
    {
        private readonly TimeSpan _interval;
        private readonly Func<T> _read;
        private readonly Func<T, T, bool> _same;
        private readonly Action<T> _onChanged;

        private PeriodicTimer? _timer;
        private T _last;

        /// <param name="initial">처음 값. 첫 읽기가 이것과 다르면 그때 알린다.</param>
        /// <param name="read">지금 값을 읽는다. 스레드 풀에서 불린다.</param>
        /// <param name="same">(지금 값, 직전 값)이 같은지. 참이면 알리지 않는다.</param>
        /// <param name="onChanged">바뀌었을 때 할 일. <see cref="Start"/>를 부른 스레드에서 불린다.</param>
        public ChangePoll(TimeSpan interval, T initial, Func<T> read, Func<T, T, bool> same, Action<T> onChanged)
        {
            _interval = interval;
            _last = initial;
            _read = read;
            _same = same;
            _onChanged = onChanged;
        }

        /// <summary>돌기 시작한다. 이미 돌고 있으면 아무 일도 하지 않는다.</summary>
        public void Start()
        {
            if (_timer != null)
                return;

            _timer = new PeriodicTimer(_interval);
            Run(_timer);
        }

        public void Dispose()
        {
            // 기다리던 WaitForNextTickAsync가 false를 돌려주며 루프가 끝난다.
            _timer?.Dispose();
        }

        /// <summary>앱이 끝날 때까지 도는 루프라 기다릴 사람이 없어 <c>async void</c>다. 본문 전체를 감싼다.</summary>
        private async void Run(PeriodicTimer timer)
        {
            try
            {
                do
                {
                    T current = await Task.Run(_read);
                    T previous = _last;

                    _last = current;

                    if (!_same(current, previous))
                        _onChanged(current);
                }
                while (await timer.WaitForNextTickAsync());
            }
            catch (Exception ex)
            {
                AppLog.Error(ex);
            }
        }
    }
}
