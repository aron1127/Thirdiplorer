using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Thirdiplorer.Controls;
using Thirdiplorer.ViewModels;
using Thirdiplorer.ViewModels.Explorer;

namespace Thirdiplorer.Views.Explorer
{
    /// <summary>
    /// 왼쪽 폴더 트리. 노드 상태는 <see cref="DirectoryTreeViewModel"/>과 바인딩으로 오가고,
    /// 여기에는 오른쪽 버튼 메뉴와 "따라 펼친 노드가 보이게 스크롤"만 남는다.
    /// </summary>
    public partial class DirectoryTreeView : UserControl
    {
        /// <summary>보이게 할 영역을 왼쪽으로 넓히는 폭. 트리 들여쓰기가 이보다 깊어질 일은 없다.</summary>
        private const double HorizontalReach = 10000;

        private DirectoryTreeViewModel? _tree;

        /// <summary><see cref="OnTreeItemRequestBringIntoView"/>가 스스로 낸 요청을 처리하는 중인지.</summary>
        private bool _bringingIntoView;

        public DirectoryTreeView()
        {
            InitializeComponent();

            DataContextChanged += OnDataContextChanged;
        }

        private MainViewModel? Main
        {
            get { return DataContext as MainViewModel; }
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_tree != null)
                _tree.RevealRequested -= OnRevealRequested;

            _tree = Main?.Tree;

            if (_tree != null)
                _tree.RevealRequested += OnRevealRequested;
        }

        // ================= 보이게 스크롤 =================

        private void OnRevealRequested(object? sender, DirectoryNodeViewModel node)
        {
            // 방금 펼친 조상의 자식 컨테이너는 다음 레이아웃에서 만들어지므로 그 뒤에 찾는다.
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => BringNodeIntoView(node));
        }

        /// <summary>
        /// 루트부터 노드까지 컨테이너를 찾아 내려가 마지막 것을 보이게 한다.
        /// 가상화된 트리는 화면 밖 항목의 컨테이너가 없으므로, 없으면 그 자리까지 스크롤해 만든다.
        /// </summary>
        private void BringNodeIntoView(DirectoryNodeViewModel node)
        {
            Stack<DirectoryNodeViewModel> path = new Stack<DirectoryNodeViewModel>();

            for (DirectoryNodeViewModel? current = node; current != null; current = current.Parent)
            {
                path.Push(current);
            }

            ItemsControl parent = DirectoryTree;
            TreeViewItem? container = null;

            while (path.Count > 0)
            {
                container = RealizeContainer(parent, path.Pop());

                if (container == null)
                    return;

                parent = container;
            }

            container?.BringIntoView();
        }

        /// <summary>
        /// 노드를 보이게 하는 요청(선택 · 초점 · 위의 스크롤)을 세로로만 맞춘다.
        /// 기본 동작은 노드 전체(깊은 들여쓰기 · 긴 이름 · 펼친 자식)를 보이려고 가로로도 스크롤해 펼침 화살표를 가린다.
        /// 왼쪽으로 크게 넓힌 영역을 대신 요청하면 가로 위치는 왼쪽 끝에 머문다.
        /// </summary>
        private void OnTreeItemRequestBringIntoView(object sender, RequestBringIntoViewEventArgs e)
        {
            // 아래에서 다시 요청할 때도 이 처리기를 지나므로 그때는 그대로 올려 보낸다.
            if (_bringingIntoView || !(sender is TreeViewItem item))
                return;

            e.Handled = true;

            double headerHeight = item.Template?.FindName("PART_Header", item) is FrameworkElement header
                ? header.ActualHeight
                : item.ActualHeight;

            _bringingIntoView = true;

            try
            {
                item.BringIntoView(new Rect(-HorizontalReach, 0, item.ActualWidth + HorizontalReach, headerHeight));
            }
            finally
            {
                _bringingIntoView = false;
            }
        }

        private static TreeViewItem? RealizeContainer(ItemsControl parent, object item)
        {
            if (parent.ItemContainerGenerator.ContainerFromItem(item) is TreeViewItem ready)
                return ready;

            parent.UpdateLayout();

            if (parent.ItemContainerGenerator.ContainerFromItem(item) is TreeViewItem laidOut)
                return laidOut;

            int index = parent.Items.IndexOf(item);
            // 그 컨트롤 자신의 항목 패널만 찾는다. 자식 TreeViewItem 안의 패널은 손자 항목의 것이다.
            VirtualizingStackPanel? panel = VisualTreeSearch.FindDescendant<VirtualizingStackPanel>(parent, child => child is TreeViewItem);

            if (index < 0 || panel == null)
                return null;

            panel.BringIndexIntoViewPublic(index);

            return parent.ItemContainerGenerator.ContainerFromItem(item) as TreeViewItem;
        }

        // ================= 끌어다 놓기 =================

        /// <summary>파일 · 폴더를 트리의 폴더 위에 놓으면 그 폴더로 복사하거나 옮긴다(<see cref="FileDrop"/>의 규칙).</summary>
        private void OnTreeDragOver(object sender, DragEventArgs e)
        {
            e.Effects = FileDrop.EffectFor(e, DropTargetAt(e));
            e.Handled = true;
        }

        private void OnTreeDrop(object sender, DragEventArgs e)
        {
            MainViewModel? main = Main;
            string? target = DropTargetAt(e);

            if (main == null || target == null || !FileDrop.TryGetDrop(e, target, out string[] paths, out bool move))
                return;

            // 놓기 처리가 끝난 뒤에 시작한다. 여기서 바로 안내창을 띄우면 끌어온 쪽 프로그램이 그 창이 닫힐 때까지 멈춘다.
            Dispatcher.BeginInvoke(new Action(() => main.Commands.DropFiles(paths, new DirectoryInfo(target), move)));
        }

        /// <summary>마우스 아래 노드의 폴더. 노드 위가 아니면 null(놓을 수 없다).</summary>
        private static string? DropTargetAt(DragEventArgs e)
        {
            TreeViewItem? row = VisualTreeSearch.FindAncestor<TreeViewItem>(e.OriginalSource as DependencyObject);

            return row != null && row.DataContext is DirectoryNodeViewModel node ? node.Directory.FullName : null;
        }

        // ================= 오른쪽 버튼 메뉴 =================

        /// <summary>노드 위에서 누르면 그 노드의 메뉴를 띄운다. 누른 노드를 고르거나 그 폴더로 이동하지는 않는다.</summary>
        private void OnTreeContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            MainViewModel? main = Main;
            TreeViewItem? row = VisualTreeSearch.FindAncestor<TreeViewItem>(e.OriginalSource as DependencyObject);

            if (main == null || row == null || !(row.DataContext is DirectoryNodeViewModel node))
                return;

            e.Handled = true;

            if (!main.Commands.IsContextMenuAllowed())
                return;

            ContextMenu menu = DirectoryTreeContextMenu.Build(node, main);
            menu.PlacementTarget = row;
            menu.IsOpen = true;
        }
    }
}
