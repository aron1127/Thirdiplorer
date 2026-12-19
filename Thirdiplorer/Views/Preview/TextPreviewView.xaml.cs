using System;
using System.Windows;

namespace Thirdiplorer.Views.Preview
{
    /// <summary>글 파일의 앞부분을 보여준다. 읽기 전용이고, 고른 글은 복사할 수 있다.</summary>
    public partial class TextPreviewView : PreviewWindowBase
    {
        /// <summary>창이 작업 영역에서 차지할 수 있는 최대 비율.</summary>
        private const double WorkAreaShare = 0.9;

        /// <param name="fileName">머리글에 적을 파일 이름.</param>
        /// <param name="text">보일 글.</param>
        /// <param name="isTruncated">파일이 길어 앞부분만 읽었는지. 머리글에 알린다.</param>
        public TextPreviewView(string fileName, string text, bool isTruncated)
        {
            InitializeComponent();

            HeaderText.Text = isTruncated ? fileName + "  (앞부분만 표시)" : fileName;
            ContentText.Text = text;

            // 작은 화면에서 창이 화면 밖으로 나가지 않게 한다.
            Rect workArea = SystemParameters.WorkArea;
            Width = Math.Min(Width, workArea.Width * WorkAreaShare);
            Height = Math.Min(Height, workArea.Height * WorkAreaShare);

            // 글 상자가 초점을 가져야 방향키 · Page Up/Down으로 넘겨 볼 수 있다. Space · Esc(닫기)는 기반 창이 먼저 받는다.
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            ContentText.Focus();
        }
    }
}
