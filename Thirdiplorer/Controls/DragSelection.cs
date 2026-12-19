using System.Windows.Controls;
using System.Windows.Input;

namespace Thirdiplorer.Controls
{
    /// <summary>
    /// 여러 줄을 고른 목록(파일 목록 · FTP 목록)에서 고른 줄 전체를 끌 수 있게 한다.
    /// WPF 목록은 이미 고른 줄을 수식 키 없이 누르는 순간 그 줄만 남기고 선택을 풀어, 끌기가 늘 한 줄짜리가 된다.
    /// 그 누름을 삼켜 선택을 지키고, 끌지 않고 떼면 그때 그 줄만 고른다 — Windows 탐색기와 같다.
    /// </summary>
    internal static class DragSelection
    {
        /// <summary>
        /// 목록의 PreviewMouseLeftButtonDown에서 부른다. 누름을 삼켰으면 누른 줄, 아니면 null.
        /// 두 번 누르기(두 번째 누름)와 Ctrl · Shift 누름은 목록이 평소대로 처리한다.
        /// </summary>
        public static ListViewItem? HoldIfSelected(ListView list, ListViewItem? row, MouseButtonEventArgs e)
        {
            if (row == null || !row.IsSelected || list.SelectedItems.Count < 2 || e.ClickCount != 1 || Keyboard.Modifiers != ModifierKeys.None)
                return null;

            e.Handled = true;
            row.Focus();

            return row;
        }

        /// <summary>목록의 PreviewMouseLeftButtonUp에서 부른다. 누름을 삼킨 뒤 끌지 않고 뗐으면 그 줄만 고른다.</summary>
        public static void ReleaseClick(ListView list, ListViewItem? heldRow)
        {
            if (heldRow != null)
                list.SelectedItem = heldRow.DataContext;
        }
    }
}
