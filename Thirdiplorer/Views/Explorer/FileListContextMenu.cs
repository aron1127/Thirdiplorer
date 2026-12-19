using System.IO;
using System.Windows.Controls;
using System.Windows.Input;
using Thirdiplorer.Models;
using Thirdiplorer.ViewModels.Explorer;

namespace Thirdiplorer.Views.Explorer
{
    /// <summary>
    /// 파일 목록의 줄을 오른쪽 버튼으로 눌렀을 때 뜨는 메뉴를 만든다.
    /// 항목마다 들어갈 메뉴가 달라(파일에만 "연결 프로그램", 실행 파일에만 "관리자 권한으로 실행",
    /// 검색 결과에만 "파일 위치 열기") 코드로 조립한다.
    /// 인자가 없는 명령은 선택 전체를 대상으로 한다 — 오른쪽 버튼을 누르는 순간 ListView가 그 줄을 이미 골라 둔다.
    /// </summary>
    internal static class FileListContextMenu
    {
        /// <param name="entry">누른 줄.</param>
        /// <param name="commands">파일 조작.</param>
        /// <param name="showOpenLocation">"파일 위치 열기"를 넣을지. 항목이 지금 보이는 폴더에 직접 들어 있지 않을 때(검색 결과 등) 참.</param>
        public static ContextMenu Build(FileListEntry entry, FileCommandsViewModel commands, bool showOpenLocation)
        {
            ContextMenu menu = new ContextMenu();

            menu.Items.Add(CreateItem("열기", commands.OpenEntryCommand, entry, "Enter"));

            if (entry.Info is FileInfo)
                menu.Items.Add(CreateItem("연결 프로그램...", commands.OpenWithCommand, entry, null));

            if (FileCommandsViewModel.CanRunAsAdministrator(entry))
                menu.Items.Add(CreateItem("관리자 권한으로 실행", commands.RunAsAdministratorCommand, entry, null));

            if (showOpenLocation)
                menu.Items.Add(CreateItem("파일 위치 열기", commands.OpenFileLocationCommand, entry, null));

            menu.Items.Add(new Separator());
            menu.Items.Add(CreateItem("복사 대기 목록에 담기", commands.StageCopyCommand, null, "Ctrl+C"));
            menu.Items.Add(CreateItem("이동 대기 목록에 담기", commands.StageMoveCommand, null, "Ctrl+X"));
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateItem("이름 바꾸기", commands.RenameCommand, null, "F2"));
            menu.Items.Add(CreateItem("삭제", commands.DeleteCommand, null, "Del"));
            menu.Items.Add(CreateItem("완전히 삭제", commands.DeletePermanentlyCommand, null, "Shift+Del"));
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateItem("바로 가기 만들기", commands.CreateShortcutCommand, null, null));
            menu.Items.Add(CreateItem("경로 복사", commands.CopySelectedPathsCommand, null, null));
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateItem("Windows 탐색기에서 보기", commands.RevealInExplorerCommand, entry.Info, null));
            menu.Items.Add(CreateItem("속성", commands.ShowPropertiesOfCommand, entry.Info, "Alt+Enter"));

            return menu;
        }

        private static MenuItem CreateItem(string header, ICommand command, object? parameter, string? gesture)
        {
            return new MenuItem
            {
                Header = header,
                Command = command,
                CommandParameter = parameter,
                InputGestureText = gesture ?? string.Empty
            };
        }
    }
}
