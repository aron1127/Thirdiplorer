using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Media;

namespace Thirdiplorer.ViewModels.Preview
{
    /// <summary>
    /// 소리 파일 한 개의 재생 창. 파일을 열고 파형을 만든 뒤 재생을 시작하고, 재생 위치를 파형과 시간 표시에 알린다.
    /// 재생 자체는 <see cref="AudioPlaybackSession"/>이 한다.
    /// </summary>
    public sealed partial class AudioPlayerViewModel : ObservableObject, IDisposable
    {
        private readonly AudioPlaybackSession _session = new AudioPlaybackSession();
        private readonly string _audioPath;

        /// <summary>재생 위치 알림은 오디오 스레드에서 오므로 이 Dispatcher(만든 스레드 = UI)로 넘긴다.</summary>
        private readonly Dispatcher _dispatcher;

        /// <summary>창이 닫혀 자원을 놓았는지. 준비가 비동기라 그 사이에 닫힐 수 있다.</summary>
        private bool _disposed;

        /// <summary>재생 시간("01:23 / 04:56"). 파일을 여는 동안에는 빈 문자열이다.</summary>
        [ObservableProperty]
        private string _timeText = string.Empty;

        public AudioPlayerViewModel(string audioPath)
        {
            _audioPath = audioPath;
            _dispatcher = Dispatcher.CurrentDispatcher;
            _session.PositionMoved += OnPositionMoved;
        }

        /// <summary>파일을 열거나 재생하지 못했다. 창이 받아 안내하고 닫는다.</summary>
        public event EventHandler? Failed;

        /// <summary>채널별 파형. 준비가 끝나면 채워진다.</summary>
        public ObservableCollection<WaveformChannelViewModel> Channels { get; } = new ObservableCollection<WaveformChannelViewModel>();

        /// <summary>
        /// 파일을 열고 파형을 만든 뒤 재생을 시작한다. 실패는 예외 대신 <see cref="Failed"/>로 알린다.
        /// </summary>
        public async Task StartAsync()
        {
            try
            {
                WaveformData.Result waveform = await _session.PrepareAsync(_audioPath);

                // 파형을 만드는 사이 창이 닫혔다. 그때의 Dispose는 아직 준비된 것이 없어 아무것도 놓지 못했으므로
                // 여기서 놓는다 — 놓지 않으면 디코더가 파일을 잡고 있어 앱을 끌 때까지 그 파일을 옮기거나 지울 수 없다.
                if (_disposed)
                {
                    _session.Dispose();

                    return;
                }

                foreach (float[] data in waveform.Channels)
                {
                    Channels.Add(new WaveformChannelViewModel(data));
                }

                TimeText = FormatTime(TimeSpan.Zero, _session.Duration);

                _session.Start();
            }
            catch (Exception ex)
            {
                // 코덱이 없거나 손상된 파일, 출력 장치가 없는 경우 등. 연 것을 놓아야 파일 잠금이 풀린다.
                AppLog.Warn(ex);
                _session.Dispose();

                if (!_disposed)
                {
                    EventHandler? handler = Failed;

                    if (handler != null)
                        handler(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>노란 버튼: 재생 / 일시정지.</summary>
        [RelayCommand]
        private void PlayPause()
        {
            _session.TogglePlayPause();
        }

        /// <summary>파형을 누른 위치로 옮긴다. 0~1.</summary>
        public void Seek(double percentage)
        {
            _session.Seek(percentage);
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _session.PositionMoved -= OnPositionMoved;
            _session.Dispose();
        }

        /// <summary>재생 위치가 움직였다. 오디오 스레드에서 오고, 닫힌 뒤에도 한두 번 더 올 수 있다.</summary>
        private void OnPositionMoved(object? sender, EventArgs e)
        {
            _dispatcher.InvokeAsync(() =>
            {
                long? position = _session.Position;
                TimeSpan? time = _session.PositionTime;

                if (_disposed || position == null || time == null || _session.SampleCount == 0)
                    return;

                double percentage = (double)position.Value / _session.SampleCount;

                foreach (WaveformChannelViewModel channel in Channels)
                {
                    channel.Position = percentage;
                }

                TimeText = FormatTime(time.Value, _session.Duration);
            });
        }

        /// <summary>"지금 / 전체". 한 시간을 넘는 파일이면 둘 다 시간까지 적는다("1:02:03 / 1:30:00").</summary>
        internal static string FormatTime(TimeSpan position, TimeSpan duration)
        {
            // 위치가 길이를 살짝 넘어 보이지 않게 한다(마지막 블록에서 그럴 수 있다).
            if (position > duration)
                position = duration;

            string format = duration.TotalHours >= 1 ? @"h\:mm\:ss" : @"mm\:ss";

            return position.ToString(format, CultureInfo.InvariantCulture) + " / " + duration.ToString(format, CultureInfo.InvariantCulture);
        }
    }
}
