using System;
using System.Threading.Tasks;
using CSCore;
using CSCore.Codecs;
using CSCore.MediaFoundation;
using CSCore.SoundOut;
using CSCore.Streams;
using Thirdiplorer.Common;

namespace Thirdiplorer.Services.Media
{
    /// <summary>
    /// 소리 파일 하나의 재생(CSCore). 코덱을 열고 · 파형을 만들고 · 사슬을 세워 소리를 내고 · 놓아준다.
    ///
    /// <b>준비와 시작을 나눈 이유.</b> 파형을 만드는 동안(<see cref="PrepareAsync"/>) 창이 닫힐 수 있고,
    /// 그러면 사슬을 세우면 안 된다. 창이 그 사이에서 자기 상태를 확인한 뒤 <see cref="Start"/>를 부른다.
    /// </summary>
    public sealed class AudioPlaybackSession : IDisposable
    {
        /// <summary>10MB. 이보다 작으면 메모리에, 크면 임시 파일에 캐시한다.</summary>
        private const long MemoryCacheLimit = 10485760;

        /// <summary>출력 장치. <see cref="Start"/>에서 만든다 — 장치가 없으면 그 자리에서 실패해 부르는 쪽이 안내한다.</summary>
        private ISoundOut? _soundOut;

        /// <summary>
        /// 재생 사슬은 source -> _sampleSource -> _notificationSource -> _playbackSource 순으로 감싼다.
        /// CSCore의 Aggregate 계열은 자기 안쪽 원본까지 함께 해제하므로, 놓을 때 바깥부터 안쪽으로
        /// 훑되 이미 해제된 것을 또 해제해도 죽지 않도록 한 겹씩 감싸 부른다.
        /// </summary>
        private NotificationSource? _notificationSource;
        private ISampleSource? _sampleSource;
        private IWaveSource? _playbackSource;

        /// <summary><see cref="PrepareAsync"/>가 열어 두고 <see cref="Start"/>가 넘겨받는다.</summary>
        private IWaveSource? _prepared;

        private bool _paused;

        /// <summary>재생 위치가 움직였다. <b>오디오 스레드에서 올라온다</b> — 받는 쪽이 UI 스레드로 넘어가야 한다.</summary>
        public event EventHandler? PositionMoved;

        /// <summary>파일 전체의 샘플 수. <see cref="PrepareAsync"/>가 채운다.</summary>
        public long SampleCount { get; private set; }

        /// <summary>지금 재생 위치(샘플). 사슬이 아직 없거나 이미 놓았으면 null.</summary>
        public long? Position
        {
            get { return _sampleSource != null ? _sampleSource.Position : (long?)null; }
        }

        /// <summary>1초에 해당하는 샘플 수(샘플 속도 × 채널 수). <see cref="PrepareAsync"/>가 채운다.</summary>
        private int _samplesPerSecond;

        /// <summary>파일 전체의 길이. <see cref="PrepareAsync"/>가 끝나야 알 수 있고, 그 전에는 0이다.</summary>
        public TimeSpan Duration
        {
            get { return ToTime(SampleCount); }
        }

        /// <summary>지금 재생 위치(시간). 사슬이 아직 없거나 이미 놓았으면 null.</summary>
        public TimeSpan? PositionTime
        {
            get
            {
                long? position = Position;

                return position.HasValue ? ToTime(position.Value) : (TimeSpan?)null;
            }
        }

        /// <summary>샘플 수(모든 채널 합계)를 시간으로 바꾼다. 형식을 아직 모르면 0이다.</summary>
        private TimeSpan ToTime(long samples)
        {
            return _samplesPerSecond > 0 ? TimeSpan.FromSeconds((double)samples / _samplesPerSecond) : TimeSpan.Zero;
        }

        /// <summary>
        /// 파일을 열고 파형을 만든다. 아직 소리는 내지 않는다.
        /// 실패하면 여기까지 연 것을 놓고 예외를 그대로 올린다 — 놓지 않으면 디코더가 잡은
        /// 파일 핸들이 남아 그 파일을 지우거나 이름을 바꿀 수 없게 된다.
        /// </summary>
        public async Task<WaveformData.Result> PrepareAsync(string audioPath)
        {
            IWaveSource? source = null;

            try
            {
                // 캐시(CachedSoundSource)는 생성자에서 원본 전체를 그 자리에서 디코딩한다(실측).
                // 부른 스레드(UI)에서 열면 mp3 한 곡을 다 풀 때까지 창이 멈추므로 스레드 풀에서 연다.
                source = await Task.Run(() => Open(audioPath));

                WaveformData.Result waveform = await WaveformData.GetData(source);

                source.Position = 0;

                _samplesPerSecond = source.WaveFormat.SampleRate * source.WaveFormat.Channels;
                SampleCount = waveform.SampleCount;
                _prepared = source;

                return waveform;
            }
            catch
            {
                SafeDispose(source);
                _prepared = null;

                throw;
            }
        }

        /// <summary>
        /// 코덱을 열고, Media Foundation 디코더면 되감을 수 있도록 캐시로 감싼다. 스레드 풀에서 부른다.
        /// 도중에 실패하면 연 것을 놓고 예외를 올린다.
        /// </summary>
        private static IWaveSource Open(string audioPath)
        {
            IWaveSource source = CodecFactory.Instance.GetCodec(audioPath);

            try
            {
                if (source is MediaFoundationDecoder)
                {
                    if (source.Length < MemoryCacheLimit)
                    {
                        source = new CachedSoundSource(source);
                    }
                    else
                    {
                        source = new FileCachedSoundSource(source);
                    }
                }

                source.Position = 0;

                return source;
            }
            catch
            {
                SafeDispose(source);

                throw;
            }
        }

        /// <summary>
        /// 사슬을 세우고 재생을 시작한다. <see cref="PrepareAsync"/>가 성공한 뒤에만 부른다.
        /// 초기화(<c>Initialize</c>)나 재생이 실패하면 예외를 그대로 올린다.
        /// </summary>
        public void Start()
        {
            IWaveSource? source = _prepared;

            if (source == null)
                throw new InvalidOperationException("PrepareAsync를 먼저 불러야 합니다.");

            _sampleSource = source.ToSampleSource();
            // 이제부터는 _sampleSource가 원본까지 함께 책임진다.

            _notificationSource = new NotificationSource(_sampleSource) { Interval = 100 };
            _notificationSource.BlockRead += OnBlockRead;

            _playbackSource = _notificationSource.ToWaveSource();

            // 사슬을 다 세운 뒤에야 놓는다. 위에서 던지면(지원하지 않는 비트 심도 등) _prepared가 남아 있어야
            // Dispose()가 원본을 해제할 수 있다. 여기까지 왔으면 _sampleSource가 원본을 책임진다.
            _prepared = null;

            _soundOut = new WasapiOut();
            _soundOut.Initialize(_playbackSource);
            _soundOut.Play();
        }

        private void OnBlockRead(object? sender, EventArgs e)
        {
            EventHandler? handler = PositionMoved;

            if (handler != null)
                handler(this, EventArgs.Empty);
        }

        /// <summary>
        /// 재생 / 일시정지를 오간다.
        ///
        /// 아직 초기화되지 않았거나 이미 놓은 상태에서는 <c>Play</c>·<c>Pause</c>가 예외를 던지므로 기록만 한다.
        /// </summary>
        public void TogglePlayPause()
        {
            if (_soundOut == null)
                return;

            try
            {
                if (_paused)
                {
                    _soundOut.Play();
                }
                else
                {
                    _soundOut.Pause();
                }

                _paused = !_paused;
            }
            catch (Exception ex)
            {
                AppLog.Warn(ex);
            }
        }

        /// <summary>파형을 눌러 그 위치로 옮긴다. <paramref name="percentage"/>는 0~1이다.</summary>
        public void Seek(double percentage)
        {
            if (_notificationSource == null)
                return;

            long position = (long)(Math.Clamp(percentage, 0.0, 1.0) * SampleCount);

            // 위치는 샘플 단위다. 채널 경계에 맞춰야 좌우가 뒤바뀌거나 잡음이 나지 않는다.
            position -= position % _notificationSource.WaveFormat.Channels;

            _notificationSource.Position = position;
        }

        /// <summary>
        /// 재생 자원을 놓아준다. 바깥 껍질부터 안쪽 원본 순서로 부른다.
        ///
        /// <see cref="PrepareAsync"/>만 하고 <see cref="Start"/>를 부르지 않은 경우
        /// (파형을 만드는 동안 창이 닫힌 경우)도 여기서 함께 놓는다.
        /// </summary>
        public void Dispose()
        {
            if (_notificationSource != null)
                _notificationSource.BlockRead -= OnBlockRead;

            SafeDispose(_soundOut);
            SafeDispose(_playbackSource);
            SafeDispose(_notificationSource);
            SafeDispose(_sampleSource);
            SafeDispose(_prepared);

            _soundOut = null;
            _playbackSource = null;
            _notificationSource = null;
            _sampleSource = null;
            _prepared = null;
        }

        /// <summary>
        /// CSCore의 Aggregate 계열은 안쪽 원본까지 함께 해제한다. 그래서 사슬을 훑으면
        /// 같은 객체를 두 번 해제하게 되는데, 그때 던지는 예외로 창 닫기가 실패하면 안 된다.
        /// </summary>
        private static void SafeDispose(IDisposable? disposable)
        {
            if (disposable == null)
                return;

            try
            {
                disposable.Dispose();
            }
            catch (Exception ex)
            {
                // 사슬을 훑으며 같은 것을 두 번 해제할 때마다 오므로 파일에는 남기지 않는다.
                AppLog.Trace(ex);
            }
        }
    }
}
