using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Thirdiplorer.ViewModels.Manager
{
    /// <summary>배경색 견본 하나. 버튼에 칠하는 색과 누르면 적용되는 색이 같다.</summary>
    public sealed partial class ColorSwatch : ObservableObject
    {
        public ColorSwatch(string name, Color color)
        {
            Name = name;
            Color = color;

            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();
            Brush = brush;
        }

        public string Name { get; }

        public Color Color { get; }

        public Brush Brush { get; }

        /// <summary>예: "하늘색 #0EABF5".</summary>
        public string ToolTip
        {
            get { return Name + " " + ThemeToolViewModel.FormatColorCode(Color); }
        }

        /// <summary>지금 배경색이 이 견본의 색인지. 견본에 흰 테두리가 붙는다.</summary>
        [ObservableProperty]
        private bool _isSelected;
    }
}
