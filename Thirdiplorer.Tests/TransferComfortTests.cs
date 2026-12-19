using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Common;
using Thirdiplorer.Controls;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.FileSystem;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels;
using Xunit;

namespace Thirdiplorer.Tests
{
    /// <summary>Windows 클립보드와 주고받기 — 탐색기에서 복사한 것을 붙여넣고, 이 앱에서 복사한 것을 탐색기에 붙여넣는다.</summary>
    public class ClipboardTransferTests
    {
        [Fact]
        public void StagingAlsoPutsTheFilesOnTheWindowsClipboard()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string a = shell.Temp.CreateFile("a.txt");
                    string b = shell.Temp.CreateFile("b.txt");
                    await shell.OpenAsync(shell.Temp.Path);

                    shell.Select("a.txt", "b.txt");
                    shell.Commands.StageCopyCommand.Execute(null);

                    Assert.Equal(new[] { a, b }, shell.Clipboard.Files?.Paths);
                    Assert.False(shell.Clipboard.Files?.IsMove);

                    shell.Select("a.txt");
                    shell.Commands.StageMoveCommand.Execute(null);

                    Assert.Equal(new[] { a }, shell.Clipboard.Files?.Paths);
                    Assert.True(shell.Clipboard.Files?.IsMove);
                }
            });
        }

        [Fact]
        public void FilesCopiedInAnotherProgramCanBePasted()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string outside = shell.Temp.CreateFile(@"outside\from-explorer.txt", "hi");
                    string folder = shell.Temp.CreateDirectory(@"outside\album");
                    shell.Temp.CreateFile(@"outside\album\photo.jpg");
                    string target = shell.Temp.CreateDirectory("to");
                    await shell.OpenAsync(target);

                    shell.Clipboard.ForeignFiles = new ClipboardFiles(new[] { outside, folder }, false);
                    shell.Commands.PasteCommand.Execute(null);
                    await shell.WaitIdleAsync();
                    await shell.WaitForNameAsync("from-explorer.txt");

                    Assert.Equal("hi", File.ReadAllText(Path.Combine(target, "from-explorer.txt")));
                    Assert.True(File.Exists(Path.Combine(target, "album", "photo.jpg")));
                    Assert.True(File.Exists(outside));

                    // 무엇을 붙여넣었는지 패널에 보인다.
                    Assert.Equal(new[] { "from-explorer.txt", "album" }, shell.Commands.CopyQueue.Entries.Select(entry => entry.Name));
                    Assert.Equal(FileEntryKind.Directory, shell.Commands.CopyQueue.Entries[1].Kind);
                    Assert.Equal(0, shell.Clipboard.ClearCount);
                }
            });
        }

        [Fact]
        public void FilesCutInAnotherProgramAreMovedAndTheClipboardIsCleared()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string outside = shell.Temp.CreateFile(@"outside\cut.txt");
                    string target = shell.Temp.CreateDirectory("to");
                    await shell.OpenAsync(target);

                    shell.Clipboard.ForeignFiles = new ClipboardFiles(new[] { outside }, true);
                    shell.Commands.PasteCommand.Execute(null);
                    await shell.WaitIdleAsync();
                    await shell.WaitForNameAsync("cut.txt");

                    Assert.False(File.Exists(outside));
                    Assert.Empty(shell.Commands.MoveQueue.Entries);

                    // 옮긴 파일은 원래 자리에 없다. 같은 것을 또 붙여넣으려 하지 않게 클립보드를 비운다.
                    Assert.Equal(1, shell.Clipboard.ClearCount);
                }
            });
        }

        /// <summary>앱에서 담은 뒤로 클립보드가 바뀌지 않았으면 대기 목록이 기준이다 — 패널에서 뺀 줄은 붙여넣지 않는다.</summary>
        [Fact]
        public void RowsRemovedFromTheQueueAreNotPasted()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile(@"from\keep.txt");
                    shell.Temp.CreateFile(@"from\drop.txt");
                    string target = shell.Temp.CreateDirectory("to");

                    await shell.OpenAsync(shell.Temp.Combine("from"));
                    shell.Select("keep.txt", "drop.txt");
                    shell.Commands.StageCopyCommand.Execute(null);

                    TransferEntry removed = shell.Commands.CopyQueue.Entries.Single(entry => entry.Name == "drop.txt");
                    shell.Commands.CopyQueue.RemoveCommand.Execute(new List<TransferEntry> { removed });

                    await shell.OpenAsync(target);
                    shell.Commands.PasteCommand.Execute(null);
                    await shell.WaitIdleAsync();
                    await shell.WaitForNameAsync("keep.txt");

                    Assert.False(File.Exists(Path.Combine(target, "drop.txt")));
                }
            });
        }

        /// <summary>클립보드에 올리지 못했어도(다른 프로그램이 붙들고 있음) 방금 담은 것이 붙는다 — 전에 있던 옛 내용이 아니다.</summary>
        [Fact]
        public void ABusyClipboardNeverMakesAnOldCopyWin()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string old = shell.Temp.CreateFile(@"outside\old.txt");
                    shell.Temp.CreateFile(@"from\fresh.txt");
                    string target = shell.Temp.CreateDirectory("to");

                    shell.Clipboard.ForeignFiles = new ClipboardFiles(new[] { old }, false);
                    shell.Clipboard.Available = false;

                    await shell.OpenAsync(shell.Temp.Combine("from"));
                    shell.Select("fresh.txt");
                    shell.Commands.StageCopyCommand.Execute(null);

                    await shell.OpenAsync(target);
                    shell.Commands.PasteCommand.Execute(null);
                    await shell.WaitIdleAsync();
                    await shell.WaitForNameAsync("fresh.txt");

                    Assert.False(File.Exists(Path.Combine(target, "old.txt")));
                }
            });
        }
    }

    /// <summary>끌어다 놓기 — 실제 전송은 붙여넣기와 같은 길을 지난다.</summary>
    public class DropTransferTests
    {
        [Fact]
        public void DroppedFilesAreCopiedOrMovedIntoTheGivenFolder()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string copied = shell.Temp.CreateFile(@"from\copied.txt");
                    string moved = shell.Temp.CreateFile(@"from\moved.txt");
                    string inner = shell.Temp.CreateDirectory(@"to\inner");
                    await shell.OpenAsync(shell.Temp.Combine("to"));

                    // 폴더 줄 위에 놓은 경우: 지금 폴더가 아니라 그 폴더로 간다.
                    shell.Commands.DropFiles(new[] { copied }, new DirectoryInfo(inner), false);
                    await shell.WaitIdleAsync();

                    shell.Commands.DropFiles(new[] { moved }, new DirectoryInfo(shell.Temp.Combine("to")), true);
                    await shell.WaitIdleAsync();
                    await shell.WaitForNameAsync("moved.txt");

                    Assert.True(File.Exists(Path.Combine(inner, "copied.txt")));
                    Assert.True(File.Exists(copied));
                    Assert.False(File.Exists(moved));

                    // 대기 목록은 건드리지 않는다.
                    Assert.Empty(shell.Commands.CopyQueue.Entries);
                    Assert.Empty(shell.Commands.MoveQueue.Entries);
                    Assert.Empty(shell.Dialogs.Messages);
                }
            });
        }

        [Fact]
        public void DropIsBlockedByTheTransferLock()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string file = shell.Temp.CreateFile(@"from\a.txt");
                    string target = shell.Temp.CreateDirectory("to");
                    await shell.OpenAsync(target);
                    shell.Settings.FileTransferLocked = true;

                    shell.Commands.DropFiles(new[] { file }, new DirectoryInfo(target), false);

                    Assert.Contains("잠겨 있습니다", Assert.Single(shell.Dialogs.Messages));
                    Assert.False(File.Exists(Path.Combine(target, "a.txt")));
                }
            });
        }

        [Theory]
        // 같은 드라이브면 이동이 기본, Ctrl은 복사.
        [InlineData(@"C:\a\x.txt", @"C:\b", false, false, true)]
        [InlineData(@"C:\a\x.txt", @"C:\b", true, false, false)]
        // 다른 드라이브면 복사가 기본, Shift는 이동.
        [InlineData(@"C:\a\x.txt", @"D:\b", false, false, false)]
        [InlineData(@"C:\a\x.txt", @"D:\b", false, true, true)]
        public void DropFollowsTheExplorerRules(string source, string target, bool control, bool shift, bool expectMove)
        {
            bool? move = FileDrop.Decide(new[] { source }, target, control, shift, true, true);

            Assert.Equal(expectMove, move);
        }

        [Fact]
        public void DropIsRefusedWhereItWouldDoNothingOrLoop()
        {
            // 원래 있던 폴더에 놓기.
            Assert.Null(FileDrop.Decide(new[] { @"C:\a\x.txt" }, @"C:\a", false, false, true, true));

            // 폴더를 자기 자신이나 자기 안에 놓기.
            Assert.Null(FileDrop.Decide(new[] { @"C:\a" }, @"C:\a", false, false, true, true));
            Assert.Null(FileDrop.Decide(new[] { @"C:\a" }, @"C:\a\sub", false, false, true, true));

            // 끄는 쪽이 허락하지 않은 것(복사 · 이동 잠금이면 연결만 허락한다).
            Assert.Null(FileDrop.Decide(new[] { @"C:\a\x.txt" }, @"C:\b", false, false, false, false));

            // 이동을 허락하지 않으면 복사로 받는다.
            Assert.Equal(false, FileDrop.Decide(new[] { @"C:\a\x.txt" }, @"C:\b", false, false, true, false));
        }

        [Theory]
        [InlineData(@"C:\a", @"C:\b\c", true)]
        [InlineData(@"C:\a", @"c:\", true)]
        [InlineData(@"C:\a", @"D:\a", false)]
        [InlineData(@"\\server\share\a", @"\\server\share\b", true)]
        [InlineData(@"\\server\one\a", @"\\server\two\a", false)]
        public void SameRootMeansSameDriveOrShare(string a, string b, bool expected)
        {
            Assert.Equal(expected, PathNames.HaveSameRoot(a, b));
        }
    }

    /// <summary>진행률 — 표시줄의 막대와 문구가 작업 전체를 따라간다.</summary>
    public class TransferProgressTests
    {
        /// <summary>보고를 부른 스레드에서 바로 받아 모은다(Progress&lt;T&gt;는 스레드를 옮겨 순서가 흔들린다).</summary>
        private sealed class Collector : IProgress<TransferProgress>
        {
            public List<TransferProgress> Reports { get; } = new List<TransferProgress>();

            public void Report(TransferProgress value)
            {
                lock (Reports)
                {
                    Reports.Add(value);
                }
            }
        }

        [Fact]
        public async Task CopyReportsOverallBytesAcrossFilesAndFolders()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                File.WriteAllBytes(temp.CreateFile(@"from\big.bin"), new byte[300_000]);
                File.WriteAllBytes(temp.CreateFile(@"from\docs\small.bin"), new byte[100_000]);
                string target = temp.CreateDirectory("to");

                List<TransferEntry> entries = new List<TransferEntry>
                {
                    TransferEntry.FromPath(temp.Combine("from", "big.bin")),
                    TransferEntry.FromPath(temp.Combine("from", "docs"))
                };

                Collector progress = new Collector();

                TransferResult result = await new FileOperationService().CopyAsync(entries, target, (name, left) => true, progress);

                Assert.Empty(result.Remaining);
                Assert.All(progress.Reports, report => Assert.Equal(400_000, report.OverallBytesTotal));

                // 끝으로 갈수록 늘고, 마지막에는 전부다.
                long[] overall = progress.Reports.Select(report => report.OverallBytesCompleted).ToArray();
                Assert.Equal(overall.OrderBy(value => value), overall);
                Assert.Equal(400_000, overall.Last());
                Assert.Equal(1.0, progress.Reports.Last().Fraction);
            }
        }

        /// <summary>같은 드라이브 안의 이동은 이름만 바꾸므로 크기를 재지 않는다. 진행률은 끝난 항목 수로 센다.</summary>
        [Fact]
        public async Task SameDriveMoveCountsItemsInsteadOfBytes()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                temp.CreateFile(@"from\a.txt");
                temp.CreateFile(@"from\b.txt");
                string target = temp.CreateDirectory("to");

                List<TransferEntry> entries = new List<TransferEntry>
                {
                    TransferEntry.FromPath(temp.Combine("from", "a.txt")),
                    TransferEntry.FromPath(temp.Combine("from", "b.txt"))
                };

                Collector progress = new Collector();

                await new FileOperationService().MoveAsync(entries, target, (name, left) => true, progress);

                Assert.All(progress.Reports, report => Assert.Equal(0, report.OverallBytesTotal));
                Assert.Contains(progress.Reports, report => report.Completed == 1 && report.Fraction == 0.5);
            }
        }

        [Fact]
        public async Task CancellingWhileMeasuringMovesNothing()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                temp.CreateFile(@"from\docs\a.txt");
                string target = temp.CreateDirectory("to");
                List<TransferEntry> entries = new List<TransferEntry> { TransferEntry.FromPath(temp.Combine("from", "docs")) };

                using (CancellationTokenSource cts = new CancellationTokenSource())
                {
                    cts.Cancel();

                    TransferResult result = await new FileOperationService().CopyAsync(entries, target, (name, left) => true, null, cts.Token);

                    Assert.Equal(entries, result.Remaining);
                    Assert.Empty(result.Failures);
                }

                Assert.Empty(Directory.GetFileSystemEntries(target));
            }
        }

        [Fact]
        public void ProgressLineShowsTheOverallPercentWhenItIsKnown()
        {
            TransferProgress known = new TransferProgress
            {
                Completed = 2,
                Total = 10,
                CurrentName = "photo.jpg",
                BytesCompleted = 90,
                BytesTotal = 100,
                OverallBytesCompleted = 250,
                OverallBytesTotal = 1000
            };

            TransferProgress unknown = new TransferProgress { Completed = 2, Total = 10, CurrentName = "photo.jpg", BytesCompleted = 90, BytesTotal = 100 };

            Assert.Equal("복사 중 3/10  photo.jpg  25%", EntryDisplay.Progress("복사", known));
            Assert.Equal("복사 중 3/10  photo.jpg  90%", EntryDisplay.Progress("복사", unknown));
            Assert.Equal(0.2, unknown.Fraction);
        }

        [Fact]
        public void StatusShowsTheBarOnlyWhenTheAmountIsKnown()
        {
            StatusViewModel status = new StatusViewModel();
            status.SetIdleText("3 Items");

            status.ShowProgress("휴지통으로 보내는 중  a.txt");
            Assert.False(status.HasProgressBar);

            status.ShowProgress("복사 중 1/2  a.txt  40%", 0.4);
            Assert.True(status.HasProgressBar);
            Assert.Equal(0.4, status.ProgressFraction);

            status.ShowProgress("복사 중 2/2  b.txt", 1.7);
            Assert.Equal(1.0, status.ProgressFraction);

            status.ClearProgress();
            Assert.False(status.HasProgressBar);
            Assert.Equal("3 Items", status.Text);
        }

        [Fact]
        public async Task DriveRootsAreRefusedInsteadOfBeingMergedIntoTheTarget()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string root = Path.GetPathRoot(temp.Path)!;
                List<TransferEntry> entries = new List<TransferEntry> { TransferEntry.FromPath(root) };

                TransferResult result = await new FileOperationService().CopyAsync(entries, temp.Path, (name, left) => true, null);

                Assert.Single(result.Remaining);
                Assert.Contains("드라이브 전체는 옮길 수 없습니다", Assert.Single(result.Failures));
            }
        }
    }

    /// <summary>영구 삭제(Shift+Delete).</summary>
    public class PermanentDeleteTests
    {
        [Fact]
        public void PermanentDeleteAsksWithNoAsTheDefaultAndRemovesTheFile()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string file = shell.Temp.CreateFile("a.txt");
                    string folder = shell.Temp.CreateDirectory("docs");
                    shell.Temp.CreateFile(@"docs\inner.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt", "docs");

                    shell.Commands.DeletePermanentlyCommand.Execute(null);
                    await shell.WaitIdleAsync();
                    await shell.WaitForNoNameAsync("a.txt");

                    Assert.Contains("되돌릴 수 없습니다", Assert.Single(shell.Dialogs.IrreversibleQuestions));
                    Assert.False(File.Exists(file));
                    Assert.False(Directory.Exists(folder));
                    Assert.Equal("삭제했습니다", shell.Status.Text);
                    Assert.Empty(shell.Dialogs.Messages);
                    Assert.False(shell.Commands.CanCancel);
                }
            });
        }

        [Fact]
        public void DecliningKeepsEverything()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string file = shell.Temp.CreateFile("a.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt");
                    shell.Dialogs.ConfirmAnswer = false;

                    shell.Commands.DeletePermanentlyCommand.Execute(null);

                    Assert.True(File.Exists(file));
                    Assert.False(shell.Commands.IsBusy);
                }
            });
        }

        /// <summary>휴지통으로 보내기는 평범한 확인창을 쓴다(되돌릴 수 있다).</summary>
        [Fact]
        public void RecycleUsesTheOrdinaryConfirmation()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("a.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt");
                    shell.Dialogs.ConfirmAnswer = false;

                    shell.Commands.DeleteCommand.Execute(null);

                    Assert.Equal(1, shell.Dialogs.ConfirmCount);
                    Assert.Empty(shell.Dialogs.IrreversibleQuestions);
                }
            });
        }

        [Fact]
        public async Task ReadOnlyFilesAreDeletedToo()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string locked = temp.CreateFile(@"docs\sub\readonly.txt");
                File.SetAttributes(locked, FileAttributes.ReadOnly);
                string folder = temp.Combine("docs");

                DeleteResult result = await new FileOperationService().DeleteAsync(new FileSystemInfo[] { new DirectoryInfo(folder) });

                Assert.True(result.AnyDeleted);
                Assert.Empty(result.Failures);
                Assert.False(Directory.Exists(folder));
            }
        }

        /// <summary>폴더 안의 정션은 정션만 지운다. 정션이 가리키던 곳의 파일은 남아야 한다.</summary>
        [Fact]
        public async Task JunctionsAreRemovedWithoutTouchingWhatTheyPointTo()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                temp.CreateFile(@"docs\a.txt");
                string kept = temp.CreateFile(@"elsewhere\keep.txt");
                string link = temp.Combine("docs", "link");

                if (!Junction.TryCreate(link, temp.Combine("elsewhere")))
                    return;

                try
                {
                    DeleteResult result = await new FileOperationService().DeleteAsync(new FileSystemInfo[] { new DirectoryInfo(temp.Combine("docs")) });

                    Assert.Empty(result.Failures);
                    Assert.False(Directory.Exists(temp.Combine("docs")));
                    Assert.True(File.Exists(kept));
                }
                finally
                {
                    if (Directory.Exists(link))
                        Directory.Delete(link);
                }
            }
        }

        [Fact]
        public async Task AFileInUseIsReportedAndTheRestIsStillDeleted()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string free = temp.CreateFile(@"docs\free.txt");
                string busy = temp.CreateFile(@"docs\busy.txt");
                DeleteResult result;

                using (new FileStream(busy, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    result = await new FileOperationService().DeleteAsync(new FileSystemInfo[] { new DirectoryInfo(temp.Combine("docs")) });
                }

                Assert.False(File.Exists(free));
                Assert.True(File.Exists(busy));
                Assert.Contains(@"docs\busy.txt", Assert.Single(result.Failures));
                Assert.True(result.AnyDeleted);
            }
        }
    }

    /// <summary>속성 창을 띄울 대상을 고르는 규칙(창 자체는 Windows가 띄우므로 여기서는 열지 않는다).</summary>
    public class PropertiesCommandTests
    {
        [Fact]
        public void PropertiesNeedsOneItemOrAnOpenFolder()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    // 연 폴더도 고른 항목도 없다.
                    shell.Commands.ShowPropertiesCommand.Execute(null);
                    Assert.Single(shell.Dialogs.Messages);

                    shell.Temp.CreateFile("a.txt");
                    shell.Temp.CreateFile("b.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt", "b.txt");

                    // 여러 개를 골랐다.
                    shell.Commands.ShowPropertiesCommand.Execute(null);
                    Assert.Equal(2, shell.Dialogs.Messages.Count);
                }
            });
        }
    }
}
