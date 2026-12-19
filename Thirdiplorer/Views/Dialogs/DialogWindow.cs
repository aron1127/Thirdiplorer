using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Thirdiplorer.Common;

namespace Thirdiplorer.Views.Dialogs
{
    /// <summary>
    /// 안내·확인·입력 창의 공통 껍데기. 테두리 없는 창, 부모 중앙, 내용 크기에 맞춤,
    /// Esc로 닫기, 빈 곳을 끌어 창 옮기기.
    ///
    /// <c>AllowsTransparency</c>는 창 핸들이 생기기 전에만 바꿀 수 있으므로 생성자에서 정한다
    /// (파생 클래스의 <c>InitializeComponent()</c>보다 먼저 돈다). 파생 XAML에서는 같은 속성을 다시 쓰지 않는다.
    /// </summary>
    public class DialogWindow : Window
    {
        protected DialogWindow()
        {
            // AllowsTransparency는 WindowStyle이 None일 때만 허용된다.
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
        }

        /// <summary>Esc로 닫는다. 확인 창에서는 "아니오", 입력 창에서는 "취소"와 같다.</summary>
        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);

            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);

            try
            {
                DragMove();
            }
            catch (InvalidOperationException ex)
            {
                // 누른 직후 버튼을 떼면 DragMove가 거부된다. 창을 못 옮긴 것뿐이다.
                AppLog.Trace(ex);
            }
        }
    }
}
