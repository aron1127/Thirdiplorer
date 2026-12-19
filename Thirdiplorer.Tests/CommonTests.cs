using Thirdiplorer.Common;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Tests.Support;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class PathNamesTests
    {
        [Theory]
        [InlineData(@"C:\a", @"C:\a\")]
        [InlineData(@"C:\A", @"c:\a")]
        [InlineData(@"C:\", @"C:\")]
        public void SamePathsIgnoreTrailingSeparatorAndCase(string a, string b)
        {
            Assert.True(PathNames.AreSame(a, b));
        }

        [Theory]
        [InlineData(@"C:\a", @"C:\a\b", true)]
        [InlineData(@"C:\a", @"C:\a", true)]
        [InlineData(@"C:\", @"C:\a", true)]
        [InlineData(@"C:\a", @"C:\ab", false)]
        [InlineData(@"C:\a\b", @"C:\a", false)]
        public void IsSameOrUnderRespectsNameBoundaries(string ancestor, string path, bool expected)
        {
            Assert.Equal(expected, PathNames.IsSameOrUnder(ancestor, path));
        }

        [Fact]
        public void MissingPathsAreNeverTheSame()
        {
            Assert.False(PathNames.AreSame(null, null));
            Assert.False(PathNames.AreSame(@"C:\a", ""));
        }
    }

    public class WindowsNamesTests
    {
        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("   ")]
        [InlineData(".")]
        [InlineData("..")]
        [InlineData("a/b")]
        [InlineData(@"..\escape")]
        [InlineData("a:b")]
        [InlineData("a:b.txt")]
        [InlineData("dot.")]
        [InlineData("name ")]
        [InlineData("CON")]
        [InlineData("con.txt")]
        [InlineData("CON.txt")]
        [InlineData("LPT1")]
        public void UnusableNamesHaveAReason(string name)
        {
            Assert.NotNull(WindowsNames.Problem(name));
        }

        [Theory]
        [InlineData("report.txt")]
        [InlineData("새 폴더")]
        [InlineData("CONSOLE.txt")]
        [InlineData("CONSOLE.log")]
        [InlineData(".gitignore")]
        public void OrdinaryNamesPass(string name)
        {
            Assert.Null(WindowsNames.Problem(name));
        }
    }

    public class OverwriteQuestionTests
    {
        [Theory]
        [InlineData(ConfirmChoice.YesToAll, true)]
        [InlineData(ConfirmChoice.NoToAll, false)]
        public void AnswerForAllStopsAsking(ConfirmChoice choice, bool expected)
        {
            FakeDialogService dialogs = new FakeDialogService { BatchAnswer = choice };
            OverwriteQuestion question = new OverwriteQuestion(dialogs);

            Assert.Equal(expected, question.Ask("a", 2));
            Assert.Equal(expected, question.Ask("b", 1));
            Assert.Equal(expected, question.Ask("c", 0));
            Assert.Equal(1, dialogs.ConfirmCount);
        }

        [Fact]
        public void LastItemUsesPlainConfirm()
        {
            FakeDialogService dialogs = new FakeDialogService { ConfirmAnswer = false, BatchAnswer = ConfirmChoice.YesToAll };

            Assert.False(new OverwriteQuestion(dialogs).Ask("a", 0));
        }
    }
}
