using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Thirdiplorer.Models;

namespace Thirdiplorer.Controls
{
    /// <summary>
    /// 열 머리글을 눌러 정렬하는 목록(파일 목록 · FTP 목록)이 함께 쓰는 붙임 속성.
    ///
    /// 목록(ListView)에 지금의 정렬 기준 · 방향과 "머리글을 눌렀을 때의 명령"을 적어 두면,
    /// 머리글 스타일(<c>Resources/ListStyles.xaml</c>의 <c>SortableColumnHeader</c>)이 그 열에 ▲▼를 그리고,
    /// 여기서 머리글 누름을 받아 명령에 그 열의 기준(머리글의 <c>Tag</c>)을 넘긴다.
    /// 목록마다 같은 머리글 템플릿과 누름 처리를 따로 두지 않게 한다.
    /// </summary>
    public static class ListSort
    {
        /// <summary>지금 정렬 기준. 머리글의 Tag와 같으면 그 열에 ▲▼가 붙는다.</summary>
        public static readonly DependencyProperty FieldProperty =
            DependencyProperty.RegisterAttached("Field", typeof(SortField), typeof(ListSort), new PropertyMetadata(SortField.None));

        /// <summary>오름차순인지.</summary>
        public static readonly DependencyProperty AscendingProperty =
            DependencyProperty.RegisterAttached("Ascending", typeof(bool), typeof(ListSort), new PropertyMetadata(true));

        /// <summary>머리글을 누르면 실행할 명령. 인자는 그 열의 기준(<see cref="SortField"/>)이다.</summary>
        public static readonly DependencyProperty CommandProperty =
            DependencyProperty.RegisterAttached("Command", typeof(ICommand), typeof(ListSort), new PropertyMetadata(null, OnCommandChanged));

        public static SortField GetField(DependencyObject element)
        {
            return (SortField)element.GetValue(FieldProperty);
        }

        public static void SetField(DependencyObject element, SortField value)
        {
            element.SetValue(FieldProperty, value);
        }

        public static bool GetAscending(DependencyObject element)
        {
            return (bool)element.GetValue(AscendingProperty);
        }

        public static void SetAscending(DependencyObject element, bool value)
        {
            element.SetValue(AscendingProperty, value);
        }

        public static ICommand? GetCommand(DependencyObject element)
        {
            return (ICommand?)element.GetValue(CommandProperty);
        }

        public static void SetCommand(DependencyObject element, ICommand? value)
        {
            element.SetValue(CommandProperty, value);
        }

        /// <summary>명령이 처음 붙을 때 머리글 누름을 받기 시작하고, 떼면 그만 받는다.</summary>
        private static void OnCommandChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
        {
            if (!(element is UIElement list))
                return;

            if (e.OldValue == null && e.NewValue != null)
            {
                list.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler(OnHeaderClick));
            }
            else if (e.OldValue != null && e.NewValue == null)
            {
                list.RemoveHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler(OnHeaderClick));
            }
        }

        private static void OnHeaderClick(object sender, RoutedEventArgs e)
        {
            // 아이콘 열과 마지막 열 오른쪽의 빈 머리글은 Tag가 없어 정렬하지 않는다.
            if (!(sender is DependencyObject list) || !(e.OriginalSource is GridViewColumnHeader header) || !(header.Tag is SortField field))
                return;

            ICommand? command = GetCommand(list);

            if (command != null && command.CanExecute(field))
                command.Execute(field);
        }
    }
}
