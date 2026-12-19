using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Thirdiplorer.ViewModels;

namespace Thirdiplorer.Views.Sharing
{
    /// <summary>
    /// FTP 접속칸. 주소·포트·아이디는 바인딩이고, 비밀번호만 접속하는 순간 PasswordBox에서 꺼내 넘긴다.
    /// </summary>
    public partial class FtpLoginView : UserControl
    {
        public FtpLoginView()
        {
            InitializeComponent();
        }

        private void OnConnectClick(object sender, RoutedEventArgs e)
        {
            Connect();
        }

        /// <summary>주소 · 포트 · 아이디 · 비밀번호 어느 칸에서든 Enter를 치면 접속한다.</summary>
        private void OnFieldKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                Connect();
            }
        }

        private void Connect()
        {
            if (DataContext is MainViewModel main)
                main.Sharing.ConnectCommand.Execute(PasswordInput.Password);
        }
    }
}
