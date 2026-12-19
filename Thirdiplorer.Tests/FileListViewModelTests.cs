using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.FileSystem;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels;
using Thirdiplorer.ViewModels.Explorer;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class FileListViewModelTests
    {
        /// <summary>테스트가 정한 폴더에서만 예외를 던지고, 나머지는 진짜 서비스로 읽는다.</summary>
        private sealed class FaultyListingService : IDirectoryListingService
        {
            private readonly DirectoryListingService _inner;

            public FaultyListingService(AppSettings settings)
            {
                _inner = new DirectoryListingService(settings);
            }

            /// <summary>읽으면 던질 폴더와 그 예외.</summary>
            public Dictionary<string, Exception> Faults { get; } = new Dictionary<string, Exception>(StringComparer.OrdinalIgnoreCase);

            public Task<IReadOnlyList<FileListEntry>> ListAsync(DirectoryInfo directory, CancellationToken cancellationToken)
            {
                if (Faults.TryGetValue(directory.FullName, out Exception? fault))
                    return Task.FromException<IReadOnlyList<FileListEntry>>(fault);

                return _inner.ListAsync(directory, cancellationToken);
            }
        }

        /// <summary>
        /// 읽다가 예상 밖의 예외가 나도 이전 폴더의 목록을 남겨 두지 않는다 —
        /// 남기면 경로란은 새 폴더인데 목록은 옛 폴더라, 삭제 · 복사가 엉뚱한 항목을 대상으로 돈다.
        /// </summary>
        [Theory]
        [InlineData(false, "목록을 읽는 중 오류가 발생했습니다")]
        [InlineData(true, "접근 권한이 없습니다")]
        public void AFailedReadNeverLeavesThePreviousFolderOnScreen(bool expected, string emptyText)
        {
            UiThread.Run(async () =>
            {
                using (TempDirectory temp = new TempDirectory())
                {
                    AppSettings settings = new AppSettings();
                    FaultyListingService listing = new FaultyListingService(settings);
                    StatusViewModel status = new StatusViewModel();
                    FileListViewModel list = new FileListViewModel(listing, new FileSearchService(settings), new NullIconService(), settings, status);

                    temp.CreateFile(@"good\a.txt");
                    string good = temp.Combine("good");
                    string bad = temp.CreateDirectory("bad");

                    listing.Faults[bad] = expected
                        ? new UnauthorizedAccessException("denied")
                        : new InvalidOperationException("unexpected");

                    list.ShowDirectory(new DirectoryInfo(good));
                    await UiThread.WaitAsync(() => list.Entries.Count == 1, "첫 폴더가 뜨기");

                    list.ShowDirectory(new DirectoryInfo(bad));
                    await UiThread.WaitAsync(() => list.IsShowingDirectory(bad), "실패한 폴더로 바뀌기");

                    Assert.Empty(list.Entries);
                    Assert.Equal(emptyText, list.EmptyText);
                    Assert.Equal("bad", list.FolderName);
                    Assert.Equal("0 Items", status.Text);
                }
            });
        }
    }
}
