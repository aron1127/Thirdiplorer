using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.Tests.Support;
using Xunit;

namespace Thirdiplorer.Tests
{
    /// <summary>
    /// 파일 조작 명령을 창 없이 끝에서 끝까지 돌려 본다(<see cref="TestShell"/>) —
    /// 선택 → 명령 → 임시 폴더의 실제 결과 · 안내 · 표시줄 · 다시 읽은 목록.
    /// </summary>
    public class FileCommandsViewModelTests
    {
        // ================= 담기 · 붙여넣기 =================

        [Fact]
        public void StagingWithoutSelectionOnlyTellsTheUser()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    await shell.OpenAsync(shell.Temp.Path);

                    shell.Commands.StageCopyCommand.Execute(null);

                    Assert.Empty(shell.Commands.CopyQueue.Entries);
                    Assert.Single(shell.Dialogs.Messages);
                }
            });
        }

        [Fact]
        public void CopyThenPasteCopiesIntoTheOpenFolderAndKeepsTheQueue()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string source = shell.Temp.CreateFile(@"from\a.txt", "hello");
                    string target = shell.Temp.CreateDirectory("to");

                    await shell.OpenAsync(Path.GetDirectoryName(source)!);
                    shell.Select("a.txt");
                    shell.Commands.StageCopyCommand.Execute(null);

                    Assert.Equal("a.txt", shell.Commands.CopyQueue.Entries.Single().Name);
                    Assert.Equal("1개 항목을 복사 대기 목록에 담았습니다", shell.Status.Text);

                    await shell.OpenAsync(target);
                    shell.Commands.PasteCommand.Execute(null);
                    await shell.WaitIdleAsync();
                    await shell.WaitForNameAsync("a.txt");

                    Assert.Equal("hello", File.ReadAllText(Path.Combine(target, "a.txt")));
                    Assert.True(File.Exists(source));
                    Assert.Empty(shell.Dialogs.Messages);
                    Assert.Equal("1개 항목을 복사했습니다", shell.Status.Text);
                    Assert.False(shell.Commands.CanCancel);
                    Assert.False(shell.Status.HasProgressBar);

                    // 복사 목록은 남는다 — 같은 것을 다른 폴더에 또 붙여넣을 수 있다.
                    Assert.Equal("a.txt", shell.Commands.CopyQueue.Entries.Single().Name);

                    string second = shell.Temp.CreateDirectory("to2");
                    await shell.OpenAsync(second);
                    shell.Commands.PasteCommand.Execute(null);
                    await shell.WaitIdleAsync();
                    await shell.WaitForNameAsync("a.txt");

                    Assert.Equal("hello", File.ReadAllText(Path.Combine(second, "a.txt")));
                }
            });
        }

        [Fact]
        public void CutThenPasteMovesTheFile()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string source = shell.Temp.CreateFile(@"from\a.txt");
                    string target = shell.Temp.CreateDirectory("to");

                    await shell.OpenAsync(Path.GetDirectoryName(source)!);
                    shell.Select("a.txt");
                    shell.Commands.StageMoveCommand.Execute(null);

                    await shell.OpenAsync(target);
                    shell.Commands.PasteCommand.Execute(null);
                    await shell.WaitIdleAsync();
                    await shell.WaitForNameAsync("a.txt");

                    Assert.False(File.Exists(source));
                    Assert.True(File.Exists(Path.Combine(target, "a.txt")));
                    Assert.Empty(shell.Commands.MoveQueue.Entries);
                }
            });
        }

        [Fact]
        public void PasteUsesTheQueueStagedLast()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile(@"from\copy.txt");
                    shell.Temp.CreateFile(@"from\move.txt");
                    string from = shell.Temp.Combine("from");
                    string target = shell.Temp.CreateDirectory("to");

                    await shell.OpenAsync(from);
                    shell.Select("copy.txt");
                    shell.Commands.StageCopyCommand.Execute(null);
                    shell.Select("move.txt");
                    shell.Commands.StageMoveCommand.Execute(null);

                    await shell.OpenAsync(target);
                    shell.Commands.PasteCommand.Execute(null);
                    await shell.WaitIdleAsync();
                    await shell.WaitForNameAsync("move.txt");

                    // 마지막에 담은 이동 대기 목록만 처리되고, 복사 대기 목록은 그대로 남는다.
                    Assert.False(File.Exists(Path.Combine(from, "move.txt")));
                    Assert.False(File.Exists(Path.Combine(target, "copy.txt")));
                    Assert.Single(shell.Commands.CopyQueue.Entries);
                }
            });
        }

        [Fact]
        public void PasteWithNothingStagedShowsANotice()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    await shell.OpenAsync(shell.Temp.Path);

                    shell.Commands.PasteCommand.Execute(null);

                    Assert.StartsWith("붙여넣을 항목이 없습니다", shell.Status.Text);
                    Assert.Empty(shell.Dialogs.Messages);
                }
            });
        }

        [Fact]
        public void TransferLockBlocksStagingAndPasting()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("a.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt");
                    shell.Settings.FileTransferLocked = true;

                    shell.Commands.StageCopyCommand.Execute(null);
                    shell.Commands.PasteCommand.Execute(null);

                    // 담기와 붙여넣기 모두 막히고, 그때마다 왜 안 되는지 알린다.
                    Assert.Empty(shell.Commands.CopyQueue.Entries);
                    Assert.Null(shell.Clipboard.Files);
                    Assert.Equal(2, shell.Dialogs.Messages.Count);
                    Assert.All(shell.Dialogs.Messages, message => Assert.Contains("잠겨 있습니다", message));
                }
            });
        }

        [Fact]
        public void FailedItemsStayInTheQueue()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string source = shell.Temp.CreateFile(@"from\a.txt");
                    string target = shell.Temp.CreateDirectory("to");

                    await shell.OpenAsync(Path.GetDirectoryName(source)!);
                    shell.Select("a.txt");
                    shell.Commands.StageCopyCommand.Execute(null);
                    File.Delete(source);

                    await shell.OpenAsync(target);
                    shell.Commands.PasteCommand.Execute(null);
                    await shell.WaitIdleAsync();

                    Assert.Single(shell.Commands.CopyQueue.Entries);
                    Assert.Contains("복사하지 못한 항목이 있습니다", Assert.Single(shell.Dialogs.Messages));
                }
            });
        }

        [Fact]
        public void PasteIntoAFolderDeletedOutsideOnlyTellsTheUser()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string source = shell.Temp.CreateFile(@"from\a.txt");
                    string target = shell.Temp.CreateDirectory("to");

                    await shell.OpenAsync(Path.GetDirectoryName(source)!);
                    shell.Select("a.txt");
                    shell.Commands.StageCopyCommand.Execute(null);

                    await shell.OpenAsync(target);
                    Directory.Delete(target);
                    shell.Commands.PasteCommand.Execute(null);

                    Assert.Contains("대상 폴더를 찾을 수 없습니다", Assert.Single(shell.Dialogs.Messages));
                    Assert.Single(shell.Commands.CopyQueue.Entries);
                    Assert.False(shell.Commands.IsBusy);
                    Assert.False(shell.Commands.CanCancel);
                }
            });
        }

        [Fact]
        public void OverwriteIsAskedOncePerRunAndDecliningKeepsTheItem()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string source = shell.Temp.CreateFile(@"from\a.txt", "new");
                    string existing = shell.Temp.CreateFile(@"to\a.txt", "old");

                    await shell.OpenAsync(Path.GetDirectoryName(source)!);
                    shell.Select("a.txt");
                    shell.Commands.StageCopyCommand.Execute(null);
                    shell.Dialogs.ConfirmAnswer = false;

                    await shell.OpenAsync(Path.GetDirectoryName(existing)!);
                    shell.Commands.PasteCommand.Execute(null);
                    await shell.WaitIdleAsync();

                    Assert.Equal(1, shell.Dialogs.ConfirmCount);
                    Assert.Equal("old", File.ReadAllText(existing));
                    Assert.Single(shell.Commands.CopyQueue.Entries);

                    // 건너뛴 것은 실패가 아니라 안내창이 없다.
                    Assert.Empty(shell.Dialogs.Messages);
                }
            });
        }

        // ================= 삭제 =================

        [Fact]
        public void DeleteAsksFirstAndDoesNothingWhenDeclined()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string file = shell.Temp.CreateFile("a.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt");
                    shell.Dialogs.ConfirmAnswer = false;

                    shell.Commands.DeleteCommand.Execute(null);

                    Assert.Equal(1, shell.Dialogs.ConfirmCount);
                    Assert.True(File.Exists(file));
                    Assert.False(shell.Commands.IsBusy);
                }
            });
        }

        [Fact]
        public void DeleteWithoutSelectionOnlyTellsTheUser()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    await shell.OpenAsync(shell.Temp.Path);

                    shell.Commands.DeleteCommand.Execute(null);

                    Assert.Equal(0, shell.Dialogs.ConfirmCount);
                    Assert.Single(shell.Dialogs.Messages);
                }
            });
        }

        // ================= 이름 바꾸기 · 새 폴더 · 바로 가기 =================

        [Fact]
        public void RenameRenamesAndSelectsTheNewName()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("a.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt");
                    shell.Dialogs.PromptAnswers.Enqueue("b.txt");

                    shell.Commands.RenameCommand.Execute(null);
                    await shell.WaitForNameAsync("b.txt");

                    Assert.True(File.Exists(shell.Temp.Combine("b.txt")));
                    Assert.False(File.Exists(shell.Temp.Combine("a.txt")));
                    Assert.Equal("b.txt", shell.FileList.SingleSelectedEntry?.Name);
                    Assert.Empty(shell.Dialogs.Messages);
                }
            });
        }

        [Fact]
        public void RenameAsksAgainAfterAnUnusableName()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("a.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt");
                    shell.Dialogs.PromptAnswers.Enqueue("a:b");
                    shell.Dialogs.PromptAnswers.Enqueue("b.txt");

                    shell.Commands.RenameCommand.Execute(null);
                    await shell.WaitForNameAsync("b.txt");

                    Assert.Single(shell.Dialogs.Messages);
                    Assert.Empty(shell.Dialogs.PromptAnswers);
                }
            });
        }

        [Fact]
        public void RenameToAnExistingNameIsRefusedAndCanBeCancelled()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("a.txt");
                    shell.Temp.CreateFile("b.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt");
                    shell.Dialogs.PromptAnswers.Enqueue("b.txt");

                    // 두 번째 물음에는 답이 없다(취소).
                    shell.Commands.RenameCommand.Execute(null);

                    Assert.Contains("이미 있습니다", Assert.Single(shell.Dialogs.Messages));
                    Assert.True(File.Exists(shell.Temp.Combine("a.txt")));
                }
            });
        }

        [Fact]
        public void RenameNeedsExactlyOneItem()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("a.txt");
                    shell.Temp.CreateFile("b.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt", "b.txt");

                    shell.Commands.RenameCommand.Execute(null);

                    Assert.Contains("하나만", Assert.Single(shell.Dialogs.Messages));
                }
            });
        }

        [Fact]
        public void CreateFolderMakesItInTheOpenFolderAndSelectsIt()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Dialogs.PromptAnswers.Enqueue("docs");

                    shell.Commands.CreateFolderCommand.Execute(null);
                    await shell.WaitForNameAsync("docs");

                    Assert.True(Directory.Exists(shell.Temp.Combine("docs")));
                    Assert.Equal("docs", shell.FileList.SingleSelectedEntry?.Name);
                }
            });
        }

        [Fact]
        public void CreateFolderWithoutAnOpenFolderOnlyTellsTheUser()
        {
            UiThread.Run(() =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Commands.CreateFolderCommand.Execute(null);

                    Assert.Single(shell.Dialogs.Messages);
                }

                return Task.CompletedTask;
            });
        }

        [Fact]
        public void CreateShortcutSelectsTheNewShortcut()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string file = shell.Temp.CreateFile("a.txt");
                    string shortcut = shell.Temp.CreateFile("a.txt - 바로 가기.lnk");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt");
                    shell.Shortcuts.Result = shortcut;

                    shell.Commands.CreateShortcutCommand.Execute(null);
                    await UiThread.WaitAsync(() => shell.FileList.SingleSelectedEntry?.FullPath == shortcut, "바로 가기가 선택되기");

                    Assert.Equal(file, Assert.Single(shell.Shortcuts.Targets));
                }
            });
        }

        [Fact]
        public void ShortcutFailureIsReportedInADialog()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("a.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt");
                    shell.Shortcuts.Result = null;
                    shell.Shortcuts.Problem = "바로가기를 만들 권한이 없습니다.";

                    shell.Commands.CreateShortcutCommand.Execute(null);

                    Assert.Equal("바로가기를 만들 권한이 없습니다.", Assert.Single(shell.Dialogs.Messages));
                }
            });
        }

        [Fact]
        public void CreateFolderAsksAgainWhenTheNameIsTaken()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateDirectory("docs");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Dialogs.PromptAnswers.Enqueue("docs");
                    shell.Dialogs.PromptAnswers.Enqueue("docs2");

                    shell.Commands.CreateFolderCommand.Execute(null);
                    await shell.WaitForNameAsync("docs2");

                    Assert.Contains("이미 있습니다", Assert.Single(shell.Dialogs.Messages));
                    Assert.True(Directory.Exists(shell.Temp.Combine("docs2")));
                }
            });
        }

        // ================= 열기 =================

        [Fact]
        public void OpeningAFolderNavigatesIntoIt()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string inner = shell.Temp.CreateDirectory("inner");
                    await shell.OpenAsync(shell.Temp.Path);

                    shell.Commands.OpenEntryCommand.Execute(shell.Entry("inner"));
                    await UiThread.WaitAsync(() => shell.FileList.IsShowingDirectory(inner), "안쪽 폴더가 뜨기");

                    Assert.Equal(inner, shell.Navigation.CurrentDirectory?.FullName);
                    Assert.True(shell.Commands.CanGoBack);
                }
            });
        }

        [Fact]
        public void OpenPermissionBlocksFoldersWithAMessage()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateDirectory("inner");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Settings.OpenPermission = OpenPermission.FilesOnly;

                    shell.Commands.OpenEntryCommand.Execute(shell.Entry("inner"));

                    Assert.Equal(shell.Temp.Path, shell.Navigation.CurrentDirectory?.FullName);
                    Assert.Contains("열기 제한", Assert.Single(shell.Dialogs.Messages));
                }
            });
        }

        [Fact]
        public void OpeningAFolderDeletedOutsideTellsTheUserAndRefreshes()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string inner = shell.Temp.CreateDirectory("inner");
                    await shell.OpenAsync(shell.Temp.Path);
                    FileListEntry entry = shell.Entry("inner");
                    Directory.Delete(inner);

                    shell.Commands.OpenEntryCommand.Execute(entry);
                    await shell.WaitForNoNameAsync("inner");

                    Assert.Contains("찾을 수 없습니다", Assert.Single(shell.Dialogs.Messages));
                    Assert.Equal(shell.Temp.Path, shell.Navigation.CurrentDirectory?.FullName);
                }
            });
        }

        [Fact]
        public void OpenFileLocationOpensTheParentAndSelectsTheItem()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile(@"deep\plan.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.PathBar.SearchKeyword = "plan";
                    shell.PathBar.SearchCommand.Execute(null);
                    await shell.WaitForNameAsync("plan.txt");

                    shell.Commands.OpenFileLocationCommand.Execute(shell.Entry("plan.txt"));
                    await UiThread.WaitAsync(() => shell.FileList.IsShowingDirectory(shell.Temp.Combine("deep")), "파일 위치가 뜨기");
                    await UiThread.WaitAsync(() => shell.FileList.SingleSelectedEntry != null, "항목이 선택되기");

                    Assert.Equal("plan.txt", shell.FileList.SingleSelectedEntry?.Name);
                }
            });
        }

        // ================= 경로 복사 · 미리보기 · 메뉴 잠금 =================

        [Fact]
        public void CopyPathPutsTheOpenFolderOnTheClipboard()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    await shell.OpenAsync(shell.Temp.Path);

                    shell.Commands.CopyPathCommand.Execute(null);

                    Assert.Equal(shell.Temp.Path, shell.Clipboard.Text);
                    Assert.Equal("경로를 복사했습니다", shell.Status.Text);
                }
            });
        }

        [Fact]
        public void CopySelectedPathsJoinsThemWithNewLines()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string a = shell.Temp.CreateFile("a.txt");
                    string b = shell.Temp.CreateFile("b.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt", "b.txt");

                    shell.Commands.CopySelectedPathsCommand.Execute(null);

                    Assert.Equal(a + Environment.NewLine + b, shell.Clipboard.Text);
                }
            });
        }

        [Fact]
        public void BusyClipboardIsReportedInADialog()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Clipboard.Available = false;

                    shell.Commands.CopyPathCommand.Execute(null);

                    Assert.Single(shell.Dialogs.Messages);
                }
            });
        }

        [Fact]
        public void PreviewOfAnUnsupportedFormatShowsANotice()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("a.xyz");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Preview.Supported = false;

                    shell.Commands.Preview(shell.Entry("a.xyz"));

                    Assert.Equal("미리보기를 지원하지 않는 형식입니다", shell.Status.Text);
                }
            });
        }

        [Fact]
        public void ContextMenuLockIsReported()
        {
            UiThread.Run(() =>
            {
                using (TestShell shell = new TestShell())
                {
                    Assert.True(shell.Commands.IsContextMenuAllowed());

                    shell.Settings.ContextMenuLocked = true;

                    Assert.False(shell.Commands.IsContextMenuAllowed());
                    Assert.Single(shell.Dialogs.Messages);
                }

                return Task.CompletedTask;
            });
        }
    }
}
