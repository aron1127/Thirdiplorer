using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Common;
using Thirdiplorer.Models;

namespace Thirdiplorer.ViewModels.Explorer
{
    /// <summary>항목 편집 — 삭제 · 이름 변경 · 새 폴더 · 바로 가기 · 선택 · 경로 복사.</summary>
    public sealed partial class FileCommandsViewModel
    {
        // ================= 삭제 =================

        /// <summary>선택한 항목을 한 번 확인한 뒤 모두 휴지통으로 보낸다(Delete).</summary>
        [RelayCommand]
        private void Delete()
        {
            DeleteSelection(false);
        }

        /// <summary>
        /// 선택한 항목을 휴지통을 거치지 않고 지운다(Shift+Delete). 되돌릴 수 없으므로 확인창의 기본 단추가 "아니오"다.
        /// </summary>
        [RelayCommand]
        private void DeletePermanently()
        {
            DeleteSelection(true);
        }

        /// <summary>휴지통으로 보내기와 영구 삭제는 묻는 말과 지우는 방법만 다르고 흐름이 같다.</summary>
        private void DeleteSelection(bool permanent)
        {
            if (!EnsureIdle())
                return;

            IReadOnlyList<FileListEntry> selection = _fileList.SelectedEntries;

            if (selection.Count == 0)
            {
                _dialogs.ShowMessage("삭제할 항목을 선택하여 주십시오.");

                return;
            }

            string subject = selection.Count == 1
                ? string.Format("\"{0}\"", selection[0].Name)
                : string.Format("{0}개 항목", selection.Count);

            bool confirmed = permanent
                ? _dialogs.ConfirmIrreversible(string.Format("{0}을(를) 완전히 삭제하시겠습니까?\n휴지통으로 가지 않으며 되돌릴 수 없습니다.", subject))
                : _dialogs.Confirm(string.Format("{0}을(를) 휴지통으로 보내시겠습니까?", subject));

            if (!confirmed)
                return;

            List<FileSystemInfo> targets = new List<FileSystemInfo>();

            foreach (FileListEntry entry in selection)
            {
                targets.Add(entry.Info);
            }

            string doing = permanent ? "삭제하는 중" : "휴지통으로 보내는 중";
            string scope = targets.Count == 1 ? targets[0].Name : string.Format("{0}개 항목", targets.Count);

            // 휴지통으로 보내는 일은 셸이 하므로 도중에 멈출 수 없다. 영구 삭제는 큰 폴더에서 오래 걸릴 수 있어 취소를 받는다.
            Func<CancellationToken, Task<DeleteResult>> delete = permanent
                ? token => _fileOperations.DeleteAsync(targets, token)
                : token => _fileOperations.RecycleAsync(targets);

            Func<CancellationTokenSource?, Task> operation = async cts =>
            {
                _status.ShowProgress(string.Format("{0}  {1}", doing, scope));

                DeleteResult result = await delete(cts != null ? cts.Token : CancellationToken.None);

                _status.ClearProgress();
                ReportFailures("삭제하지 못한 항목이 있습니다.", result.Failures);

                if (result.AnyDeleted)
                {
                    _status.ShowNotice(cts != null && cts.IsCancellationRequested ? "삭제를 취소했습니다 — 일부는 이미 지워졌습니다"
                        : permanent ? "삭제했습니다"
                        : "휴지통으로 보냈습니다");

                    _navigation.Refresh();
                }
            };

            if (permanent)
            {
                RunCancellable(cts => operation(cts));
            }
            else
            {
                _runner.Run(() => operation(null));
            }
        }

        // ================= 이름 변경 · 새 폴더 · 바로 가기 =================

        [RelayCommand]
        private void Rename()
        {
            if (!EnsureIdle())
                return;

            IReadOnlyList<FileListEntry> selection = _fileList.SelectedEntries;

            if (selection.Count != 1)
            {
                _dialogs.ShowMessage(selection.Count == 0
                    ? "이름을 변경할 항목을 선택하여 주십시오."
                    : "이름은 한 번에 하나만 변경하실 수 있습니다.");

                return;
            }

            FileSystemInfo target = selection[0].Info;

            // 파일은 확장자를 뺀 부분만 선택해 두어 바로 고쳐 쓸 수 있게 한다.
            int selectLength = target is FileInfo ? Path.GetFileNameWithoutExtension(target.Name).Length : -1;
            string? name = target.Name;

            while (true)
            {
                name = _dialogs.Prompt("새 이름을 입력하여 주십시오.", name, selectLength);

                if (name == null)
                    return;

                // "..\어딘가"나 빈 이름은 예외 없이 "성공"해 버리므로 이름으로 쓸 수 있는지 먼저 본다.
                string? problem = WindowsNames.Problem(name) ?? _fileOperations.Rename(target, name);

                if (problem == null)
                {
                    string parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(target.FullName)) ?? string.Empty;

                    _fileList.SelectAfterNextListing(Path.Combine(parent, name));
                    _navigation.Refresh();

                    return;
                }

                // 안내를 본 뒤 입력한 값을 고쳐 다시 시도할 수 있게 한다.
                _dialogs.ShowMessage(problem);
                selectLength = -1;
            }
        }

        [RelayCommand]
        private void CreateFolder()
        {
            DirectoryInfo? parent = _navigation.CurrentDirectory;

            if (parent == null)
            {
                _dialogs.ShowMessage("새 폴더를 만들 위치가 없습니다. 폴더를 먼저 열어 주십시오.");

                return;
            }

            CreateFolderIn(parent);
        }

        /// <summary>
        /// 그 폴더 안에 새 폴더를 만들고, 그 폴더를 열어 새 폴더를 고른 상태로 보인다.
        /// 트리의 오른쪽 버튼 메뉴는 지금 열린 폴더가 아닌 곳에도 만든다. 어느 쪽이든 이동(또는 새로 고침)을 거치므로
        /// 트리도 따라 펼치기의 다시 읽기로 새 폴더를 보인다.
        /// </summary>
        [RelayCommand]
        private void CreateFolderIn(DirectoryInfo? parent)
        {
            if (parent == null)
                return;

            string? name = "새 폴더";

            while (true)
            {
                name = _dialogs.Prompt("새 폴더 이름을 입력하여 주십시오.", name, -1);

                if (name == null)
                    return;

                string? problem = WindowsNames.Problem(name) ?? _fileOperations.CreateDirectory(parent.FullName, name);

                if (problem == null)
                    break;

                _dialogs.ShowMessage(problem);
            }

            _fileList.SelectAfterNextListing(Path.Combine(parent.FullName, name));

            if (PathNames.AreSame(_navigation.CurrentDirectory?.FullName, parent.FullName))
            {
                _navigation.Refresh();
            }
            else
            {
                _navigation.OpenDirectory(parent);
            }
        }

        /// <summary>선택한 항목 옆에 바로 가기를 만들고 고른다.</summary>
        [RelayCommand]
        private void CreateShortcut()
        {
            FileListEntry? entry = _fileList.SingleSelectedEntry;

            if (entry == null)
            {
                _dialogs.ShowMessage("바로가기를 만들 항목을 하나만 선택하여 주십시오.");

                return;
            }

            string? created = _shortcuts.CreateShortcut(entry.FullPath, out string? problem);

            if (created == null)
            {
                _dialogs.ShowMessage(problem ?? "바로가기를 만들 수 없습니다.");

                return;
            }

            _fileList.SelectAfterNextListing(created);
            _navigation.Refresh();
        }

        // ================= 선택 =================

        [RelayCommand]
        private void SelectAll()
        {
            _fileList.SelectAll();
        }

        [RelayCommand]
        private void ClearSelection()
        {
            _fileList.ClearSelection();
        }

        // ================= 경로 복사 =================

        /// <summary>상단 "Copy Path". 지금 열려 있는 폴더의 경로를 클립보드에 복사한다.</summary>
        [RelayCommand]
        private void CopyPath()
        {
            DirectoryInfo? current = _navigation.CurrentDirectory;

            if (current == null)
            {
                _dialogs.ShowMessage("복사할 경로가 없습니다. 폴더를 먼저 열어 주십시오.");

                return;
            }

            CopyPathOf(current);
        }

        /// <summary>그 폴더의 경로를 클립보드에 복사한다(트리의 오른쪽 버튼 메뉴).</summary>
        [RelayCommand]
        private void CopyPathOf(DirectoryInfo? directory)
        {
            if (directory != null)
                CopyText(directory.FullName, "경로를 복사했습니다");
        }

        /// <summary>선택한 항목들의 경로를 한 줄에 하나씩 클립보드에 복사한다(줄의 오른쪽 버튼 메뉴).</summary>
        [RelayCommand]
        private void CopySelectedPaths()
        {
            IReadOnlyList<FileListEntry> selection = _fileList.SelectedEntries;

            if (selection.Count == 0)
                return;

            List<string> paths = new List<string>(selection.Count);

            foreach (FileListEntry entry in selection)
            {
                paths.Add(entry.FullPath);
            }

            CopyText(string.Join(Environment.NewLine, paths),
                paths.Count == 1 ? "경로를 복사했습니다" : string.Format("{0}개 항목의 경로를 복사했습니다", paths.Count));
        }

        /// <summary>클립보드에 넣고 표시줄로 알린다. 다른 프로그램이 클립보드를 붙잡고 있어 실패하면 안내한다.</summary>
        private void CopyText(string text, string notice)
        {
            if (_clipboard.TrySetText(text))
            {
                _status.ShowNotice(notice);
            }
            else
            {
                _dialogs.ShowMessage("경로를 복사하지 못했습니다. 잠시 뒤 다시 시도하여 주십시오.");
            }
        }
    }
}
