using Thirdiplorer.Common;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.ViewModels.Manager;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class FileSizeFormatterTests
    {
        [Theory]
        // 1KB 미만에도 단위를 붙인다 — 숫자만 있으면 바이트인지 KB인지 알 수 없다.
        [InlineData(0L, "0B")]
        [InlineData(1023L, "1023B")]
        [InlineData(1024L, "1KB")]
        [InlineData(1536L, "1.5KB")]
        [InlineData(5L * 1024 * 1024, "5MB")]
        [InlineData(2040109465L, "1.9GB")]
        public void FormatsWithOneDecimal(long bytes, string expected)
        {
            Assert.Equal(expected, FileSizeFormatter.Format(bytes));
        }
    }

    public class EntryDisplayTests
    {
        [Theory]
        [InlineData(".txt", "TXT File")]
        [InlineData(".Mp3", "MP3 File")]
        [InlineData("", "File")]
        [InlineData(null, "File")]
        public void FileTypeLabelUsesUpperCaseExtension(string? extension, string expected)
        {
            Assert.Equal(expected, EntryDisplay.FileTypeLabel(extension));
        }

        [Fact]
        public void OptionalSizeIsEmptyForFolders()
        {
            Assert.Equal(string.Empty, EntryDisplay.OptionalSize(null));
            Assert.Equal("1KB", EntryDisplay.OptionalSize(1024));
        }
    }

    public class ExtensionFilterTests
    {
        [Fact]
        public void IsActiveOnlyWhileSomethingIsAdded()
        {
            ExtensionFilter filter = new ExtensionFilter();
            Assert.False(filter.IsActive);

            filter.Add(".txt");
            Assert.True(filter.IsActive);

            filter.Remove(".TXT");
            Assert.False(filter.IsActive);
        }

        [Fact]
        public void AddIgnoresDuplicatesRegardlessOfCase()
        {
            ExtensionFilter filter = new ExtensionFilter();

            filter.Add(".txt");
            filter.Add(".TXT");

            Assert.Single(filter.Extensions);
            Assert.True(ExtensionFilter.Contains(filter.Extensions, ".Txt"));
        }

        [Theory]
        [InlineData("txt", ".txt")]
        [InlineData(".TXT", ".TXT")]
        [InlineData("  .md ", ".md")]
        [InlineData(".", null)]
        [InlineData("", null)]
        [InlineData("tar.gz", null)]
        [InlineData(".a b", null)]
        [InlineData("a*", null)]
        public void NormalizeAcceptsOnlySingleExtensions(string input, string? expected)
        {
            Assert.Equal(expected, ExtensionFilterViewModel.Normalize(input));
        }
    }
}
