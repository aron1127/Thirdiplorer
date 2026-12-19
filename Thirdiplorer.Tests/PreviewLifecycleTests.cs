using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Thirdiplorer.Services.Media;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels.Preview;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class PreviewLifecycleTests
    {
        /// <summary>
        /// 파형을 만드는 동안 창을 닫아도 디코더가 파일을 놓아야 한다 — 놓지 않으면 앱을 끌 때까지
        /// 그 소리 파일을 옮기거나 지울 수 없다. 재생(<c>Start</c>)까지 가지 않으므로 소리 장치는 필요 없다.
        /// </summary>
        [Fact]
        public async Task ClosingWhilePreparingReleasesTheFile()
        {
            using TempDirectory temp = new TempDirectory();
            string path = temp.Combine("song.wav");
            WriteSilentWave(path, TimeSpan.FromSeconds(20));

            AudioPlayerViewModel viewModel = new AudioPlayerViewModel(path);

            // 파형은 스레드 풀에서 만들어지므로 여기서 닫으면 늘 준비가 끝나기 전이다.
            Task starting = viewModel.StartAsync();
            viewModel.Dispose();
            await starting;

            File.Move(path, temp.Combine("moved.wav"));

            Assert.True(File.Exists(temp.Combine("moved.wav")));
        }

        /// <summary>재생 시간 표시에 쓰는 길이. 파형을 만들 때 센 샘플 수에서 나온다(소리 장치는 필요 없다).</summary>
        [Fact]
        public async Task DurationIsKnownOncePrepared()
        {
            using TempDirectory temp = new TempDirectory();
            string path = temp.Combine("song.wav");
            WriteSilentWave(path, TimeSpan.FromSeconds(20));

            using AudioPlaybackSession session = new AudioPlaybackSession();

            Assert.Equal(TimeSpan.Zero, session.Duration);

            await session.PrepareAsync(path);

            Assert.InRange(session.Duration.TotalSeconds, 19.9, 20.1);

            // 재생을 시작하기 전에는 위치가 없다.
            Assert.Null(session.PositionTime);
        }

        [Theory]
        [InlineData(0, 296, "00:00 / 04:56")]
        [InlineData(83, 296, "01:23 / 04:56")]
        // 한 시간을 넘는 파일은 둘 다 시간까지 적는다.
        [InlineData(3723, 5400, "1:02:03 / 1:30:00")]
        [InlineData(59, 3600, "0:00:59 / 1:00:00")]
        // 마지막 블록에서 위치가 길이를 살짝 넘어도 넘겨 적지 않는다.
        [InlineData(300, 296, "04:56 / 04:56")]
        public void TimeTextShowsPositionAndLength(int positionSeconds, int durationSeconds, string expected)
        {
            Assert.Equal(expected, AudioPlayerViewModel.FormatTime(TimeSpan.FromSeconds(positionSeconds), TimeSpan.FromSeconds(durationSeconds)));
        }

        /// <summary>16bit 스테레오 44.1kHz PCM 무음 WAV.</summary>
        private static void WriteSilentWave(string path, TimeSpan length)
        {
            const int SampleRate = 44100;
            const short Channels = 2;
            const short BitsPerSample = 16;
            const short BlockAlign = Channels * BitsPerSample / 8;

            int dataBytes = (int)(length.TotalSeconds * SampleRate) * BlockAlign;

            using FileStream stream = File.Create(path);
            using BinaryWriter writer = new BinaryWriter(stream, Encoding.ASCII);

            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + dataBytes);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write(Channels);
            writer.Write(SampleRate);
            writer.Write(SampleRate * BlockAlign);
            writer.Write(BlockAlign);
            writer.Write(BitsPerSample);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataBytes);
            writer.Write(new byte[dataBytes]);
        }
    }
}
