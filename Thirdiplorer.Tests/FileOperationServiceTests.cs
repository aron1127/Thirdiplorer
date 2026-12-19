using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.FileSystem;
using Thirdiplorer.Tests.Support;
using Xunit;

namespace Thirdiplorer.Tests
{
    /// <summary>
    /// 파일 조작 서비스. 안내창을 띄우지 않으므로 결과(남은 항목 · 실패 줄 · 사유)와 임시 폴더의 실제 상태를 본다.
    /// 덮어쓰기 확인은 <see cref="Confirm"/>이 답하고 몇 번 물었는지 센다.
    /// </summary>
    public class FileOperationServiceTests
    {
        /// <summary>덮어쓰기 확인에 돌려줄 답.</summary>
        private bool _overwriteAnswer = true;

        /// <summary>덮어쓰기를 물은 횟수.</summary>
        private int _overwriteQuestions;

        private static FileOperationService CreateService()
        {
            return new FileOperationService();
        }

        private bool Confirm(string name, int itemsLeft)
        {
            _overwriteQuestions++;

            return _overwriteAnswer;
        }

        // ================= 복사 · 이동 =================

        [Fact]
        public async Task CopyPutsFileInTargetAndKeepsSource()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string source = temp.CreateFile(@"from\a.txt", "hello");
                string target = temp.CreateDirectory("to");

                TransferResult result = await CreateService().CopyAsync(Stage(source), target, Confirm, null);

                Assert.Empty(result.Remaining);
                Assert.Empty(result.Failures);
                Assert.True(File.Exists(source));
                Assert.Equal("hello", File.ReadAllText(Path.Combine(target, "a.txt")));
            }
        }

        [Fact]
        public async Task MoveRemovesSource()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string source = temp.CreateFile(@"from\a.txt");
                string target = temp.CreateDirectory("to");

                TransferResult result = await CreateService().MoveAsync(Stage(source), target, Confirm, null);

                Assert.Empty(result.Remaining);
                Assert.False(File.Exists(source));
                Assert.True(File.Exists(Path.Combine(target, "a.txt")));
            }
        }

        [Fact]
        public async Task CopyKeepsExistingFileWhenOverwriteIsDeclined()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string source = temp.CreateFile(@"from\a.txt", "new");
                string existing = temp.CreateFile(@"to\a.txt", "old");
                _overwriteAnswer = false;

                TransferResult result = await CreateService().CopyAsync(Stage(source), Path.GetDirectoryName(existing)!, Confirm, null);

                Assert.Single(result.Remaining);
                Assert.Equal("old", File.ReadAllText(existing));
                Assert.Equal(1, _overwriteQuestions);

                // 사용자가 건너뛴 것은 실패가 아니다.
                Assert.Empty(result.Failures);
            }
        }

        [Fact]
        public async Task CopyIntoSameFolderCreatesNumberedCopies()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string source = temp.CreateFile("photo.jpg");
                FileOperationService service = CreateService();

                TransferResult first = await service.CopyAsync(Stage(source), temp.Path, Confirm, null);
                TransferResult second = await service.CopyAsync(Stage(source), temp.Path, Confirm, null);

                Assert.True(File.Exists(temp.Combine("photo - 복사본.jpg")));
                Assert.True(File.Exists(temp.Combine("photo - 복사본 (2).jpg")));
                Assert.Empty(first.Failures);
                Assert.Empty(second.Failures);
                Assert.Equal(0, _overwriteQuestions);
            }
        }

        [Fact]
        public async Task CopyFolderCopiesSubfolders()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                temp.CreateFile(@"from\docs\sub\deep.txt");
                string target = temp.CreateDirectory("to");

                await CreateService().CopyAsync(Stage(temp.Combine("from", "docs")), target, Confirm, null);

                Assert.True(File.Exists(Path.Combine(target, "docs", "sub", "deep.txt")));
            }
        }

        [Fact]
        public async Task CopyFolderIntoItsOwnSubfolderIsRefused()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string folder = temp.CreateDirectory("docs");
                string inside = temp.CreateDirectory(@"docs\inner");

                TransferResult result = await CreateService().CopyAsync(Stage(folder), inside, Confirm, null);

                Assert.Single(result.Remaining);
                Assert.False(Directory.Exists(Path.Combine(inside, "docs")));
                Assert.Contains("하위 폴더로 옮길 수 없습니다", Assert.Single(result.Failures));
            }
        }

        [Fact]
        public async Task MissingTargetFolderFailsEveryItem()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string source = temp.CreateFile(@"from\a.txt");

                TransferResult result = await CreateService().CopyAsync(Stage(source), temp.Combine("nowhere"), Confirm, null);

                Assert.Single(result.Remaining);
                Assert.Contains("대상 폴더가 없습니다", Assert.Single(result.Failures));
                Assert.False(Directory.Exists(temp.Combine("nowhere")));
            }
        }

        [Fact]
        public void MakeCopyNameKeepsExtensionForFilesOnly()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                Assert.Equal("a - 복사본.txt", FileOperationService.MakeCopyName(temp.Path, "a.txt", false));
                Assert.Equal("v1.2 - 복사본", FileOperationService.MakeCopyName(temp.Path, "v1.2", true));
            }
        }

        // ================= 폴더 합치기 · 부분 실패 · 연결 =================

        /// <summary>드라이브 간 이동(복사한 뒤 원본 지우기)을 취소하면 대상에 반쪽 폴더가 남는다. 다시 실행하면 이어서 합쳐야 한다.</summary>
        [Fact]
        public async Task MoveAcrossVolumesContinuesIntoAHalfMovedFolder()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                temp.CreateFile(@"from\docs\a.txt", "a");
                temp.CreateFile(@"from\docs\sub\b.txt", "b");
                temp.CreateFile(@"to\docs\a.txt", "half");
                string source = temp.Combine("from", "docs");
                string target = temp.Combine("to");

                FileOperationService service = CreateService();
                service.IsSameVolume = (a, b) => false;

                TransferResult result = await service.MoveAsync(Stage(source), target, Confirm, null);

                Assert.Empty(result.Remaining);
                Assert.Empty(result.Failures);
                Assert.Equal(1, _overwriteQuestions);
                Assert.Equal("a", File.ReadAllText(Path.Combine(target, "docs", "a.txt")));
                Assert.Equal("b", File.ReadAllText(Path.Combine(target, "docs", "sub", "b.txt")));
                Assert.False(Directory.Exists(source));
            }
        }

        [Fact]
        public async Task MoveIntoAnExistingFolderMergesOnlyWhenConfirmed()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                temp.CreateFile(@"from\docs\new.txt");
                temp.CreateFile(@"to\docs\old.txt");
                string source = temp.Combine("from", "docs");
                string target = temp.Combine("to");
                FileOperationService service = CreateService();

                _overwriteAnswer = false;
                Assert.Single((await service.MoveAsync(Stage(source), target, Confirm, null)).Remaining);
                Assert.True(File.Exists(Path.Combine(source, "new.txt")));
                Assert.False(File.Exists(Path.Combine(target, "docs", "new.txt")));

                _overwriteAnswer = true;
                TransferResult merged = await service.MoveAsync(Stage(source), target, Confirm, null);

                Assert.Empty(merged.Remaining);
                Assert.Empty(merged.Failures);
                Assert.True(File.Exists(Path.Combine(target, "docs", "new.txt")));
                Assert.True(File.Exists(Path.Combine(target, "docs", "old.txt")));
                Assert.False(Directory.Exists(source));
            }
        }

        /// <summary>폴더 안의 파일 하나가 잠겨 있어도 나머지는 복사하고, 못 한 파일만 알린다.</summary>
        [Fact]
        public async Task CopyFolderSkipsOnlyTheFileThatFails()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                temp.CreateFile(@"from\docs\a.txt");
                string locked = temp.CreateFile(@"from\docs\locked.txt");
                temp.CreateFile(@"from\docs\sub\z.txt");
                string target = temp.CreateDirectory("to");
                TransferResult result;

                using (new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    result = await CreateService().CopyAsync(Stage(temp.Combine("from", "docs")), target, Confirm, null);
                }

                Assert.True(File.Exists(Path.Combine(target, "docs", "a.txt")));
                Assert.True(File.Exists(Path.Combine(target, "docs", "sub", "z.txt")));
                Assert.False(File.Exists(Path.Combine(target, "docs", "locked.txt")));

                // 다 옮기지 못한 폴더는 대기 목록에 남아 다시 시도할 수 있다.
                Assert.Single(result.Remaining);

                string failure = Assert.Single(result.Failures);
                Assert.Contains(@"docs\locked.txt", failure);
                Assert.Contains("다른 프로그램이 사용 중입니다", failure);
            }
        }

        /// <summary>파일 하나라도 못 옮겼으면 원본 폴더를 지우지 않는다.</summary>
        [Fact]
        public async Task MoveAcrossVolumesKeepsTheSourceWhenAFileFails()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                temp.CreateFile(@"from\docs\a.txt");
                string locked = temp.CreateFile(@"from\docs\locked.txt");
                string target = temp.CreateDirectory("to");
                FileOperationService service = CreateService();
                service.IsSameVolume = (a, b) => false;
                TransferResult result;

                using (new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    result = await service.MoveAsync(Stage(temp.Combine("from", "docs")), target, Confirm, null);
                }

                Assert.Single(result.Remaining);
                Assert.True(File.Exists(temp.Combine("from", "docs", "a.txt")));
                Assert.True(File.Exists(locked));
            }
        }

        /// <summary>정션은 따라가지 않는다. 그 사실을 알리고, 이동이면 연결이 사라지지 않게 원본을 남긴다.</summary>
        [Fact]
        public async Task LinksInsideAFolderAreReportedAndNeverLost()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                temp.CreateFile(@"from\docs\a.txt");
                temp.CreateFile(@"elsewhere\keep.txt");
                string link = temp.Combine("from", "docs", "link");

                if (!Junction.TryCreate(link, temp.Combine("elsewhere")))
                    return;

                try
                {
                    string source = temp.Combine("from", "docs");
                    string copyTarget = temp.CreateDirectory("copied");
                    string moveTarget = temp.CreateDirectory("moved");
                    FileOperationService service = CreateService();
                    service.IsSameVolume = (a, b) => false;

                    TransferResult copied = await service.CopyAsync(Stage(source), copyTarget, Confirm, null);

                    Assert.Empty(copied.Remaining);
                    Assert.True(File.Exists(Path.Combine(copyTarget, "docs", "a.txt")));
                    Assert.False(Directory.Exists(Path.Combine(copyTarget, "docs", "link")));
                    Assert.Contains("연결", Assert.Single(copied.Failures));

                    TransferResult moved = await service.MoveAsync(Stage(source), moveTarget, Confirm, null);

                    Assert.Empty(moved.Remaining);
                    Assert.True(File.Exists(Path.Combine(moveTarget, "docs", "a.txt")));
                    Assert.True(Directory.Exists(link));
                    Assert.True(File.Exists(temp.Combine("elsewhere", "keep.txt")));
                    Assert.Contains("원본을 지우지 않았습니다", Assert.Single(moved.Failures));
                }
                finally
                {
                    // 정션이 남아 있으면 임시 폴더를 통째로 지울 때 .NET이 (지우고 나서도) 권한 예외를 던진다.
                    // 정션 자신만 지운다 — 가리키는 폴더의 내용은 건드리지 않는다.
                    if (Directory.Exists(link))
                        Directory.Delete(link);
                }
            }
        }

        [Fact]
        public async Task FileAndFolderOfTheSameNameAreNotMixedUp()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string file = temp.CreateFile(@"from\thing");
                string folder = temp.CreateDirectory(@"from2\thing");
                string hasFolder = temp.CreateDirectory("hasFolder");
                string hasFile = temp.CreateDirectory("hasFile");
                temp.CreateDirectory(@"hasFolder\thing");
                temp.CreateFile(@"hasFile\thing");
                FileOperationService service = CreateService();

                TransferResult onFolder = await service.CopyAsync(Stage(file), hasFolder, Confirm, null);

                Assert.Single(onFolder.Remaining);
                Assert.Contains("같은 이름의 폴더가 있습니다", Assert.Single(onFolder.Failures));

                TransferResult onFile = await service.CopyAsync(Stage(folder), hasFile, Confirm, null);

                Assert.Single(onFile.Remaining);
                Assert.Contains("같은 이름의 파일이 있습니다", Assert.Single(onFile.Failures));

                // 묻지 않고 거른다 — 덮어쓸 수 없는 것을 물어 봐야 소용이 없다.
                Assert.Equal(0, _overwriteQuestions);
            }
        }

        // ================= 이름 변경 · 새 폴더 =================

        [Fact]
        public void RenameRefusesExistingName()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string a = temp.CreateFile("a.txt");
                temp.CreateFile("b.txt");

                Assert.Contains("이미 있습니다", CreateService().Rename(new FileInfo(a), "b.txt"));
                Assert.True(File.Exists(a));
            }
        }

        [Fact]
        public void RenameCanChangeOnlyTheCaseOfAFolder()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string folder = temp.CreateDirectory("photos");

                Assert.Null(CreateService().Rename(new DirectoryInfo(folder), "Photos"));
                Assert.Equal(new[] { "Photos" }, GetNames(temp.Path));
            }
        }

        [Fact]
        public void RenameToTheSameNameSucceedsWithoutTouchingAnything()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string a = temp.CreateFile("a.txt");

                Assert.Null(CreateService().Rename(new FileInfo(a), "a.txt"));
                Assert.True(File.Exists(a));
            }
        }

        [Fact]
        public void CreateDirectoryRefusesDuplicates()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                FileOperationService service = CreateService();

                Assert.Null(service.CreateDirectory(temp.Path, "new"));
                Assert.Contains("이미 있습니다", service.CreateDirectory(temp.Path, "new"));
                Assert.True(Directory.Exists(temp.Combine("new")));
            }
        }

        // ================= 휴지통 =================

        /// <remarks>
        /// 실제로 사용자의 휴지통에 들어가므로 작은 파일 몇 개로만 확인한다. 실패하는 경우(사용 중인 파일)는 셸이 오류 창을 띄워
        /// 테스트가 멈추므로 시험하지 않는다. 휴지통이 없는 곳에서 영구 삭제를 묻는 창도 손으로 확인한다.
        /// Windows의 "삭제 확인 대화 상자 표시"를 켜 둔 PC에서는 셸이 확인창을 띄워 이 테스트가 멈춘다(탐색기와 같은 동작이다).
        /// </remarks>
        [Fact]
        public async Task RecycleSendsFilesAndFoldersAwayAndSkipsMissingOnes()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string file = temp.CreateFile("휴지통 시험 a.txt");
                string folder = temp.CreateDirectory("휴지통 시험 폴더");
                temp.CreateFile(@"휴지통 시험 폴더\안.txt");
                string missing = temp.Combine("없는 파일.txt");

                DeleteResult result = await CreateService().RecycleAsync(new FileSystemInfo[]
                {
                    new FileInfo(missing),
                    new FileInfo(file),
                    new DirectoryInfo(folder)
                });

                Assert.True(result.AnyDeleted);
                Assert.Empty(result.Failures);
                Assert.False(File.Exists(file));
                Assert.False(Directory.Exists(folder));
            }
        }

        [Fact]
        public void RecycleRefusesRelativePaths()
        {
            // 셸은 상대 경로를 받으면 휴지통을 거치지 않고 지운다. 그런 호출은 아예 막는다.
            Assert.Throws<ArgumentException>(() => ShellRecycleBin.Send("a.txt"));
        }

        // ================= 실패 사유 =================

        [Fact]
        public void FailureReasonsSayWhatTheUserCanDo()
        {
            Assert.Equal("접근 권한이 없습니다", FileOperationService.DescribeFailure(new System.UnauthorizedAccessException()));
            Assert.Equal("경로가 너무 깁니다", FileOperationService.DescribeFailure(new PathTooLongException()));

            // .NET의 HRESULT 꼴(0x8007xxxx)과 FileTransfer가 넣는 Win32 번호 꼴을 모두 알아본다.
            Assert.Equal("다른 프로그램이 사용 중입니다", FileOperationService.DescribeFailure(new IOException("sharing", unchecked((int)0x80070020))));
            Assert.Equal("다른 프로그램이 사용 중입니다", FileOperationService.DescribeFailure(new IOException("sharing", 32)));
            Assert.Equal("디스크 공간이 부족합니다", FileOperationService.DescribeFailure(new IOException("full", 112)));
            Assert.Equal("사용 중이거나 읽고 쓸 수 없습니다", FileOperationService.DescribeFailure(new IOException("other")));
        }

        private static IReadOnlyList<TransferEntry> Stage(string path)
        {
            bool isDirectory = Directory.Exists(path);

            return new[]
            {
                new TransferEntry
                {
                    Name = Path.GetFileName(path),
                    Kind = isDirectory ? FileEntryKind.Directory : FileEntryKind.File,
                    FullPath = path
                }
            };
        }

        private static string[] GetNames(string directory)
        {
            List<string> names = new List<string>();

            foreach (string entry in Directory.GetFileSystemEntries(directory))
            {
                names.Add(Path.GetFileName(entry));
            }

            return names.ToArray();
        }
    }

    public sealed class TransferFailureAndCancelTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose()
        {
            _temp.Dispose();
        }

        /// <summary>덮어쓸 것이 없는 테스트에 넘기는 확인. 불리면 테스트가 틀린 것이다.</summary>
        private static bool NeverAsked(string name, int itemsLeft)
        {
            throw new InvalidOperationException("덮어쓰기를 물을 일이 없어야 합니다: " + name);
        }

        private static TransferEntry Stage(string path)
        {
            return new TransferEntry { Name = Path.GetFileName(path), Kind = FileEntryKind.File, FullPath = path };
        }

        [Fact]
        public async Task ManyFailuresAreReportedInOneMessage()
        {
            // 이동할 원본이 모두 사라졌다.
            List<TransferEntry> entries = Enumerable.Range(1, 15).Select(i => Stage(_temp.Combine("missing" + i + ".txt"))).ToList();
            string target = _temp.CreateDirectory("to");

            TransferResult result = await new FileOperationService().MoveAsync(entries, target, NeverAsked, null);

            Assert.Equal(15, result.Remaining.Count);
            Assert.Equal(15, result.Failures.Count);

            // 안내창에는 앞의 열 줄만 적고 나머지는 수로 줄인다.
            string? message = FailureSummary.Compose("이동하지 못한 항목이 있습니다.", result.Failures);

            Assert.NotNull(message);
            Assert.StartsWith("이동하지 못한 항목이 있습니다.\n\nmissing1.txt — ", message);
            Assert.EndsWith("외 5개", message);
            Assert.Null(FailureSummary.Compose("이동하지 못한 항목이 있습니다.", new List<string>()));
        }

        [Fact]
        public async Task CancelledTransferCopiesNothingAndKeepsEverything()
        {
            List<TransferEntry> entries = new List<TransferEntry>
            {
                Stage(_temp.CreateFile(@"from\a.txt")),
                Stage(_temp.CreateFile(@"from\b.txt"))
            };
            string target = _temp.CreateDirectory("to");

            using (CancellationTokenSource cts = new CancellationTokenSource())
            {
                cts.Cancel();

                TransferResult result = await new FileOperationService().CopyAsync(entries, target, NeverAsked, null, cts.Token);

                Assert.Equal(entries, result.Remaining);

                // 취소는 실패가 아니다.
                Assert.Empty(result.Failures);
            }

            Assert.Empty(Directory.GetFiles(target));
        }

        /// <remarks>
        /// 같은 드라이브 안의 이동은 이름만 바꾸는 원자적 작업이라 진행 콜백이 오지 않고 중간 상태도 없다.
        /// 취소가 의미 있는 것은 복사(드라이브 간 이동 포함)뿐이라 복사로 확인한다.
        /// </remarks>
        [Fact]
        public void CancellingInTheMiddleOfAFileLeavesNoPartialCopy()
        {
            string source = _temp.CreateFile(@"from\big.bin");
            File.WriteAllBytes(source, new byte[8 * 1024 * 1024]);
            string destination = _temp.Combine("big-copy.bin");

            using (CancellationTokenSource cts = new CancellationTokenSource())
            {
                // 첫 진행 콜백(쓰기 전 파일 크기를 알릴 때) 안에서 취소한다. 다음 콜백이 멈춤을 돌려준다.
                // 서비스 층의 진행 보고는 100ms로 솎이므로, 여기서는 매 콜백을 받는 FileTransfer를 직접 부른다.
                Assert.Throws<OperationCanceledException>(() =>
                    FileTransfer.Copy(source, destination, (completed, total) => cts.Cancel(), cts.Token));
            }

            // 쓰던 대상은 지워지고 원본은 그대로다.
            Assert.False(File.Exists(destination));
            Assert.True(File.Exists(source));
        }
    }
}
