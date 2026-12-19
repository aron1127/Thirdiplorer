using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Common;
using Thirdiplorer.Models;

namespace Thirdiplorer.ViewModels.Sharing
{
    /// <summary>서버 항목 삭제 · 이름 바꾸기.</summary>
    public sealed partial class SharingViewModel
    {
        [RelayCommand(CanExecute = nameof(IsConnected))]
        private void Delete()
        {
            if (!EnsureReady())
                return;

            List<FtpEntry> targets = _selection.ToList();

            if (targets.Count == 0)
            {
                _dialogs.ShowMessage("삭제할 항목을 선택하여 주십시오.");

                return;
            }

            string question = targets.Count == 1
                ? string.Format("서버에서 \"{0}\"을(를) 삭제하시겠습니까?", targets[0].Name)
                : string.Format("서버에서 {0}개 항목을 삭제하시겠습니까?", targets.Count);

            // FTP에는 휴지통이 없다. 파일 목록의 삭제(휴지통)와 다르다는 것을 늘 알린다.
            question += "\n서버에서 지운 항목은 되돌릴 수 없습니다.";

            if (targets.Any(entry => entry.Kind == FileEntryKind.Directory))
                question += "\n폴더는 안의 내용까지 모두 지워집니다.";

            // 되돌릴 수 없으므로 "아니오"가 기본이다 — Enter를 쳐도 지워지지 않는다.
            if (!_dialogs.ConfirmIrreversible(question))
                return;

            string folder = _currentPath!;

            Run(async cancellationToken =>
            {
                List<string> failures = new List<string>();

                foreach (FtpEntry entry in targets)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    try
                    {
                        await _ftp.DeleteAsync(entry.FullPath, entry.Kind == FileEntryKind.Directory, cancellationToken);
                    }
                    catch (Exception ex) when (!(ex is OperationCanceledException))
                    {
                        AppLog.Warn(ex);
                        failures.Add(FailureSummary.Line(entry.Name, DescribeError(ex)));
                    }
                }

                ReportFailures("삭제하지 못한 항목이 있습니다.", failures);

                await LoadFolderAsync(folder, cancellationToken);
            });
        }

        [RelayCommand(CanExecute = nameof(IsConnected))]
        private void Rename()
        {
            if (!EnsureReady())
                return;

            FtpEntry? entry = SingleSelection("이름을 바꿀 항목을 하나만 선택하여 주십시오.");

            if (entry == null)
                return;

            // 파일은 확장자를 뺀 부분만 선택해 두어 바로 고쳐 쓸 수 있게 한다.
            int selectLength = entry.Kind == FileEntryKind.File ? Path.GetFileNameWithoutExtension(entry.Name).Length : -1;
            string? name = PromptRemoteName("새 이름을 입력하여 주십시오.", entry.Name, selectLength);

            if (name == null || name == entry.Name)
                return;

            string folder = _currentPath!;
            string source = entry.FullPath;
            string target = CombineRemote(ParentOf(source) ?? "/", name);

            // 대소문자만 바꿀 때는 겹침을 확인하지 않는다. 대소문자를 가리지 않는 서버는 바꿀 이름이 "이미 있다"고 답한다.
            bool caseOnly = string.Equals(name, entry.Name, StringComparison.OrdinalIgnoreCase);

            Run(async cancellationToken =>
            {
                try
                {
                    if (!caseOnly && await _ftp.ExistsAsync(target, cancellationToken))
                    {
                        _dialogs.ShowMessage(string.Format("서버에 \"{0}\"이(가) 이미 있습니다.", name));

                        return;
                    }

                    await _ftp.RenameAsync(source, target, cancellationToken);
                }
                catch (Exception ex) when (!(ex is OperationCanceledException))
                {
                    AppLog.Warn(ex);
                    _dialogs.ShowMessage(string.Format("이름을 바꾸지 못했습니다.\n{0}\n\n{1}", entry.Name, DescribeError(ex)));

                    return;
                }

                await LoadFolderAsync(folder, cancellationToken);
            });
        }

        /// <summary>지금 보고 있는 서버 폴더에 새 폴더를 만든다.</summary>
        [RelayCommand(CanExecute = nameof(IsConnected))]
        private void CreateFolder()
        {
            if (!EnsureReady())
                return;

            string? name = PromptRemoteName("새 폴더 이름을 입력하여 주십시오.", "새 폴더", -1);

            if (name == null)
                return;

            string folder = _currentPath!;
            string target = CombineRemote(folder, name);

            Run(async cancellationToken =>
            {
                try
                {
                    // 있는 폴더를 "만들면" 서버는 그대로 두고 성공이라 답한다. 만든 줄 알고 지나가지 않게 먼저 알린다.
                    if (await _ftp.ExistsAsync(target, cancellationToken))
                    {
                        _dialogs.ShowMessage(string.Format("서버에 \"{0}\"이(가) 이미 있습니다.", name));

                        return;
                    }

                    await _ftp.CreateDirectoryAsync(target, cancellationToken);
                }
                catch (Exception ex) when (!(ex is OperationCanceledException))
                {
                    AppLog.Warn(ex);
                    _dialogs.ShowMessage(string.Format("폴더를 만들지 못했습니다.\n{0}\n\n{1}", name, DescribeError(ex)));

                    return;
                }

                await LoadFolderAsync(folder, cancellationToken);
            });
        }

        /// <summary>
        /// 서버에서 쓸 이름을 입력받는다. 쓸 수 없는 이름이면 안내하고 다시 묻는다. 취소하면 null.
        /// FTP 서버는 \ : * 같은 문자를 이름에 허용하므로 Windows 규칙 대신 '/'와 빈 이름 · "." · ".."만 막는다.
        /// </summary>
        /// <param name="selectLength">처음에 선택해 둘 글자 수. 음수면 전체.</param>
        private string? PromptRemoteName(string title, string initialName, int selectLength)
        {
            string? name = initialName;

            while (true)
            {
                name = _dialogs.Prompt(title, name, selectLength);

                if (name == null)
                    return null;

                if (!string.IsNullOrWhiteSpace(name) && name.IndexOf('/') < 0 && name != "." && name != "..")
                    return name;

                // 안내를 본 뒤 입력한 값을 고쳐 다시 시도할 수 있게 한다.
                _dialogs.ShowMessage("이름이 비어 있거나 '/'가 들어 있습니다. 다시 입력하여 주십시오.");
                selectLength = -1;
            }
        }
    }
}
