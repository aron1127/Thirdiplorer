using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Thirdiplorer.Models;
using Thirdiplorer.Services.FileSystem;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels;
using Xunit;

namespace Thirdiplorer.Tests
{
    /// <summary>폴더마다 다른 정렬 — 기본은 이름순, 다운로드 폴더는 최신 날짜순.</summary>
    public class FolderSortTests
    {
        [Fact]
        public void ListIsSortedByNaturalNameWithFoldersFirstByDefault()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile(@"docs\file10.txt");
                    shell.Temp.CreateFile(@"docs\file2.txt");
                    shell.Temp.CreateFile(@"docs\Apple.txt");
                    shell.Temp.CreateDirectory(@"docs\zeta");

                    await shell.OpenAsync(shell.Temp.Combine("docs"));

                    // 폴더가 먼저, 그다음 이름순. 숫자는 크기대로(file2가 file10 앞).
                    Assert.Equal(new[] { "zeta", "Apple.txt", "file2.txt", "file10.txt" }, shell.Names);
                    Assert.Equal(SortField.Name, shell.Main.Manager.SortField);
                    Assert.True(shell.Main.Manager.SortAscending);
                }
            });
        }

        [Fact]
        public void DownloadsFolderShowsNewestFirstAndOtherFoldersGoBackToNameOrder()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string old = shell.Temp.CreateFile(@"Downloads\a-old.zip");
                    string recent = shell.Temp.CreateFile(@"Downloads\z-new.zip");
                    File.SetLastWriteTime(old, new DateTime(2024, 1, 1));
                    File.SetLastWriteTime(recent, new DateTime(2026, 1, 1));
                    shell.Temp.CreateFile(@"docs\b.txt");
                    shell.Temp.CreateFile(@"docs\a.txt");

                    await shell.OpenAsync(shell.DownloadsPath);

                    Assert.Equal(new[] { "z-new.zip", "a-old.zip" }, shell.Names);
                    Assert.Equal(SortField.Modified, shell.Main.Manager.SortField);
                    Assert.False(shell.Main.Manager.SortAscending);

                    await shell.OpenAsync(shell.Temp.Combine("docs"));

                    Assert.Equal(new[] { "a.txt", "b.txt" }, shell.Names);
                    Assert.Equal(SortField.Name, shell.Main.Manager.SortField);
                }
            });
        }

        /// <summary>다운로드 폴더에서 고른 정렬은 다운로드 폴더에만, 다른 폴더에서 고른 정렬은 다른 폴더에만 남는다.</summary>
        [Fact]
        public void EachKindOfFolderRemembersItsOwnSort()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile(@"Downloads\a.zip");
                    shell.Temp.CreateFile(@"docs\a.txt");
                    string docs = shell.Temp.Combine("docs");

                    await shell.OpenAsync(shell.DownloadsPath);
                    shell.Main.Manager.SortByCommand.Execute(SortField.Size);

                    await shell.OpenAsync(docs);
                    Assert.Equal(SortField.Name, shell.Main.Manager.SortField);
                    shell.Main.Manager.SortByCommand.Execute(SortField.Kind);

                    await shell.OpenAsync(shell.DownloadsPath);
                    Assert.Equal(SortField.Size, shell.Main.Manager.SortField);

                    SettingsData saved = new SettingsData();
                    shell.Main.Manager.Capture(saved);

                    Assert.Equal(SortField.Kind, saved.SortField);
                    Assert.Equal(SortField.Size, saved.DownloadsSortField);
                }
            });
        }

        [Fact]
        public void SortButtonsDescribeTheFolderOnScreen()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile(@"Downloads\a.zip");

                    await shell.OpenAsync(shell.DownloadsPath);

                    Assert.Equal(new[] { SortField.Modified }, shell.Main.Manager.SortOptions.Where(option => option.IsActive).Select(option => option.Field));
                    Assert.Contains("내림차순", shell.Main.Manager.SortOptions.Single(option => option.IsActive).Label);
                }
            });
        }

        /// <summary>한 번도 정렬을 고르지 않은 옛 설정 파일(None)을 읽어도 기본 정렬이 적용된다.</summary>
        [Fact]
        public void OldSettingsWithoutASortKeepTheDefaults()
        {
            SortState state = new SortState(SortField.Name, true);

            state.Restore(SortField.None, false);

            Assert.Equal(SortField.Name, state.Field);
            Assert.True(state.Ascending);

            state.Restore(SortField.Size, false);

            Assert.Equal(SortField.Size, state.Field);
            Assert.False(state.Ascending);
        }

        [Fact]
        public void PressingTheSameFieldFlipsTheDirection()
        {
            SortState state = new SortState(SortField.Name, true);

            state.Toggle(SortField.Name);
            Assert.False(state.Ascending);

            state.Toggle(SortField.Size);
            Assert.Equal(SortField.Size, state.Field);
            Assert.True(state.Ascending);

            state.Toggle(SortField.None);
            Assert.Equal(SortField.Size, state.Field);
        }
    }

    /// <summary>켜고 끌 때 이어지는 것들 — 마지막 폴더, 창 배치, 즐겨찾기.</summary>
    public class SessionMemoryTests
    {
        [Fact]
        public void StartOpensTheFolderFromLastTime()
        {
            UiThread.Run(async () =>
            {
                string settingsPath;
                string docs;

                using (TestShell first = new TestShell())
                {
                    docs = first.Temp.CreateDirectory("docs");
                    await first.OpenAsync(docs);
                    first.Main.SaveSettings();
                    settingsPath = first.SettingsPath;

                    using (TestShell second = new TestShell())
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(second.SettingsPath)!);
                        File.Copy(settingsPath, second.SettingsPath);
                        second.Main.RestoreSettings();

                        await second.Main.OpenStartDirectoryAsync();
                        await UiThread.WaitAsync(() => second.FileList.IsShowingDirectory(docs), "지난번 폴더가 뜨기");

                        Assert.Equal("docs - Thirdiplorer", second.Main.WindowTitle);
                    }
                }
            });
        }

        [Fact]
        public void StartFallsBackToTheDesktopWhenTheLastFolderIsGone()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string desktop = shell.Temp.CreateDirectory("Desktop");
                    Directory.CreateDirectory(Path.GetDirectoryName(shell.SettingsPath)!);
                    new JsonSettingsStore(shell.SettingsPath).Save(new SettingsData { LastDirectory = shell.Temp.Combine("deleted") });
                    shell.Main.RestoreSettings();

                    await shell.Main.OpenStartDirectoryAsync();

                    Assert.Equal(desktop, shell.Navigation.CurrentDirectory?.FullName);
                }
            });
        }

        [Fact]
        public void StartDoesNothingWhenNoFolderExistsOrOneIsAlreadyOpen()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    await shell.Main.OpenStartDirectoryAsync();
                    Assert.Null(shell.Navigation.CurrentDirectory);

                    string docs = shell.Temp.CreateDirectory("docs");
                    shell.Temp.CreateDirectory("Desktop");
                    await shell.OpenAsync(docs);

                    await shell.Main.OpenStartDirectoryAsync();
                    Assert.Equal(docs, shell.Navigation.CurrentDirectory?.FullName);
                }
            });
        }

        /// <summary>이번에 아무 폴더도 열지 않고 꺼도 지난번 폴더 기록은 지워지지 않는다.</summary>
        [Fact]
        public void LastFolderSurvivesASessionThatOpenedNothing()
        {
            UiThread.Run(() =>
            {
                using (TestShell shell = new TestShell())
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(shell.SettingsPath)!);
                    new JsonSettingsStore(shell.SettingsPath).Save(new SettingsData { LastDirectory = @"Z:\somewhere" });
                    shell.Main.RestoreSettings();

                    shell.Main.SaveSettings();

                    Assert.Equal(@"Z:\somewhere", new JsonSettingsStore(shell.SettingsPath).Load().LastDirectory);
                }

                return Task.CompletedTask;
            });
        }

        [Fact]
        public void FavoriteTabsAreSavedAsSoonAsTheyChange()
        {
            UiThread.Run(() =>
            {
                using (TestShell shell = new TestShell())
                {
                    string folder = shell.Temp.CreateDirectory("fav");

                    shell.Main.Tabs.AddPaths(new[] { folder });

                    Assert.Equal(new[] { folder }, new JsonSettingsStore(shell.SettingsPath).Load().FavoriteFolders);

                    shell.Main.Tabs.RemoveCommand.Execute(shell.Main.Tabs.Tabs.Single());

                    Assert.Empty(new JsonSettingsStore(shell.SettingsPath).Load().FavoriteFolders);
                }

                return Task.CompletedTask;
            });
        }

        [Fact]
        public void WindowLayoutSurvivesASaveAndARestore()
        {
            WindowLayoutViewModel layout = new WindowLayoutViewModel
            {
                Bounds = new Rect(100, 50, 1400, 800),
                IsMaximized = true,
                TreeWidth = 250
            };
            layout.ColumnWidths.AddRange(new[] { 300.0, 130, 90, 80 });

            SettingsData data = new SettingsData();
            layout.Capture(data);

            WindowLayoutViewModel restored = new WindowLayoutViewModel();
            restored.Restore(data);

            Assert.Equal(new Rect(100, 50, 1400, 800), restored.Bounds);
            Assert.True(restored.IsMaximized);
            Assert.Equal(250, restored.TreeWidth);
            Assert.Equal(new[] { 300.0, 130, 90, 80 }, restored.ColumnWidths);
        }

        [Fact]
        public void NeverSavedLayoutHasNoBounds()
        {
            WindowLayoutViewModel layout = new WindowLayoutViewModel();
            layout.Restore(new SettingsData());

            Assert.Null(layout.Bounds);
            Assert.False(layout.IsMaximized);
            Assert.Empty(layout.ColumnWidths);
        }

        [Theory]
        // 화면 안에 있으면 그대로.
        [InlineData(100, 100, 1300, 700, 100, 100, 1300, 700)]
        // 오른쪽 모니터를 뗀 경우: 화면 안으로 옮긴다.
        [InlineData(2500, 100, 1300, 700, 620, 100, 1300, 700)]
        // 왼쪽 위로 벗어난 경우.
        [InlineData(-500, -300, 1300, 700, 0, 0, 1300, 700)]
        // 화면보다 큰 경우: 화면 크기로 줄인다.
        [InlineData(0, 0, 3000, 2000, 0, 0, 1920, 1040)]
        // 최소 크기보다 작게 저장된 경우: 최소 크기로 키운다.
        [InlineData(10, 10, 200, 100, 10, 10, 1269, 700)]
        public void SavedBoundsAreBroughtBackOntoTheScreen(double left, double top, double width, double height, double expectedLeft, double expectedTop, double expectedWidth, double expectedHeight)
        {
            Rect fitted = WindowLayoutViewModel.FitToScreen(new Rect(left, top, width, height), new Rect(0, 0, 1920, 1040), new Size(1269, 700));

            Assert.Equal(new Rect(expectedLeft, expectedTop, expectedWidth, expectedHeight), fitted);
        }

        [Fact]
        public void BrokenLayoutValuesInTheSettingsFileAreDropped()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string path = temp.CreateFile("settings.json",
                    "{ \"WindowWidth\": -5, \"WindowHeight\": 0, \"TreeWidth\": -1, \"ColumnWidths\": [200, -3, 100, 100], \"LastDirectory\": null, \"DownloadsSortField\": 99 }");

                SettingsData data = new JsonSettingsStore(path).Load();

                Assert.Null(data.WindowWidth);
                Assert.Null(data.WindowHeight);
                Assert.Null(data.TreeWidth);
                Assert.Empty(data.ColumnWidths);
                Assert.Equal(string.Empty, data.LastDirectory);
                Assert.Equal(SortField.None, data.DownloadsSortField);
            }
        }
    }

    /// <summary>바깥에서 폴더가 바뀌었을 때의 자동 새로 고침.</summary>
    public class AutoRefreshTests
    {
        [Fact]
        public void OutsideChangeRereadsTheListAndKeepsTheSelection()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("a.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("a.txt");

                    Assert.Equal(shell.Temp.Path, shell.Watcher.WatchedPath);

                    shell.Temp.CreateFile("made-outside.txt");
                    shell.Watcher.RaiseChanged();
                    await shell.WaitForNameAsync("made-outside.txt");

                    Assert.Equal("a.txt", shell.FileList.SingleSelectedEntry?.Name);
                }
            });
        }

        /// <summary>검색 결과를 보고 있을 때 다시 읽으면 검색을 처음부터 다시 돌리게 된다. 그때는 가만히 둔다.</summary>
        [Fact]
        public void OutsideChangeIsIgnoredWhileShowingSearchResults()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("plan.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.PathBar.SearchKeyword = "plan";
                    shell.PathBar.SearchCommand.Execute(null);
                    await UiThread.WaitAsync(() => shell.FileList.IsShowingSearch, "검색 결과가 뜨기");

                    int watchCount = shell.Watcher.WatchCount;
                    shell.Watcher.RaiseChanged();

                    // 새로 고침이 일어났다면 감시를 다시 걸었을 것이다.
                    Assert.Equal(watchCount, shell.Watcher.WatchCount);
                    Assert.True(shell.FileList.IsShowingSearch);
                }
            });
        }

        /// <summary>목록을 읽을 때마다(이동 · 새로 고침) 감시 기준을 새로 잡는다 — 방금 읽은 것을 변경으로 알리지 않게.</summary>
        [Fact]
        public void EveryListingResetsTheWatch()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    await shell.OpenAsync(shell.Temp.Path);
                    int afterOpen = shell.Watcher.WatchCount;

                    shell.Commands.RefreshCommand.Execute(null);

                    Assert.Equal(afterOpen + 1, shell.Watcher.WatchCount);
                }
            });
        }

        [Fact]
        public async Task WatcherReportsCreateDeleteAndRenameButNotTheFolderItWasJustPointedAt()
        {
            using (TempDirectory temp = new TempDirectory())
            using (DirectoryWatcher watcher = new DirectoryWatcher(TimeSpan.FromMilliseconds(40)))
            {
                int changes = 0;
                watcher.Changed += (sender, e) => changes++;

                string folder = temp.CreateDirectory("watched");
                watcher.Watch(folder);

                // 방금 가리킨 폴더의 지금 상태는 기준일 뿐이다.
                await Task.Delay(250);
                Assert.Equal(0, changes);

                // 폴더의 수정 시각은 해상도가 거칠 수 있어 조금 기다렸다가 바꾼다.
                temp.CreateFile(@"watched\new.txt");
                await WaitAsync(() => changes == 1);

                File.Move(Path.Combine(folder, "new.txt"), Path.Combine(folder, "renamed.txt"));
                await WaitAsync(() => changes == 2);

                File.Delete(Path.Combine(folder, "renamed.txt"));
                await WaitAsync(() => changes == 3);

                // 다른 폴더로 옮기면 그 폴더의 지금 상태가 새 기준이 된다.
                watcher.Watch(temp.Path);
                await Task.Delay(250);
                Assert.Equal(3, changes);
            }
        }

        [Fact]
        public async Task WatcherReportsWhenTheFolderDisappears()
        {
            using (TempDirectory temp = new TempDirectory())
            using (DirectoryWatcher watcher = new DirectoryWatcher(TimeSpan.FromMilliseconds(40)))
            {
                int changes = 0;
                watcher.Changed += (sender, e) => changes++;

                string folder = temp.CreateDirectory("watched");
                watcher.Watch(folder);
                await Task.Delay(250);

                Directory.Delete(folder);
                await WaitAsync(() => changes == 1);
            }
        }

        private static async Task WaitAsync(Func<bool> condition)
        {
            DateTime limit = DateTime.UtcNow.AddSeconds(10);

            while (!condition())
            {
                Assert.True(DateTime.UtcNow < limit, "기다리던 변경 알림이 오지 않았습니다.");
                await Task.Delay(20);
            }
        }
    }

    /// <summary>이동 명령은 갈 곳이 있을 때만 켜진다(버튼이 흐려지고 단축키도 먹지 않는다).</summary>
    public class NavigationCommandTests
    {
        [Fact]
        public void BackForwardAndUpFollowWhereTheUserCanGo()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string inner = shell.Temp.CreateDirectory(@"outer\inner");
                    string outer = shell.Temp.Combine("outer");

                    Assert.False(shell.Commands.GoBackCommand.CanExecute(null));
                    Assert.False(shell.Commands.GoUpCommand.CanExecute(null));

                    await shell.OpenAsync(outer);
                    await shell.OpenAsync(inner);

                    Assert.True(shell.Commands.GoBackCommand.CanExecute(null));
                    Assert.False(shell.Commands.GoForwardCommand.CanExecute(null));
                    Assert.True(shell.Commands.GoUpCommand.CanExecute(null));

                    shell.Commands.GoBackCommand.Execute(null);
                    await UiThread.WaitAsync(() => shell.FileList.IsShowingDirectory(outer), "뒤로 가기");

                    Assert.True(shell.Commands.GoForwardCommand.CanExecute(null));

                    await shell.OpenAsync(Path.GetPathRoot(outer)!);

                    Assert.False(shell.Commands.GoUpCommand.CanExecute(null));
                    Assert.Equal(Path.GetPathRoot(outer) + " - Thirdiplorer", shell.Main.WindowTitle);
                }
            });
        }
    }
}
