using System;
using System.Linq;
using System.Threading.Tasks;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels.Explorer;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class PathBarResolveTests
    {
        [Theory]
        [InlineData("..", @"C:\a\b", @"C:\a")]
        [InlineData(@"sub\deeper", @"C:\a", @"C:\a\sub\deeper")]
        [InlineData("\"C:\\x y\"", @"C:\a", @"C:\x y")]
        [InlineData(@"D:\other", @"C:\a", @"D:\other")]
        public void RelativePathsResolveAgainstTheCurrentFolder(string text, string current, string expected)
        {
            Assert.Equal(expected, PathBarViewModel.ResolvePath(text, current));
        }

        [Fact]
        public void EnvironmentVariablesAreExpanded()
        {
            string expected = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

            Assert.Equal(expected, PathBarViewModel.ResolvePath("%windir%", @"C:\a"), ignoreCase: true);
        }

        [Fact]
        public void RelativePathWithoutACurrentFolderIsRejected()
        {
            Assert.Throws<ArgumentException>(() => PathBarViewModel.ResolvePath("..", null));
        }
    }

    /// <summary>경로란과 검색칸(<c>PathBarViewModel</c>)을 창 없이 돌려 본다.</summary>
    public class PathBarViewModelTests
    {
        [Fact]
        public void EnterOnAFolderPathOpensIt()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string inner = shell.Temp.CreateDirectory("inner");

                    shell.PathBar.Path = "\"" + inner + "\"  ";
                    shell.PathBar.GoToPathCommand.Execute(null);
                    await UiThread.WaitAsync(() => shell.FileList.IsShowingDirectory(inner), "폴더가 뜨기");

                    // 이동하면 경로란은 따옴표 · 공백 없는 실제 경로로 바뀐다.
                    Assert.Equal(inner, shell.PathBar.Path);
                }
            });
        }

        [Fact]
        public void RelativePathIsResolvedAgainstTheOpenFolder()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string inner = shell.Temp.CreateDirectory("inner");
                    await shell.OpenAsync(inner);

                    shell.PathBar.Path = "..";
                    shell.PathBar.GoToPathCommand.Execute(null);
                    await UiThread.WaitAsync(() => shell.FileList.IsShowingDirectory(shell.Temp.Path), "상위 폴더가 뜨기");

                    Assert.Equal(shell.Temp.Path, shell.Navigation.CurrentDirectory?.FullName);
                }
            });
        }

        [Fact]
        public void EnterOnAFilePathOpensItsFolderAndSelectsTheFile()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    string file = shell.Temp.CreateFile(@"inner\a.txt");

                    shell.PathBar.Path = file;
                    shell.PathBar.GoToPathCommand.Execute(null);
                    await UiThread.WaitAsync(() => shell.FileList.SingleSelectedEntry != null, "파일이 선택되기");

                    Assert.Equal("a.txt", shell.FileList.SingleSelectedEntry?.Name);
                    Assert.Equal(shell.Temp.Combine("inner"), shell.Navigation.CurrentDirectory?.FullName);
                }
            });
        }

        [Fact]
        public void MissingPathOnlyTellsTheUser()
        {
            UiThread.Run(() =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.PathBar.Path = shell.Temp.Combine("nowhere");
                    shell.PathBar.GoToPathCommand.Execute(null);

                    Assert.Contains("찾을 수 없습니다", Assert.Single(shell.Dialogs.Messages));
                    Assert.Null(shell.Navigation.CurrentDirectory);
                }

                return Task.CompletedTask;
            });
        }

        [Fact]
        public void EscapeRestoresTheOpenFolderPath()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    await shell.OpenAsync(shell.Temp.Path);
                    shell.PathBar.Path = "typing something";

                    shell.PathBar.RevertPathCommand.Execute(null);

                    Assert.Equal(shell.Temp.Path, shell.PathBar.Path);
                }
            });
        }

        [Fact]
        public void SearchShowsResultsAndEscapeReturnsToTheFolder()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("plan.txt");
                    shell.Temp.CreateFile(@"deep\plan-b.txt");
                    shell.Temp.CreateFile("other.txt");
                    await shell.OpenAsync(shell.Temp.Path);

                    shell.PathBar.SearchKeyword = " plan ";
                    shell.PathBar.SearchCommand.Execute(null);
                    await UiThread.WaitAsync(() => shell.FileList.IsShowingSearch, "검색 결과가 뜨기");

                    Assert.Equal(new[] { "plan-b.txt", "plan.txt" }, shell.Names.OrderBy(name => name).ToArray());
                    Assert.Equal("2 Results", shell.Status.Text);

                    shell.PathBar.ClearSearchCommand.Execute(null);
                    await UiThread.WaitAsync(() => shell.FileList.IsShowingDirectory(shell.Temp.Path), "폴더 목록으로 돌아오기");

                    Assert.Equal(string.Empty, shell.PathBar.SearchKeyword);
                    Assert.Contains("other.txt", shell.Names);
                }
            });
        }

        [Fact]
        public void SearchNeedsAKeywordAndAnOpenFolder()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.PathBar.SearchKeyword = "plan";
                    shell.PathBar.SearchCommand.Execute(null);

                    await shell.OpenAsync(shell.Temp.Path);
                    shell.PathBar.SearchKeyword = "   ";
                    shell.PathBar.SearchCommand.Execute(null);

                    Assert.Equal(2, shell.Dialogs.Messages.Count);
                    Assert.False(shell.FileList.IsShowingSearch);
                }
            });
        }
    }
}
