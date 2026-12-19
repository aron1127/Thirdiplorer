using System.Windows;
using System.Windows.Input;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Views.Dialogs
{
    /// <summary>예/아니오(필요하면 "모두 예/모두 아니오"까지) 확인 창.</summary>
    public partial class ConfirmDialogView : DialogWindow
    {
        /// <param name="message">물어볼 내용.</param>
        /// <param name="allowApplyToAll">"모두 예 / 모두 아니오"를 보일지. 남은 항목이 여럿일 때만 true.</param>
        /// <param name="defaultsToNo">
        /// 처음에 "아니오"를 골라 둘지. 되돌릴 수 없는 일에 쓴다 — Enter를 쳐도 "아니오"가 눌린다.
        /// 거짓이면 "예"가 골라져 있다.
        /// </param>
        public ConfirmDialogView(string message, bool allowApplyToAll, bool defaultsToNo = false)
        {
            InitializeComponent();

            MessageText.Text = message;

            if (!allowApplyToAll)
            {
                YesToAllButton.Visibility = Visibility.Collapsed;
                NoToAllButton.Visibility = Visibility.Collapsed;
            }

            if (defaultsToNo)
            {
                // Enter는 IsDefault인 단추를 누른다. "예"에서 떼어 "아니오"로 옮기고 초점도 거기에 둔다.
                YesButton.IsDefault = false;
                NoButton.IsDefault = true;
                FocusManager.SetFocusedElement(this, NoButton);
            }
        }

        /// <summary>사용자가 고른 답. 창을 그냥 닫으면 <see cref="ConfirmChoice.No"/>다.</summary>
        public ConfirmChoice Choice { get; private set; } = ConfirmChoice.No;

        private void OnYesClick(object sender, RoutedEventArgs e)
        {
            Answer(ConfirmChoice.Yes);
        }

        private void OnNoClick(object sender, RoutedEventArgs e)
        {
            Answer(ConfirmChoice.No);
        }

        private void OnYesToAllClick(object sender, RoutedEventArgs e)
        {
            Answer(ConfirmChoice.YesToAll);
        }

        private void OnNoToAllClick(object sender, RoutedEventArgs e)
        {
            Answer(ConfirmChoice.NoToAll);
        }

        private void Answer(ConfirmChoice choice)
        {
            Choice = choice;
            Close();
        }
    }
}
