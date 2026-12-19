using System.Windows;

namespace Thirdiplorer.Views.Dialogs
{
    /// <summary>안내 창. Enter·Esc·닫기 버튼으로 닫는다.</summary>
    public partial class MessageDialogView : DialogWindow
    {
        public MessageDialogView(string message)
        {
            InitializeComponent();

            MessageText.Text = message;
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
