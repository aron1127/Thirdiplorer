using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.FileSystem;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels;
using Thirdiplorer.ViewModels.Explorer;
using Thirdiplorer.ViewModels.Sharing;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class FtpTransferPlanTests
    {
        [Fact]
        public void UploadPlanWalksFoldersIncludingHiddenFiles()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string single = temp.CreateFile("a.txt", "12345");
                temp.CreateFile(@"photos\b.jpg");
                string hidden = temp.CreateFile(@"photos\c.txt");
                File.SetAttributes(hidden, FileAttributes.Hidden);
                temp.CreateFile(@"photos\sub\d.txt");

                List<string> failures = new List<string>();
                List<FtpTransferItem> plan = FtpTransferPlan.ForUpload(new[] { single, temp.Combine("photos"), temp.Combine("gone.txt") }, "/up", failures);

                Assert.Equal(2, plan.Count);
                Assert.Equal("/up/a.txt", Assert.Single(plan[0].Files).TargetPath);
                Assert.Equal(5, plan[0].Files[0].Size);

                FtpTransferItem folder = plan[1];
                Assert.True(folder.IsDirectory);
                Assert.Equal(new[] { "/up/photos", "/up/photos/sub" }, folder.Directories);
                Assert.Equal(
                    new[] { "photos/b.jpg", "photos/c.txt", "photos/sub/d.txt" },
                    folder.Files.Select(file => file.DisplayName).OrderBy(name => name, StringComparer.Ordinal));
                Assert.Contains(folder.Files, file => file.TargetPath == "/up/photos/sub/d.txt");

                Assert.Contains("gone.txt", Assert.Single(failures));
            }
        }

        [Fact]
        public async Task DownloadPlanSkipsNamesWindowsCannotUse()
        {
            FakeFtpService ftp = new FakeFtpService();
            ftp.Directories.Add("/docs");
            ftp.Directories.Add("/docs/sub");
            ftp.Files["/docs/ok.txt"] = 3;
            ftp.Files["/docs/bad:name.txt"] = 3;
            ftp.Files["/docs/sub/x.txt"] = 3;

            FtpEntry[] entries =
            {
                new FtpEntry { Name = "docs", Kind = FileEntryKind.Directory, FullPath = "/docs" },
                new FtpEntry { Name = "CON", Kind = FileEntryKind.File, FullPath = "/CON" }
            };

            List<string> failures = new List<string>();
            List<FtpTransferItem> plan = await FtpTransferPlan.ForDownloadAsync(ftp, entries, @"C:\target", failures, CancellationToken.None);

            FtpTransferItem docs = Assert.Single(plan);
            Assert.Equal(new[] { @"C:\target\docs", @"C:\target\docs\sub" }, docs.Directories);
            Assert.Equal(
                new[] { @"C:\target\docs\ok.txt", @"C:\target\docs\sub\x.txt" },
                docs.Files.Select(file => file.TargetPath).OrderBy(path => path, StringComparer.Ordinal));

            Assert.Equal(2, failures.Count);
            Assert.Contains(failures, failure => failure.StartsWith("docs/bad:name.txt", StringComparison.Ordinal));
            Assert.Contains(failures, failure => failure.StartsWith("CON", StringComparison.Ordinal));
        }
    }

    public class FtpErrorTextTests
    {
        [Fact]
        public void ServerReplyIsShortened()
        {
            Assert.Equal("No such file. (550)", SharingViewModel.DescribeError(new FtpReplyException("550", "No such file.")));
        }

        [Fact]
        public void LoginFailureSaysWhatToFix()
        {
            Assert.StartsWith("아이디 또는 비밀번호", SharingViewModel.DescribeError(new FtpReplyException("530", "Authentication failed.")));
        }

        /// <summary>라이브러리는 실패를 "안쪽 예외를 보라"는 예외로 감싸 올리곤 한다. 안내에는 안쪽의 진짜 이유가 나와야 한다.</summary>
        [Fact]
        public void WrappedFailuresShowTheInnerReason()
        {
            Exception network = new InvalidOperationException("See InnerException.", new System.Net.Sockets.SocketException(10061));
            Exception local = new InvalidOperationException("See InnerException.", new IOException("disk is full"));

            Assert.StartsWith("서버에 연결할 수 없습니다", SharingViewModel.DescribeError(network));
            Assert.Equal("disk is full", SharingViewModel.DescribeError(local));
        }

        /// <summary>
        /// FluentFTP의 예외를 서버 응답으로 바꾼다. 코드는 <c>CompletionCode</c>에서, 문구는 "Code: … Message: …" 머리를 떼어 얻고,
        /// 올리기 · 내려받기처럼 한 번 감싸인 것도 안쪽에서 찾아낸다.
        /// </summary>
        [Fact]
        public void LibraryExceptionsBecomeServerReplies()
        {
            FluentFTP.Exceptions.FtpCommandException command = new FluentFTP.Exceptions.FtpCommandException("550", "No such file.");
            Exception wrapped = new FluentFTP.Exceptions.FtpException("Error while uploading the file to the server. See InnerException for more info.", command);

            FtpReplyException? direct = Services.Ftp.FtpService.FindReply(command);
            FtpReplyException? inner = Services.Ftp.FtpService.FindReply(wrapped);

            Assert.Equal("550", direct?.Code);
            Assert.Equal("No such file.", direct?.Text);
            Assert.Equal("550", inner?.Code);
            Assert.Same(wrapped, inner?.InnerException);
            Assert.Equal("No such file. (550)", SharingViewModel.DescribeError(inner!));
            Assert.Null(Services.Ftp.FtpService.FindReply(new IOException("not a reply")));
        }

        [Theory]
        [InlineData("host", 21, "", "host")]
        [InlineData("host", 2121, "user", "user@host:2121")]
        public void ConnectionLabelHidesDefaultPort(string host, int port, string user, string expected)
        {
            Assert.Equal(expected, SharingViewModel.DescribeConnection(host, port, user));
        }
    }

    public sealed class SharingViewModelTests : IDisposable
    {
        private readonly AppSettings _settings = new AppSettings();
        private readonly FakeFtpService _ftp = new FakeFtpService();
        private readonly FakeDialogService _dialogs = new FakeDialogService();
        private readonly FakeNavigationService _navigation = new FakeNavigationService();
        private readonly StatusViewModel _status = new StatusViewModel();
        private readonly FileListViewModel _fileList;
        private readonly SharingViewModel _sharing;
        private readonly TempDirectory _temp = new TempDirectory();

        public SharingViewModelTests()
        {
            _fileList = new FileListViewModel(
                new DirectoryListingService(_settings), new FileSearchService(_settings), new NullIconService(), _settings, _status);
            _sharing = new SharingViewModel(_ftp, _dialogs, _settings, _navigation, _fileList, _status)
            {
                Host = "127.0.0.1",
                Port = "2121",
                User = "anonymous"
            };
        }

        public void Dispose()
        {
            _temp.Dispose();
        }

        /// <summary>조작은 async void로 돌므로 끝날 때까지 기다린다.</summary>
        private async Task WaitIdleAsync()
        {
            Stopwatch clock = Stopwatch.StartNew();

            while (_sharing.IsBusy)
            {
                Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), "FTP 조작이 끝나지 않았습니다.");
                await Task.Delay(10);
            }
        }

        private async Task ConnectAsync()
        {
            _sharing.ConnectCommand.Execute("secret");
            await WaitIdleAsync();
        }

        [Fact]
        public async Task CommandsWaitForAConnection()
        {
            Assert.False(_sharing.UploadCommand.CanExecute(null));
            Assert.False(_sharing.DisconnectCommand.CanExecute(null));

            await ConnectAsync();

            Assert.True(_sharing.IsConnected);
            Assert.True(_sharing.UploadCommand.CanExecute(null));
            Assert.Equal("anonymous@127.0.0.1:2121  /", _sharing.HeaderText);
        }

        [Fact]
        public async Task OnlyASuccessfulConnectionIsRemembered()
        {
            _sharing.Restore(new SettingsData { FtpHost = "old", FtpPort = 21, FtpUser = "me" });
            Assert.Equal("21", _sharing.Port);
            _sharing.Host = "typo";
            _sharing.Port = "2121";
            _ftp.ConnectError = new FtpReplyException("530", "Authentication failed.");

            await ConnectAsync();

            Assert.False(_sharing.IsConnected);
            Assert.Contains("아이디 또는 비밀번호", Assert.Single(_dialogs.Messages));

            SettingsData captured = new SettingsData();
            _sharing.Capture(captured);
            Assert.Equal("old", captured.FtpHost);

            _ftp.ConnectError = null;
            _sharing.Host = "new";
            await ConnectAsync();

            _sharing.Capture(captured);
            Assert.Equal("new", captured.FtpHost);
            Assert.Equal(2121, captured.FtpPort);
            Assert.Equal("me", captured.FtpUser);
        }

        [Fact]
        public async Task UnreadableStartFolderStillCountsAsConnected()
        {
            _ftp.StartPath = "/home";
            _ftp.BrokenFolders.Add("/home");

            await ConnectAsync();

            Assert.True(_sharing.IsConnected);
            Assert.EndsWith("/home", _sharing.HeaderText);
            Assert.Contains("Permission denied. (550)", Assert.Single(_dialogs.Messages));
            Assert.True(_sharing.ParentFolderCommand.CanExecute(null));
        }

        [Fact]
        public async Task DisconnectClearsTheList()
        {
            _ftp.Files["/a.txt"] = 1;
            await ConnectAsync();
            Assert.Single(_sharing.Entries);

            _sharing.DisconnectCommand.Execute(null);

            Assert.True(_ftp.Disconnected);
            Assert.False(_sharing.IsConnected);
            Assert.Empty(_sharing.Entries);
            Assert.Equal("Not Connected", _sharing.HeaderText);
        }

        [Fact]
        public async Task OverwritingSeveralFilesAsksOnce()
        {
            _ftp.Files["/a.txt"] = 1;
            _ftp.Files["/b.txt"] = 1;
            _dialogs.BatchAnswer = ConfirmChoice.YesToAll;
            await ConnectAsync();

            _sharing.UploadPaths(new[] { _temp.CreateFile("a.txt"), _temp.CreateFile("b.txt") });
            await WaitIdleAsync();

            Assert.Equal(1, _dialogs.ConfirmCount);
            Assert.Equal(new[] { "/a.txt", "/b.txt" }, _ftp.Uploaded);
            Assert.Equal("2개 파일을 올렸습니다", _status.Text);
        }

        [Fact]
        public async Task UploadingAFolderCreatesItOnTheServer()
        {
            _temp.CreateFile(@"pics\x.jpg");
            _temp.CreateFile(@"pics\deep\y.jpg");
            await ConnectAsync();

            _sharing.UploadPaths(new[] { _temp.Combine("pics") });
            await WaitIdleAsync();

            Assert.Contains("/pics/deep", _ftp.Directories);
            Assert.Equal(new[] { "/pics/deep/y.jpg", "/pics/x.jpg" }, _ftp.Uploaded.OrderBy(path => path, StringComparer.Ordinal));
            Assert.Contains(_sharing.Entries, entry => entry.Name == "pics");
        }

        [Fact]
        public async Task CancellingStopsTheRemainingFiles()
        {
            await ConnectAsync();
            _ftp.BeforeTransfer = path =>
            {
                if (path == "/b.txt")
                    _sharing.CancelOperation();
            };

            _sharing.UploadPaths(new[] { _temp.CreateFile("a.txt"), _temp.CreateFile("b.txt"), _temp.CreateFile("c.txt") });
            await WaitIdleAsync();

            Assert.Equal(new[] { "/a.txt" }, _ftp.Uploaded);
            Assert.Equal("업로드를 취소했습니다 — 1개 파일은 처리되었습니다", _status.Text);
            Assert.Empty(_dialogs.Messages);
            Assert.False(_sharing.CanCancel);
        }

        [Fact]
        public async Task FailuresAreReportedOnceWithTheReason()
        {
            await ConnectAsync();
            _ftp.FailingUploads.Add("/a.txt");
            _ftp.FailingUploads.Add("/b.txt");

            _sharing.UploadPaths(new[] { _temp.CreateFile("a.txt"), _temp.CreateFile("b.txt"), _temp.CreateFile("c.txt") });
            await WaitIdleAsync();

            string message = Assert.Single(_dialogs.Messages);
            Assert.Contains("올리지 못한 항목", message);
            Assert.Contains("a.txt — Could not create file. (553)", message);
            Assert.Equal(new[] { "/c.txt" }, _ftp.Uploaded);
        }

        [Fact]
        public async Task DownloadingSeveralItemsIncludingAFolder()
        {
            _ftp.Directories.Add("/docs");
            _ftp.Files["/docs/in.txt"] = 1;
            _ftp.Files["/top.txt"] = 1;
            _navigation.OpenDirectory(new DirectoryInfo(_temp.Path));
            await ConnectAsync();

            _sharing.UpdateSelection(_sharing.Entries.ToList());
            _sharing.DownloadCommand.Execute(null);
            await WaitIdleAsync();

            Assert.True(File.Exists(_temp.Combine("docs", "in.txt")));
            Assert.True(File.Exists(_temp.Combine("top.txt")));
            Assert.Equal(1, _navigation.RefreshCount);
            Assert.Equal("2개 파일을 내려받았습니다", _status.Text);
        }

        [Fact]
        public async Task DownloadNeverReplacesAFolderWithAFile()
        {
            _ftp.Files["/a.txt"] = 1;
            _temp.CreateDirectory("a.txt");
            _navigation.OpenDirectory(new DirectoryInfo(_temp.Path));
            await ConnectAsync();

            _sharing.DownloadEntries(_sharing.Entries.ToList());
            await WaitIdleAsync();

            Assert.Empty(_ftp.Downloaded);
            Assert.Equal(0, _dialogs.ConfirmCount);
            Assert.Contains("같은 이름의 폴더", Assert.Single(_dialogs.Messages));
        }

        [Fact]
        public async Task TransferIsBlockedWhileSharingIsLocked()
        {
            await ConnectAsync();
            _settings.SharingLocked = true;

            _sharing.UploadPaths(new[] { _temp.CreateFile("a.txt") });

            Assert.False(_sharing.IsBusy);
            Assert.Empty(_ftp.Uploaded);
            Assert.Contains("잠겨", Assert.Single(_dialogs.Messages));
        }

        [Fact]
        public async Task DeleteUsesTheReportedSelection()
        {
            _ftp.Files["/a.txt"] = 1;
            _ftp.Files["/b.txt"] = 1;
            _ftp.Files["/c.txt"] = 1;
            await ConnectAsync();

            _sharing.UpdateSelection(_sharing.Entries.Where(entry => entry.Name != "b.txt").ToList());
            _sharing.DeleteCommand.Execute(null);
            await WaitIdleAsync();

            Assert.Equal(new[] { "/a.txt", "/c.txt" }, _ftp.Deleted.OrderBy(path => path, StringComparer.Ordinal));
            Assert.Equal("b.txt", Assert.Single(_sharing.Entries).Name);
        }

        [Fact]
        public async Task CaseOnlyRenameSkipsTheClashCheck()
        {
            _ftp.CaseInsensitive = true;
            _ftp.Files["/a.txt"] = 1;
            _dialogs.PromptAnswers.Enqueue("A.txt");
            await ConnectAsync();

            _sharing.UpdateSelection(_sharing.Entries.ToList());
            _sharing.RenameCommand.Execute(null);
            await WaitIdleAsync();

            Assert.Equal(("/a.txt", "/A.txt"), Assert.Single(_ftp.Renamed));
            Assert.Empty(_dialogs.Messages);
        }

        // ================= 정렬 · 날짜 =================

        /// <summary>서버가 준 순서와 상관없이 폴더 먼저 · 이름순(숫자는 크기대로)으로 보인다.</summary>
        [Fact]
        public async Task ListIsShownFoldersFirstInNaturalNameOrder()
        {
            _ftp.Files["/file10.txt"] = 1;
            _ftp.Files["/file2.txt"] = 1;
            _ftp.Directories.Add("/zeta");
            _ftp.Directories.Add("/alpha");

            await ConnectAsync();

            Assert.Equal(new[] { "alpha", "zeta", "file2.txt", "file10.txt" }, _sharing.Entries.Select(entry => entry.Name));
        }

        [Fact]
        public async Task ColumnHeaderSortsWithoutAskingTheServerAgain()
        {
            _ftp.Files["/small.bin"] = 10;
            _ftp.Files["/big.bin"] = 5000;
            _ftp.Directories.Add("/docs");
            await ConnectAsync();

            _sharing.SortByCommand.Execute(SortField.Size);

            Assert.Equal(new[] { "docs", "small.bin", "big.bin" }, _sharing.Entries.Select(entry => entry.Name));
            Assert.Equal(SortField.Size, _sharing.Sort.Field);

            // 같은 열을 다시 누르면 방향이 뒤집힌다. 폴더는 여전히 먼저다.
            _sharing.SortByCommand.Execute(SortField.Size);

            Assert.Equal(new[] { "docs", "big.bin", "small.bin" }, _sharing.Entries.Select(entry => entry.Name));
            Assert.False(_sharing.Sort.Ascending);

            // 다른 폴더를 읽어도 고른 정렬이 유지된다.
            _sharing.RefreshCommand.Execute(null);
            await WaitIdleAsync();

            Assert.Equal(new[] { "docs", "big.bin", "small.bin" }, _sharing.Entries.Select(entry => entry.Name));
        }

        [Fact]
        public async Task ModifiedDateIsShownWhenTheServerTellsIt()
        {
            _ftp.Files["/dated.txt"] = 1;
            _ftp.Files["/undated.txt"] = 1;
            _ftp.ModifiedTimes["/dated.txt"] = new DateTime(2025, 3, 9, 14, 5, 0);
            await ConnectAsync();

            Assert.Equal("2025-03-09 14:05", _sharing.Entries.Single(entry => entry.Name == "dated.txt").Date);
            Assert.Equal(string.Empty, _sharing.Entries.Single(entry => entry.Name == "undated.txt").Date);
        }

        // ================= 새 폴더 =================

        [Fact]
        public async Task NewFolderIsCreatedInTheCurrentServerFolder()
        {
            _ftp.Directories.Add("/pub");
            _ftp.StartPath = "/pub";
            _dialogs.PromptAnswers.Enqueue("reports");
            await ConnectAsync();

            _sharing.CreateFolderCommand.Execute(null);
            await WaitIdleAsync();

            Assert.Contains("/pub/reports", _ftp.Directories);
            Assert.Equal("reports", Assert.Single(_sharing.Entries).Name);
            Assert.Empty(_dialogs.Messages);
        }

        [Fact]
        public async Task NewFolderAsksAgainForAnUnusableNameAndRefusesAnExistingOne()
        {
            _ftp.Directories.Add("/taken");
            _dialogs.PromptAnswers.Enqueue("a/b");
            _dialogs.PromptAnswers.Enqueue("taken");
            await ConnectAsync();

            _sharing.CreateFolderCommand.Execute(null);
            await WaitIdleAsync();

            Assert.Equal(2, _dialogs.Messages.Count);
            Assert.Contains("'/'", _dialogs.Messages[0]);
            Assert.Contains("이미 있습니다", _dialogs.Messages[1]);
            Assert.DoesNotContain("/a/b", _ftp.Directories);
        }

        [Fact]
        public void NewFolderWaitsForAConnection()
        {
            Assert.False(_sharing.CreateFolderCommand.CanExecute(null));
        }

        // ================= 접속 중 표시 · 삭제 확인 =================

        /// <summary>응답 없는 서버에 접속하는 동안 무엇을 하는 중인지 보이고, 취소할 수 있다.</summary>
        [Fact]
        public async Task ConnectingShowsWhatIsHappeningAndCanBeCancelled()
        {
            _ftp.ConnectGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            _sharing.ConnectCommand.Execute("secret");

            Assert.True(_sharing.IsBusy);
            Assert.True(_sharing.CanCancel);
            Assert.StartsWith("Connecting...", _sharing.HeaderText);
            Assert.Equal("FTP 서버에 접속하는 중...", _status.Text);

            _sharing.CancelOperation();
            await WaitIdleAsync();

            Assert.False(_sharing.IsConnected);
            Assert.Equal("Not Connected", _sharing.HeaderText);
            Assert.Equal("접속을 취소했습니다", _status.Text);
            Assert.Empty(_dialogs.Messages);
        }

        /// <summary>서버에서 지우는 것은 되돌릴 수 없다. "아니오"가 기본인 확인창으로 묻는다.</summary>
        [Fact]
        public async Task DeleteAsksWithTheIrreversibleConfirmation()
        {
            _ftp.Files["/a.txt"] = 1;
            await ConnectAsync();
            _sharing.UpdateSelection(_sharing.Entries.ToList());
            _dialogs.ConfirmAnswer = false;

            _sharing.DeleteCommand.Execute(null);

            Assert.Contains("되돌릴 수 없습니다", Assert.Single(_dialogs.IrreversibleQuestions));
            Assert.Empty(_ftp.Deleted);
        }
    }

    public class SharingPathTests
    {
        [Theory]
        [InlineData("/a/b", "/a")]
        [InlineData("/a/b/", "/a")]
        [InlineData("/a", "/")]
        [InlineData("/", null)]
        [InlineData("", null)]
        public void ParentOfWalksUpOneLevel(string path, string? expected)
        {
            Assert.Equal(expected, SharingViewModel.ParentOf(path));
        }

        [Theory]
        [InlineData("/", "x.txt", "/x.txt")]
        [InlineData("/a", "x.txt", "/a/x.txt")]
        [InlineData("/a/", "x.txt", "/a/x.txt")]
        public void CombineRemoteNeverDoublesSlashes(string folder, string name, string expected)
        {
            Assert.Equal(expected, SharingViewModel.CombineRemote(folder, name));
        }
    }
}
