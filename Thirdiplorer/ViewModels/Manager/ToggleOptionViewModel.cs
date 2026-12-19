using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Thirdiplorer.ViewModels.Manager
{
    /// <summary>
    /// 켜고 끄는 버튼 하나(잠금 · 숨긴 항목 · 하위 폴더 검색). 문구 뒤에 지금 상태("잠김" / "허용")를 붙여
    /// 테두리 색만 보고 상태를 짐작하지 않아도 되게 한다.
    /// </summary>
    public sealed class ToggleOptionViewModel : ObservableObject
    {
        private readonly Func<bool> _get;
        private readonly string _onText;
        private readonly string _offText;

        public ToggleOptionViewModel(string title, string onText, string offText, string toolTip, Func<bool> get, Action<bool> set)
        {
            Title = title;
            ToolTip = toolTip;
            _onText = onText;
            _offText = offText;
            _get = get;
            ToggleCommand = new RelayCommand(() => set(!_get()));
        }

        public string Title { get; }

        public string ToolTip { get; }

        public bool IsOn
        {
            get { return _get(); }
        }

        /// <summary>예: "복사 · 이동 — 잠김".</summary>
        public string Label
        {
            get { return Title + " — " + (IsOn ? _onText : _offText); }
        }

        public IRelayCommand ToggleCommand { get; }

        /// <summary>설정이 바뀌었을 때 부른다.</summary>
        internal void Refresh()
        {
            OnPropertyChanged(nameof(IsOn));
            OnPropertyChanged(nameof(Label));
        }
    }
}
