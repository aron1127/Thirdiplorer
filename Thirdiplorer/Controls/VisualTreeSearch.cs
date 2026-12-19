using System;
using System.Windows;
using System.Windows.Media;

namespace Thirdiplorer.Controls
{
    /// <summary>
    /// 화면 트리에서 특정 종류의 요소를 찾는다. 템플릿 안의 요소(목록의 ScrollViewer · 항목 패널)나
    /// 눌린 자리의 줄(TreeViewItem)처럼 이름으로 가리킬 수 없는 것을 코드비하인드가 찾을 때 쓴다.
    /// </summary>
    internal static class VisualTreeSearch
    {
        /// <summary>
        /// <paramref name="parent"/> 아래에서 처음 만나는 <typeparamref name="T"/>. 없으면 null.
        /// </summary>
        /// <param name="skip">
        /// 참을 돌려주는 요소의 안쪽으로는 내려가지 않는다. 트리에서 "이 노드의 항목 패널"을 찾을 때
        /// 자식 노드 안의 패널(손자 항목의 것)을 집지 않게 하는 데 쓴다.
        /// </param>
        public static T? FindDescendant<T>(DependencyObject parent, Func<DependencyObject, bool>? skip = null) where T : DependencyObject
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);

            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);

                if (child is T found)
                    return found;

                if (skip != null && skip(child))
                    continue;

                T? nested = FindDescendant<T>(child, skip);

                if (nested != null)
                    return nested;
            }

            return null;
        }

        /// <summary>
        /// <paramref name="element"/> 자신이거나 그 조상 가운데 가장 가까운 <typeparamref name="T"/>. 없으면 null.
        /// 글자(Run)처럼 화면 트리에 없는 요소는 논리 트리로 올라간다.
        /// </summary>
        public static T? FindAncestor<T>(DependencyObject? element) where T : DependencyObject
        {
            while (element != null && !(element is T))
            {
                element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
            }

            return element as T;
        }
    }
}
