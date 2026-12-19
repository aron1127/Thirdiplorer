using System.Windows.Input;

namespace Thirdiplorer.ViewModels
{
    /// <summary>상단 단축 버튼 하나. 문구 · 설명 · 눌렀을 때 할 일만 들고 있다.</summary>
    public sealed class ToolbarButtonViewModel
    {
        public ToolbarButtonViewModel(string label, ICommand command, string toolTip)
        {
            Label = label;
            Command = command;
            ToolTip = toolTip;
        }

        /// <summary>버튼에 보이는 글자.</summary>
        public string Label { get; }

        /// <summary>누르면 실행할 커맨드.</summary>
        public ICommand Command { get; }

        /// <summary>마우스를 올리면 보이는 설명. 단축키가 있으면 함께 적는다.</summary>
        public string ToolTip { get; }
    }
}
