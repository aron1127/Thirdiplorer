using System.Windows.Controls;
using System.Windows.Input;
using Thirdiplorer.ViewModels;
using Thirdiplorer.ViewModels.Explorer;

namespace Thirdiplorer.Views.Explorer
{
    /// <summary>
    /// 트리 노드를 오른쪽 버튼으로 눌렀을 때 뜨는 메뉴를 만든다.
    /// 명령이 여러 ViewModel(트리 · 파일 조작 · TabBar)에 흩어져 있어 코드로 조립한다.
    /// </summary>
    internal static class DirectoryTreeContextMenu
    {
        public static ContextMenu Build(DirectoryNodeViewModel node, MainViewModel main)
        {
            ContextMenu menu = new ContextMenu();

            menu.Items.Add(CreateItem("열기", main.Tree.OpenNodeCommand, node));
            menu.Items.Add(CreateItem("새 폴더", main.Commands.CreateFolderInCommand, node.Directory));
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateItem("경로 복사", main.Commands.CopyPathOfCommand, node.Directory));
            menu.Items.Add(CreateItem("TabBar에 추가", main.Tabs.AddDirectoryCommand, node.Directory));
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateItem("새로 고침", main.Tree.RefreshNodeCommand, node));
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateItem("Windows 탐색기에서 보기", main.Commands.RevealInExplorerCommand, node.Directory));
            menu.Items.Add(CreateItem("속성", main.Commands.ShowPropertiesOfCommand, node.Directory));

            return menu;
        }

        private static MenuItem CreateItem(string header, ICommand command, object parameter)
        {
            return new MenuItem
            {
                Header = header,
                Command = command,
                CommandParameter = parameter
            };
        }
    }
}
