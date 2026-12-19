using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Thirdiplorer.Controls
{
    /// <summary>
    /// 입력칸을 마우스로 눌러 들어갈 때 내용을 모두 선택한다(XAML에서 <c>SelectAllOnFocus.IsEnabled="True"</c>).
    /// 경로란 · 검색칸처럼 "통째로 바꿔 쓰는" 칸에 붙인다 — 누르자마자 치면 옛 내용이 지워지고,
    /// 일부만 고치고 싶으면 한 번 더 누르면 된다(웹 브라우저의 주소창과 같다).
    /// </summary>
    public static class SelectAllOnFocus
    {
        public static readonly DependencyProperty IsEnabledProperty =
            DependencyProperty.RegisterAttached("IsEnabled", typeof(bool), typeof(SelectAllOnFocus), new PropertyMetadata(false, OnIsEnabledChanged));

        public static bool GetIsEnabled(DependencyObject element)
        {
            return (bool)element.GetValue(IsEnabledProperty);
        }

        public static void SetIsEnabled(DependencyObject element, bool value)
        {
            element.SetValue(IsEnabledProperty, value);
        }

        private static void OnIsEnabledChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
        {
            if (!(element is TextBox box))
                return;

            box.PreviewMouseLeftButtonDown -= OnPreviewMouseLeftButtonDown;
            box.GotKeyboardFocus -= OnGotKeyboardFocus;

            if ((bool)e.NewValue)
            {
                box.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
                box.GotKeyboardFocus += OnGotKeyboardFocus;
            }
        }

        /// <summary>
        /// 초점이 없을 때의 첫 누름은 초점만 주고 삼킨다. 그대로 두면 입력칸이 누른 자리에 커서를 놓으면서
        /// 방금 한 전체 선택을 풀어 버린다.
        /// </summary>
        private static void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is TextBox box && !box.IsKeyboardFocusWithin)
            {
                e.Handled = true;
                box.Focus();
            }
        }

        private static void OnGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (sender is TextBox box)
                box.SelectAll();
        }
    }
}
