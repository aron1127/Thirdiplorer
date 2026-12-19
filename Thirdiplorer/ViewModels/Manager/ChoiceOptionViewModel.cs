using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Thirdiplorer.ViewModels.Manager
{
    /// <summary>
    /// 여러 칸 중 하나만 켜지는 선택 버튼의 한 칸(예: 폴더+파일 | 폴더만 | 파일만).
    /// 값은 설정 한 곳을 가리키는 get/set으로 읽고 쓰며, 켜짐 여부는 값을 볼 때마다 새로 계산한다.
    /// </summary>
    public sealed class ChoiceOptionViewModel<T> : ObservableObject where T : struct, Enum
    {
        private readonly Func<T> _get;

        public ChoiceOptionViewModel(string label, string toolTip, T value, Func<T> get, Action<T> set)
        {
            Label = label;
            ToolTip = toolTip;
            Value = value;
            _get = get;
            SelectCommand = new RelayCommand(() => set(value));
        }

        public string Label { get; }

        public string ToolTip { get; }

        public T Value { get; }

        public bool IsSelected
        {
            get { return EqualityComparer<T>.Default.Equals(_get(), Value); }
        }

        public IRelayCommand SelectCommand { get; }

        /// <summary>설정이 바뀌었을 때 부른다.</summary>
        internal void Refresh()
        {
            OnPropertyChanged(nameof(IsSelected));
        }
    }
}
