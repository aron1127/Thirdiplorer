using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels;
using Xunit;

namespace Thirdiplorer.Tests
{
    /// <summary>본 창 ViewModel — 이동과 설정 변경을 목록 · 경로란에 맞추는 일, 설정 저장 · 복원, 종료 확인.</summary>
    public class MainViewModelTests
    {
        [Fact]
        public void NavigationFillsTheListThePathBarAndTheFolderName()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile(@"docs\a.txt");
                    shell.Temp.CreateDirectory(@"docs\sub");
                    string docs = shell.Temp.Combine("docs");

                    await shell.OpenAsync(docs);

                    Assert.Equal(new[] { "sub", "a.txt" }, shell.Names);
                    Assert.Equal(docs, shell.PathBar.Path);
                    Assert.Equal("docs", shell.FileList.FolderName);
                    Assert.Equal("2 Items", shell.Status.Text);
                    Assert.Equal(string.Empty, shell.FileList.EmptyText);
                }
            });
        }

        [Fact]
        public void EmptyFolderSaysSo()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    await shell.OpenAsync(shell.Temp.CreateDirectory("empty"));

                    Assert.Equal("표시할 항목이 없습니다", shell.FileList.EmptyText);
                }
            });
        }

        [Fact]
        public void ShowingHiddenFilesRereadsTheList()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string hidden = shell.Temp.CreateFile(@"docs\secret.txt");
                    shell.Temp.CreateFile(@"docs\plain.txt");
                    File.SetAttributes(hidden, FileAttributes.Hidden);

                    await shell.OpenAsync(shell.Temp.Combine("docs"));
                    Assert.Equal(new[] { "plain.txt" }, shell.Names);

                    shell.Settings.ShowHiddenFiles = true;
                    await shell.WaitForNameAsync("secret.txt");

                    Assert.True(shell.Entry("secret.txt").IsHidden);
                }
            });
        }

        [Fact]
        public void ListVisibilityRereadsTheListAndUpdatesTheFilterSummary()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile(@"docs\a.txt");
                    shell.Temp.CreateDirectory(@"docs\sub");
                    await shell.OpenAsync(shell.Temp.Combine("docs"));

                    shell.Settings.ListVisibility = ListVisibility.FoldersOnly;
                    await shell.WaitForNoNameAsync("a.txt");

                    Assert.Equal(new[] { "sub" }, shell.Names);
                    Assert.Equal("필터: 폴더만", shell.Main.FilterSummary);
                }
            });
        }

        [Fact]
        public void RefreshKeepsTheSelection()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("a.txt");
                    shell.Temp.CreateFile("b.txt");
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.Select("b.txt");
                    shell.Temp.CreateFile("c.txt");

                    shell.Commands.RefreshCommand.Execute(null);
                    await shell.WaitForNameAsync("c.txt");

                    Assert.Equal("b.txt", shell.FileList.SingleSelectedEntry?.Name);
                    Assert.True(shell.LastSelectionRequest?.KeepScroll);
                }
            });
        }

        [Fact]
        public void ManagerScreenIsNotAFileScreen()
        {
            UiThread.Run(() =>
            {
                using (TestShell shell = new TestShell())
                {
                    Assert.True(shell.Main.IsFileScreen);

                    shell.Main.ShowManagerCommand.Execute(null);
                    Assert.False(shell.Main.IsFileScreen);

                    shell.Main.ShowSharingCommand.Execute(null);
                    Assert.True(shell.Main.IsFileScreen);
                }

                return Task.CompletedTask;
            });
        }

        [Fact]
        public void LeavingTheManagerScreenSavesTheSettings()
        {
            UiThread.Run(() =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Main.ShowManagerCommand.Execute(null);
                    shell.Settings.ShowHiddenFiles = true;
                    Assert.False(File.Exists(shell.SettingsPath));

                    shell.Main.ShowExplorerCommand.Execute(null);

                    Assert.True(new JsonSettingsStore(shell.SettingsPath).Load().ShowHiddenFiles);
                }

                return Task.CompletedTask;
            });
        }

        [Fact]
        public void SettingsSurviveASaveAndARestore()
        {
            UiThread.Run(() =>
            {
                string favorite;

                using (TestShell first = new TestShell())
                {
                    favorite = first.Temp.CreateDirectory("favorite");

                    first.Settings.TabBarLocked = true;
                    first.Settings.SearchMatch = SearchMatchMode.Contains;
                    first.Main.Manager.SortByCommand.Execute(SortField.Size);
                    first.Main.Manager.SortByCommand.Execute(SortField.Size);
                    first.Main.Tabs.Restore(new SettingsData { FavoriteFolders = { favorite } });
                    first.Main.ThemeTool.ColorCode = "#102030";
                    first.Main.ThemeTool.OpacityPercent = 50;
                    first.Main.Extensions.NewExtensionText = "txt";
                    first.Main.Extensions.AddCommand.Execute(null);
                    first.Main.Extensions.ToggleCommand.Execute(first.Main.Extensions.Entries.Single());

                    first.Main.SaveSettings();

                    using (TestShell second = new TestShell())
                    {
                        File.Copy(first.SettingsPath, CreateParent(second.SettingsPath));

                        second.Main.RestoreSettings();

                        Assert.True(second.Settings.TabBarLocked);
                        Assert.Equal(SearchMatchMode.Contains, second.Settings.SearchMatch);
                        Assert.Equal(SortField.Size, second.Main.Manager.SortField);
                        Assert.False(second.Main.Manager.SortAscending);
                        Assert.Equal(favorite, second.Main.Tabs.Tabs.Single().Directory.FullName);
                        Assert.Equal("#102030", second.Main.ThemeTool.ColorCode);
                        Assert.Equal(50, second.Main.ThemeTool.OpacityPercent);
                        Assert.True(second.Settings.ExtensionFilter.IsActive);
                        Assert.Equal("필터: .txt", MainViewModel.DescribeFilters(second.Settings));
                    }
                }

                return Task.CompletedTask;
            });
        }

        [Fact]
        public void ExitNeedsNoConfirmationWhenIdle()
        {
            UiThread.Run(() =>
            {
                using (TestShell shell = new TestShell())
                {
                    Assert.Equal(ExitDecision.CloseNow, shell.Main.ConfirmExit());
                    Assert.Equal(0, shell.Dialogs.ConfirmCount);
                }

                return Task.CompletedTask;
            });
        }

        /// <summary>파일을 둘 폴더를 만들고 그 경로를 그대로 돌려준다.</summary>
        private static string CreateParent(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            return path;
        }
    }
}
