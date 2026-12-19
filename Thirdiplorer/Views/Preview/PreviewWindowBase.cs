using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Thirdiplorer.Views.Preview
{
    /// <summary>
    /// 미리보기 창(<see cref="AudioPlayerView"/> · <see cref="ImageViewerView"/> · <see cref="TextPreviewView"/> ·
    /// <see cref="FolderInfoView"/> · <see cref="SystemInfoView"/>)의 공통 껍데기.
    /// 테두리 없는 투명 창이고, 스페이스바나 왼쪽 빨간 버튼으로 닫는다.
    ///
    /// <c>AllowsTransparency</c>는 창 핸들이 생기기 전에만 바꿀 수 있으므로 생성자에서 정한다.
    /// 파생 XAML에서 같은 속성을 다시 쓰면 그 값이 이기므로 적지 않는다.
    /// </summary>
    public class PreviewWindowBase : Window
    {
        protected PreviewWindowBase()
        {
            // AllowsTransparency는 WindowStyle이 None일 때만 허용된다.
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
        }

        /// <summary>파일 목록에서 스페이스로 열고, 스페이스로 닫는다.</summary>
        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);

            if (e.Key == Key.Space || e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        }

        /// <summary>왼쪽 빨간 닫기 버튼. 파생 XAML이 <c>Click</c>으로 연결한다.</summary>
        protected void OnCloseButtonClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
