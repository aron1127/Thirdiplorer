using System.Windows.Controls;
using System.Windows.Input;

namespace Thirdiplorer.Views.Manager
{
    /// <summary>배경색 도구(견본 · R · G · B · 투명도 · 색 코드). 값은 모두 <c>ThemeToolViewModel</c>이 들고 있다.</summary>
    public partial class ThemeToolView : UserControl
    {
        public ThemeToolView()
        {
            InitializeComponent();
        }

        /// <summary>색 코드 입력칸은 초점을 잃을 때 적용된다. Enter로도 바로 적용되게 바인딩을 밀어 준다.</summary>
        private void OnColorCodeKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter || !(sender is TextBox box))
                return;

            e.Handled = true;
            box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            box.SelectAll();
        }
    }
}
