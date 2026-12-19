using System;
using System.Threading.Tasks;
using CSCore;

namespace Thirdiplorer.Services.Media
{
    /// <summary>
    /// 소리 파일을 훑어 채널별 파형을 만든다. 파일을 <see cref="NumberOfPoints"/>개 구간으로 나누고,
    /// 구간마다 양수 샘플의 평균(윗선)과 음수 샘플의 평균(아랫선)을 구한다.
    /// </summary>
    public static class WaveformData
    {
        private const int NumberOfPoints = 2000;

        /// <summary>
        /// 파형 한 벌과, 그것을 만들며 센 샘플 수.
        /// 미리보기 창이 여러 개 떠 있을 수 있으므로 static에 두지 않고 부르는 쪽이 각자 들고 있는다.
        /// </summary>
        public readonly struct Result
        {
            public Result(float[][] channels, long sampleCount)
            {
                Channels = channels;
                SampleCount = sampleCount;
            }

            /// <summary>채널마다 한 줄씩. 한 줄은 최대값 구간 뒤에 최소값 구간이 이어 붙은 배열이다.</summary>
            public float[][] Channels { get; }

            /// <summary>훑으면서 센 샘플 수(모든 채널 합계). 재생 위치를 백분율로 바꿀 때 분모가 된다.</summary>
            public long SampleCount { get; }
        }

        /// <summary>
        /// 원본을 처음부터 끝까지 읽어 파형을 만든다. 스레드 풀에서 돌고, 원본은 해제하지 않는다
        /// (다 읽은 뒤 부르는 쪽이 위치를 되돌려 재생에 쓴다).
        /// </summary>
        public static Task<Result> GetData(IWaveSource waveSource)
        {
            if (waveSource == null)
                throw new ArgumentNullException(nameof(waveSource));

            return Task.Run(() => Analyze(waveSource));
        }

        private static Result Analyze(IWaveSource waveSource)
        {
            ISampleSource sampleSource = new NonDisposingSource(waveSource).ToSampleSource();

            int channels = sampleSource.WaveFormat.Channels;
            int blockSize = (int)Math.Max(1, sampleSource.Length / channels / NumberOfPoints);

            ChannelAccumulator[] accumulators = new ChannelAccumulator[channels];

            for (int i = 0; i < channels; i++)
            {
                accumulators[i] = new ChannelAccumulator(blockSize);
            }

            float[] buffer = new float[sampleSource.WaveFormat.BlockAlign * 5];
            long sampleCount = 0;
            int read;

            while ((read = sampleSource.Read(buffer, 0, buffer.Length)) > 0)
            {
                // 채널 수로 나누어떨어지지 않는 마지막 조각은 버린다.
                int frames = read / channels;

                for (int frame = 0; frame < frames; frame++)
                {
                    for (int channel = 0; channel < channels; channel++)
                    {
                        accumulators[channel].Add(buffer[frame * channels + channel]);
                    }
                }

                sampleCount += frames * channels;
            }

            float[][] result = new float[channels][];

            for (int i = 0; i < channels; i++)
            {
                result[i] = accumulators[i].Finish();
            }

            return new Result(result, sampleCount);
        }

        /// <summary>
        /// 원본을 감싸되 해제하지 않는 껍질. <c>ToSampleSource()</c>가 만드는 사슬은 해제될 때 안쪽까지 함께 해제하는데,
        /// 파형을 만든 뒤에도 원본은 재생에 써야 하기 때문이다.
        /// </summary>
        private sealed class NonDisposingSource : IWaveAggregator
        {
            private readonly IWaveSource _source;

            public NonDisposingSource(IWaveSource source)
            {
                _source = source;
            }

            public bool CanSeek
            {
                get { return _source.CanSeek; }
            }

            public WaveFormat WaveFormat
            {
                get { return _source.WaveFormat; }
            }

            public long Position
            {
                get { return _source.Position; }
                set { _source.Position = value; }
            }

            public long Length
            {
                get { return _source.Length; }
            }

            public IWaveSource BaseSource
            {
                get { return _source; }
            }

            public int Read(byte[] buffer, int offset, int count)
            {
                return _source.Read(buffer, offset, count);
            }

            public void Dispose()
            {
            }
        }

        /// <summary>채널 하나의 구간별 평균 최대·최소값을 모은다. 합계와 개수만 들고 있어 메모리가 일정하다.</summary>
        private sealed class ChannelAccumulator
        {
            private readonly int _blockSize;
            private readonly float[] _max = new float[NumberOfPoints + 1];
            private readonly float[] _min = new float[NumberOfPoints + 1];

            private int _points;
            private int _counter;
            private double _positiveSum;
            private int _positiveCount;
            private double _negativeSum;
            private int _negativeCount;

            public ChannelAccumulator(int blockSize)
            {
                _blockSize = blockSize;
            }

            public void Add(float sample)
            {
                if (sample > 0)
                {
                    _positiveSum += sample;
                    _positiveCount++;
                }
                else if (sample < 0)
                {
                    _negativeSum += sample;
                    _negativeCount++;
                }

                _counter++;

                if (_counter >= _blockSize)
                    Flush();
            }

            /// <summary>남은 구간을 마무리하고, 최대값 구간 뒤에 최소값 구간을 이어 붙여 정규화한 배열을 돌려준다.</summary>
            public float[] Finish()
            {
                if (_counter > 0)
                    Flush();

                float[] data = new float[_points * 2];
                Array.Copy(_max, 0, data, 0, _points);
                Array.Copy(_min, 0, data, _points, _points);

                Normalize(data);

                return data;
            }

            private void Flush()
            {
                // 구간 수가 예상을 넘으면(길이를 모르는 원본) 마지막 칸에 계속 덮어쓴다.
                int index = Math.Min(_points, NumberOfPoints);

                _max[index] = _positiveCount > 0 ? (float)(_positiveSum / _positiveCount) : 0f;
                _min[index] = _negativeCount > 0 ? (float)(_negativeSum / _negativeCount) : 0f;

                if (_points < NumberOfPoints + 1)
                    _points++;

                _counter = 0;
                _positiveSum = 0;
                _positiveCount = 0;
                _negativeSum = 0;
                _negativeCount = 0;
            }

            /// <summary>평균 크기가 0.5가 되도록 늘리고 ±1.5로 자른다. 무음이면 그대로 둔다(0으로 나누지 않는다).</summary>
            private static void Normalize(float[] data)
            {
                if (data.Length == 0)
                    return;

                double total = 0;

                foreach (float value in data)
                {
                    total += Math.Abs(value);
                }

                double average = total / data.Length;

                if (average <= float.Epsilon)
                    return;

                float scale = (float)(0.5 / average);

                for (int i = 0; i < data.Length; i++)
                {
                    data[i] = Math.Clamp(data[i] * scale, -1.5f, 1.5f);
                }
            }
        }
    }
}
