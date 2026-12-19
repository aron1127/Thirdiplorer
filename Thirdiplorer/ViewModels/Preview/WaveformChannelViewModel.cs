using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Thirdiplorer.ViewModels.Preview
{
    /// <summary>파형 한 채널. <c>WaveformView</c>가 <see cref="Data"/>를 그리고 <see cref="Position"/> 자리에 위치선을 긋는다.</summary>
    public sealed class WaveformChannelViewModel : ObservableObject
    {
        private double _position;

        public WaveformChannelViewModel(IReadOnlyList<float> data)
        {
            Data = data;
        }

        /// <summary>최대값 구간 뒤에 최소값 구간이 이어 붙은 파형 값.</summary>
        public IReadOnlyList<float> Data { get; }

        /// <summary>재생 위치. 0~1.</summary>
        public double Position
        {
            get { return _position; }
            set { SetProperty(ref _position, value); }
        }
    }
}
