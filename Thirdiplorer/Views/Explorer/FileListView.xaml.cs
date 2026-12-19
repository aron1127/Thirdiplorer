using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Thirdiplorer.Controls;
using Thirdiplorer.Models;
using Thirdiplorer.ViewModels;
using Thirdiplorer.ViewModels.Explorer;
using Thirdiplorer.Views.Sharing;

namespace Thirdiplorer.Views.Explorer
{
    /// <summary>
    /// 파일 목록. 일은 ViewModel이 하고, 여기에는 바인딩으로 표현할 수 없는 것만 남는다 —
    /// 선택 동기화와 선택 요청, 두 번 누르기 · Enter · Space, 오른쪽 버튼 메뉴, 열 머리글 정렬, 끌어다 놓기.
    ///
    /// 끌어다 놓기는 <see cref="DataObject"/>로만 주고받는다. 로컬 파일은 표준 형식(<see cref="DataFormats.FileDrop"/>)으로
    /// 보내므로 Windows 탐색기 · TabBar · FTP 목록 어디에도 놓을 수 있고, 받는 것은 FTP 목록에서 끌어온 항목(다운로드)뿐이다.
    /// </summary>
    public partial class FileListView : UserControl
    {
        private FileListViewModel? _fileList;

        /// <summary>줄 위에서 눌러 끌기 시작했는지 가려낸다.</summary>
        private readonly DragGesture _drag = new DragGesture();

        /// <summary>여러 줄을 고른 채 누른 줄. 끌지 않고 떼면 이 줄만 고른다(<see cref="DragSelection"/>).</summary>
        private ListViewItem? _pressedInSelection;

        /// <summary><see cref="SelectPaths"/>가 선택을 한꺼번에 바꾸는 중인지. 그동안은 선택 변경을 ViewModel에 넘기지 않는다.</summary>
        private bool _selectingPaths;

        public FileListView()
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
            if (_fileList != null)
            {
                _fileList.SelectionRequested -= OnSelectionRequested;
                _fileList.PropertyChanged -= OnFileListPropertyChanged;
            }

            _fileList = Main?.FileList;

            if (_fileList != null)
            {
                _fileList.SelectionRequested += OnSelectionRequested;
                _fileList.PropertyChanged += OnFileListPropertyChanged;
            }

            RestoreColumnWidths();
            ShowLocationColumn(_fileList != null && _fileList.IsShowingSearch);
        }

        // ================= 검색 결과의 위치 열 =================

        /// <summary>위치 열을 처음 보일 때의 너비.</summary>
        private const double DefaultLocationWidth = 280;

        /// <summary>위치 열을 숨기기 전의 너비. 다음 검색 때 그 너비로 다시 보인다.</summary>
        private double _locationWidth = DefaultLocationWidth;

        private void OnFileListPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(FileListViewModel.IsShowingSearch) && _fileList != null)
                ShowLocationColumn(_fileList.IsShowingSearch);
        }

        /// <summary>
        /// "Location" 열(항목이 든 폴더)을 검색 결과를 볼 때만 보인다. GridView의 열은 숨길 수 없어 너비를 0으로 만든다.
        /// </summary>
        private void ShowLocationColumn(bool show)
        {
            if (show)
            {
                if (LocationColumn.Width == 0)
                    LocationColumn.Width = _locationWidth;

                return;
            }

            // 사용자가 맞춰 둔 너비를 기억한다. "내용에 맞춤"(NaN)이었으면 실제로 그려진 너비를 쓴다.
            double current = double.IsNaN(LocationColumn.Width) ? LocationColumn.ActualWidth : LocationColumn.Width;

            if (current > 0)
                _locationWidth = current;

            LocationColumn.Width = 0;
        }

        // ================= 열 너비 기억 =================

        /// <summary>너비를 기억하는 열(Name · Date Modified · Type · Size). 맨 앞의 아이콘 열은 너비가 고정이라 뺀다.</summary>
        private const int FirstSizableColumn = 1;
        private const int SizableColumnCount = 4;

        /// <summary>열 너비 변경을 받도록 걸어 두었는지. 한 번만 건다.</summary>
        private bool _watchingColumnWidths;

        /// <summary>
        /// 지난번에 맞춰 둔 열 너비를 되돌리고, 그 뒤로 사용자가 열을 끌어 바꿀 때마다 적어 둔다.
        /// 닫을 때 한 번 읽는 방식은 이 컨트롤이 닫히는 시점을 알 수 없어 쓰지 않는다.
        /// </summary>
        private void RestoreColumnWidths()
        {
            WindowLayoutViewModel? layout = Main?.Layout;

            if (layout == null || !(FileEntryList.View is GridView view) || view.Columns.Count < FirstSizableColumn + SizableColumnCount)
                return;

            if (layout.ColumnWidths.Count == SizableColumnCount)
            {
                for (int i = 0; i < SizableColumnCount; i++)
                {
                    view.Columns[FirstSizableColumn + i].Width = layout.ColumnWidths[i];
                }
            }

            if (_watchingColumnWidths)
                return;

            _watchingColumnWidths = true;

            DependencyPropertyDescriptor width = DependencyPropertyDescriptor.FromProperty(GridViewColumn.WidthProperty, typeof(GridViewColumn));

            for (int i = 0; i < SizableColumnCount; i++)
            {
                // 목록은 창과 수명이 같아 떼지 않는다.
                width.AddValueChanged(view.Columns[FirstSizableColumn + i], OnColumnWidthChanged);
            }
        }

        private void OnColumnWidthChanged(object? sender, EventArgs e)
        {
            WindowLayoutViewModel? layout = Main?.Layout;

            if (layout == null || !(FileEntryList.View is GridView view))
                return;

            List<double> widths = new List<double>(SizableColumnCount);

            for (int i = 0; i < SizableColumnCount; i++)
            {
                GridViewColumn column = view.Columns[FirstSizableColumn + i];

                // 머리글 경계를 두 번 누르면 너비가 "내용에 맞춤"(NaN)이 된다. 그때는 실제로 그려진 너비를 적는다.
                double value = double.IsNaN(column.Width) ? column.ActualWidth : column.Width;

                // 아직 그려지지 않아 너비를 알 수 없으면 이번에는 적지 않는다(앞서 적은 값을 지킨다).
                if (!double.IsFinite(value) || value <= 0)
                    return;

                widths.Add(value);
            }

            layout.ColumnWidths.Clear();
            layout.ColumnWidths.AddRange(widths);
        }

        // ================= 선택 =================

        /// <summary>ListView의 선택은 바인딩할 수 없으므로 바뀔 때마다 ViewModel에 알린다.</summary>
        private void OnFileListSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // 선택을 한꺼번에 바꾸는 중이다. 끝나고 한 번만 알린다.
            if (_selectingPaths)
                return;

            PushSelectionToViewModel();
        }

        private void PushSelectionToViewModel()
        {
            if (_fileList == null)
                return;

            List<FileListEntry> selected = new List<FileListEntry>();

            foreach (object item in FileEntryList.SelectedItems)
            {
                if (item is FileListEntry entry)
                    selected.Add(entry);
            }

            _fileList.UpdateSelection(selected);
        }

        private void OnSelectionRequested(object? sender, FileListSelectionRequest request)
        {
            switch (request.Kind)
            {
                case FileListSelectionKind.SelectAll:
                    FileEntryList.SelectAll();
                    break;

                case FileListSelectionKind.Clear:
                    FileEntryList.UnselectAll();
                    break;

                case FileListSelectionKind.Paths:
                    SelectPaths(request.Paths, request.KeepScroll);
                    break;
            }
        }

        /// <summary>
        /// 목록을 갈아 끼운 직후에 불린다. 경로가 맞는 항목을 고르고, 스크롤 위치를 지키거나 고른 항목으로 옮긴다.
        /// 이 순간은 아직 레이아웃 전이라 스크롤 뷰어에 옛 위치가 남아 있다.
        /// </summary>
        private void SelectPaths(IReadOnlyCollection<string> paths, bool keepScroll)
        {
            ScrollViewer? scroller = VisualTreeSearch.FindDescendant<ScrollViewer>(FileEntryList);
            double offset = scroller?.VerticalOffset ?? 0;

            HashSet<string> wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string path in paths)
            {
                wanted.Add(Path.TrimEndingDirectorySeparator(path));
            }

            FileListEntry? first = null;

            // 한 줄 더할 때마다 SelectionChanged가 오고, 그때마다 선택 전체를 ViewModel에 넘기면 줄 수의 제곱만큼 일한다
            // (큰 폴더를 모두 고른 채 새로 고치면 창이 멈춘다). 다 고른 뒤 한 번만 넘긴다.
            _selectingPaths = true;

            try
            {
                FileEntryList.SelectedItems.Clear();

                foreach (object item in FileEntryList.Items)
                {
                    if (!(item is FileListEntry entry) || !wanted.Contains(Path.TrimEndingDirectorySeparator(entry.FullPath)))
                        continue;

                    FileEntryList.SelectedItems.Add(entry);
                    first ??= entry;
                }
            }
            finally
            {
                _selectingPaths = false;
            }

            PushSelectionToViewModel();

            if (keepScroll)
            {
                // 목록을 갈아 끼우면 레이아웃 때 맨 위로 돌아간다. 그 뒤에 되돌린다.
                if (scroller != null)
                    Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => scroller.ScrollToVerticalOffset(offset));
            }
            else if (first != null)
            {
                FileEntryList.ScrollIntoView(first);
            }

            // 키보드 조작(화살표 · Enter)이 고른 항목에서 이어지도록 초점도 옮긴다.
            if (first != null && FileEntryList.IsKeyboardFocusWithin)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
                {
                    if (FileEntryList.ItemContainerGenerator.ContainerFromItem(first) is ListViewItem row)
                        row.Focus();
                });
            }
        }

        // ================= 열기 · 미리보기 · 메뉴 =================

        private void OnFileItemDoubleClick(object sender, MouseButtonEventArgs e)
        {
            MainViewModel? main = Main;

            if (main != null && sender is ListViewItem row && row.Content is FileListEntry entry)
                main.Commands.OpenEntryCommand.Execute(entry);
        }

        /// <summary>Enter는 열기(여러 개를 골랐으면 폴더는 합쳐 보기, 파일은 각각 열기), Space는 미리보기.</summary>
        private void OnFileItemPreviewKeyDown(object sender, KeyEventArgs e)
        {
            MainViewModel? main = Main;

            if (main == null || !(sender is ListViewItem row) || !(row.Content is FileListEntry entry))
                return;

            if (e.Key == Key.Enter)
            {
                e.Handled = true;

                if (FileEntryList.SelectedItems.Count > 1)
                {
                    main.Commands.OpenSelected();
                }
                else
                {
                    main.Commands.OpenEntryCommand.Execute(entry);
                }
            }
            else if (e.Key == Key.Space && FileEntryList.SelectedItems.Count == 1)
            {
                e.Handled = true;
                main.Commands.Preview(entry);
            }
        }

        /// <summary>
        /// 오른쪽 버튼 메뉴. 줄 위에서 눌렀으면 그 줄의 메뉴를 띄우고, 빈 곳이면 ListView 기본 메뉴(새 폴더 · 붙여넣기)를 둔다.
        /// Manager에서 잠갔으면 빈 곳 메뉴까지 막는다 — 새 폴더 · 붙여넣기도 파일을 바꾸는 메뉴다.
        /// 오른쪽 버튼을 누르는 순간 ListView가 그 줄을 이미 선택해 두므로 메뉴의 명령은 선택을 대상으로 한다.
        /// </summary>
        private void OnFileListContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            MainViewModel? main = Main;

            if (main == null)
                return;

            if (!main.Commands.IsContextMenuAllowed())
            {
                e.Handled = true;

                return;
            }

            ListViewItem? row = ItemsControl.ContainerFromElement(FileEntryList, e.OriginalSource as DependencyObject) as ListViewItem;

            if (row == null || !(row.Content is FileListEntry entry))
                return;

            e.Handled = true;

            ContextMenu menu = FileListContextMenu.Build(entry, main.Commands, !IsInShownFolder(entry, main.FileList));
            menu.PlacementTarget = row;
            menu.IsOpen = true;
        }

        /// <summary>항목이 지금 보이는 폴더에 직접 들어 있는지. 아니면(검색 결과 등) 메뉴에 "파일 위치 열기"를 넣는다.</summary>
        private static bool IsInShownFolder(FileListEntry entry, FileListViewModel fileList)
        {
            string? parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(entry.FullPath));

            return parent != null && fileList.IsShowingDirectory(parent);
        }

        // ================= 끌어다 놓기 =================

        private void OnFileListPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            ListViewItem? row = ItemsControl.ContainerFromElement(FileEntryList, e.OriginalSource as DependencyObject) as ListViewItem;
            bool onRow = row != null;

            _drag.Press(onRow ? e.GetPosition(null) : (Point?)null);
            _pressedInSelection = DragSelection.HoldIfSelected(FileEntryList, row, e);

            // 빈 곳을 눌러도 목록이 초점을 받게 한다. ListView는 줄이 아닌 곳을 눌렀을 때 초점을 가져가지 않아,
            // 경로란에서 이동한 뒤 목록을 누르고 Ctrl+V · Ctrl+C를 쳐도 키가 경로란으로 간다.
            if (!onRow && !FileEntryList.IsKeyboardFocusWithin)
                FileEntryList.Focus();
        }

        private void OnFileListPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            DragSelection.ReleaseClick(FileEntryList, _pressedInSelection);
            _pressedInSelection = null;
        }

        private void OnFileListMouseMove(object sender, MouseEventArgs e)
        {
            // 조금 움직인 것은 클릭이나 범위 선택으로 본다.
            if (_fileList == null || !_drag.TryBegin(e.LeftButton, e.GetPosition(null)))
                return;

            _pressedInSelection = null;

            List<string> paths = new List<string>();

            foreach (FileListEntry entry in _fileList.SelectedEntries)
            {
                paths.Add(entry.FullPath);
            }

            if (paths.Count == 0)
                return;

            // 복사 · 이동을 잠갔으면 바로 가기(Link)만 허락한다. TabBar 추가는 Link로 받으므로 그대로 되고,
            // 탐색기에 놓으면 복사 대신 바로 가기가 생긴다. 잠그지 않았으면 받는 쪽(이 앱의 폴더 줄 · 트리 · 탐색기)이
            // 같은 드라이브인지에 따라 이동이나 복사를 고른다.
            bool transferLocked = Main?.Manager.Settings.FileTransferLocked ?? false;
            DragDropEffects allowed = transferLocked ? DragDropEffects.Link : DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link;

            DataObject data = new DataObject(DataFormats.FileDrop, paths.ToArray());
            DragDrop.DoDragDrop(FileEntryList, data, allowed);
        }

        /// <summary>
        /// 파일 목록이 받는 것은 둘이다. FTP 목록에서 끌어온 항목은 내려받고, 파일 · 폴더(이 앱의 목록이나 Windows 탐색기에서
        /// 끌어온 것)는 놓은 폴더로 복사하거나 옮긴다(<see cref="FileDrop"/>의 규칙).
        /// </summary>
        private void OnFileListDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(FtpListView.FtpEntryFormat) ? DragDropEffects.Copy : FileDrop.EffectFor(e, DropTargetAt(e));
            e.Handled = true;
        }

        /// <summary>
        /// 마우스 아래의 놓을 폴더. 폴더 줄 위면 그 폴더, 그 밖(빈 곳 · 파일 줄)이면 지금 열려 있는 폴더다.
        /// 검색 결과처럼 폴더 하나의 목록이 아닐 때는 빈 곳에 놓을 수 없다(어디로 갈지 알 수 없다).
        /// </summary>
        private string? DropTargetAt(DragEventArgs e)
        {
            MainViewModel? main = Main;

            if (main == null)
                return null;

            ListViewItem? row = ItemsControl.ContainerFromElement(FileEntryList, e.OriginalSource as DependencyObject) as ListViewItem;

            if (row != null && row.Content is FileListEntry entry && entry.Info is DirectoryInfo)
                return entry.FullPath;

            DirectoryInfo? current = main.Commands.CurrentDirectory;

            return current != null && main.FileList.IsShowingDirectory(current.FullName) ? current.FullName : null;
        }

        private void OnFileListDrop(object sender, DragEventArgs e)
        {
            MainViewModel? main = Main;

            if (main == null)
                return;

            string? target = DropTargetAt(e);

            if (target != null && FileDrop.TryGetDrop(e, target, out string[] paths, out bool move))
            {
                // 놓기 처리가 끝난 뒤에 시작한다. 여기서 바로 안내창(잠금 · 덮어쓰기 확인)을 띄우면
                // 끌어온 쪽 프로그램(Windows 탐색기)이 그 창이 닫힐 때까지 멈춘다.
                Dispatcher.BeginInvoke(new Action(() => main.Commands.DropFiles(paths, new DirectoryInfo(target), move)));

                return;
            }

            if (e.Data.GetData(FtpListView.FtpEntryFormat) is FtpEntry[] entries)
                main.Sharing.DownloadEntries(entries);
        }
    }
}
