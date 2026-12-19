using System.Windows;

namespace Thirdiplorer.Views.Shell
{
    /// <summary>
    /// TabBar 놓기. 폴더를 놓으면 즐겨찾기 탭으로 추가한다 — 파일 목록에서 끌어와도, Windows 탐색기에서 끌어와도 된다.
    /// 무엇을 끄는지는 <see cref="DataObject"/>의 표준 형식(<see cref="DataFormats.FileDrop"/>)으로만 본다.
    /// 파일 목록 쪽 끌기·놓기는 <c>Views/Explorer/FileListView</c>가 맡는다.
    /// </summary>
    public partial class MainWindow
    {
        private void OnTabBarDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None;
            e.Handled = true;
        }

        private void OnTabBarDrop(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
                _viewModel.Tabs.AddPaths(paths);
        }
    }
}
