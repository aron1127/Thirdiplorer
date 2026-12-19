using System.Windows;

namespace Thirdiplorer.Views.Dialogs
{
    /// <summary>한 줄 입력 창. 확인하면 <see cref="Result"/>에 입력값이 남고, 취소하면 null이다.</summary>
    public partial class InputDialogView : DialogWindow
    {
        private readonly int _selectLength;

        /// <param name="prompt">입력칸 위에 보일 문구.</param>
        /// <param name="initialText">입력칸에 미리 채울 값.</param>
        /// <param name="selectLength">처음에 선택해 둘 글자 수. 음수면 전체.</param>
        public InputDialogView(string prompt, string initialText, int selectLength)
        {
            InitializeComponent();

            PromptText.Text = prompt;
            InputText.Text = initialText;
            _selectLength = selectLength;

            Loaded += OnLoaded;
        }

        public string? Result { get; private set; }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            InputText.Focus();

            int length = _selectLength < 0 || _selectLength > InputText.Text.Length
                ? InputText.Text.Length
                : _selectLength;

            InputText.Select(0, length);
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            Result = InputText.Text;
            Close();
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
