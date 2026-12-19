using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Thirdiplorer.Controls;
using Thirdiplorer.Models;
using Thirdiplorer.ViewModels;
using Thirdiplorer.ViewModels.Explorer;
using Thirdiplorer.ViewModels.Sharing;

namespace Thirdiplorer.Views.Sharing
{
    /// <summary>
    /// FTP 서버 목록. 내용은 <see cref="SharingViewModel"/>과 바인딩으로 오가고,
    /// 여기에는 선택 동기화와 선택 요청, 두 번 누르기, 끌어다 놓기만 남는다.
    /// </summary>
    public partial class FtpListView : UserControl
    {
        /// <summary>FTP 목록에서 끌어낸 항목(<see cref="FtpEntry"/> 배열)을 담는 끌어다 놓기 형식. 이 앱 안에서만 쓴다.</summary>
        public const string FtpEntryFormat = "Thirdiplorer.FtpEntry";

        private SharingViewModel? _sharing;

        /// <summary>줄 위에서 눌러 끌기 시작했는지 가려낸다.</summary>
        private readonly DragGesture _drag = new DragGesture();

        /// <summary>여러 줄을 고른 채 누른 줄. 끌지 않고 떼면 이 줄만 고른다(<see cref="DragSelection"/>).</summary>
        private ListViewItem? _pressedInSelection;

        public FtpListView()
        {
            InitializeComponent();

            DataContextChanged += OnDataContextChanged;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_sharing != null)
                _sharing.SelectionRequested -= OnSelectionRequested;

            _sharing = (DataContext as MainViewModel)?.Sharing;

            if (_sharing != null)
                _sharing.SelectionRequested += OnSelectionRequested;
        }

        // ================= 선택 =================

        /// <summary>
        /// ListView의 선택은 바인딩할 수 없으므로 바뀔 때마다 ViewModel에 알린다.
        /// 줄마다 IsSelected를 묶으면 가상화된 목록에서 화면 밖 줄의 선택이 빠진다(Ctrl+A 뒤 삭제가 일부만 지운다).
        /// </summary>
        private void OnListSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _sharing?.UpdateSelection(EntryList.SelectedItems);
        }

        private void OnSelectionRequested(object? sender, FileListSelectionRequest request)
        {
            if (request.Kind == FileListSelectionKind.SelectAll)
            {
                EntryList.SelectAll();
            }
            else if (request.Kind == FileListSelectionKind.Clear)
            {
                EntryList.UnselectAll();
            }
        }

        private void OnItemDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (_sharing != null && sender is ListViewItem row && row.Content is FtpEntry entry)
                _sharing.OpenEntry(entry);
        }

        // ================= 끌어다 놓기 =================

        private void OnListPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            ListViewItem? row = ItemsControl.ContainerFromElement(EntryList, e.OriginalSource as DependencyObject) as ListViewItem;

            _drag.Press(row != null ? e.GetPosition(null) : (Point?)null);
            _pressedInSelection = DragSelection.HoldIfSelected(EntryList, row, e);
        }

        private void OnListPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            DragSelection.ReleaseClick(EntryList, _pressedInSelection);
            _pressedInSelection = null;
        }

        /// <summary>고른 줄(파일 · 폴더)을 끌어 파일 목록에 놓으면 내려받는다.</summary>
        private void OnListMouseMove(object sender, MouseEventArgs e)
        {
            if (!_drag.TryBegin(e.LeftButton, e.GetPosition(null)))
                return;

            _pressedInSelection = null;

            FtpEntry[] entries = EntryList.SelectedItems.OfType<FtpEntry>().ToArray();

            if (entries.Length > 0)
                DragDrop.DoDragDrop(EntryList, new DataObject(FtpEntryFormat, entries), DragDropEffects.Copy);
        }

        /// <summary>
        /// FTP 목록은 로컬 파일 · 폴더(이 앱의 파일 목록 또는 Windows 탐색기)만 받는다(업로드).
        /// 복사 · 이동 잠금이면 파일 목록이 Link만 허락하고 끌기를 시작하는데, FTP 전송은 Sharing 잠금이 따로 맡으므로
        /// 보낸 쪽이 허락한 효과(Copy가 없으면 Link)로 받는다.
        /// </summary>
        private void OnListDragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.None;
            }
            else
            {
                e.Effects = (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : e.AllowedEffects & DragDropEffects.Link;
            }

            e.Handled = true;
        }

        private void OnListDrop(object sender, DragEventArgs e)
        {
            if (_sharing != null && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
                _sharing.UploadPaths(paths);
        }
    }
}
