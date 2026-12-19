using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Thirdiplorer.ViewModels.Explorer;

namespace Thirdiplorer.Views.Shell
{
    /// <summary>복사·이동 대기 목록 패널(Copy State / Move State). 머리글에 개수를 붙이고, Delete 키로 고른 줄을 뺀다.</summary>
    public partial class TransferQueueView : UserControl
    {
        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(nameof(Title), typeof(string), typeof(TransferQueueView), new PropertyMetadata(string.Empty));

        public TransferQueueView()
        {
            InitializeComponent();
        }

        /// <summary>머리글 문구.</summary>
        public string Title
        {
            get { return (string)GetValue(TitleProperty); }
            set { SetValue(TitleProperty, value); }
        }

        /// <summary>
        /// Delete 키로 고른 줄을 뺀다. KeyBinding은 시각 트리 밖에 있어 ListView의 <c>SelectedItems</c>를
        /// 인자로 묶기가 불안정하므로 여기서 명령을 부른다.
        /// </summary>
        private void OnQueuePreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Delete || !(DataContext is TransferQueue queue))
                return;

            e.Handled = true;
            queue.RemoveCommand.Execute(QueueList.SelectedItems);
        }
    }
}
