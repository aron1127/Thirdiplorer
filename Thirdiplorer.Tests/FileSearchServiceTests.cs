using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Models;
using Thirdiplorer.Services.FileSystem;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.Tests.Support;
using Xunit;

namespace Thirdiplorer.Tests
{
    public sealed class FileSearchServiceTests : System.IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly AppSettings _settings = new AppSettings();

        public FileSearchServiceTests()
        {
            _temp.CreateFile("Report2024.txt");
            _temp.CreateFile("annual-report.pdf");
            _temp.CreateFile("notes.md");
            _temp.CreateFile(@"archive\report-old.txt");
        }

        public void Dispose()
        {
            _temp.Dispose();
        }

        [Fact]
        public async Task PrefixMatchIgnoresCase()
        {
            _settings.SearchMatch = SearchMatchMode.Prefix;
            _settings.IncludeSubfolders = false;

            Assert.Equal(new[] { "Report2024.txt" }, await Search("report"));
        }

        [Fact]
        public async Task ContainsMatchLooksAtTheFileNameOnly()
        {
            _settings.SearchMatch = SearchMatchMode.Contains;
            _settings.IncludeSubfolders = false;

            // 임시 폴더 경로에 들어 있는 "Tests" 같은 글자는 결과에 영향을 주지 않는다.
            Assert.Empty(await Search("Thirdiplorer"));
            Assert.Equal(new[] { "Report2024.txt", "annual-report.pdf" }, await Search("REPORT"));
        }

        [Fact]
        public async Task SubfoldersAreSearchedOnlyWhenEnabled()
        {
            _settings.SearchMatch = SearchMatchMode.Contains;

            _settings.IncludeSubfolders = false;
            Assert.DoesNotContain("report-old.txt", await Search("old"));

            _settings.IncludeSubfolders = true;
            Assert.Contains("report-old.txt", await Search("old"));
        }

        [Fact]
        public async Task HiddenFilesAreExcluded()
        {
            string hidden = _temp.CreateFile("report-hidden.txt");
            File.SetAttributes(hidden, FileAttributes.Hidden);
            _settings.SearchMatch = SearchMatchMode.Contains;

            Assert.DoesNotContain("report-hidden.txt", await Search("hidden"));
        }

        [Fact]
        public async Task WildcardCharactersAreComparedLiterally()
        {
            _settings.SearchMatch = SearchMatchMode.Prefix;

            Assert.Empty(await Search("*"));
            Assert.Empty(await Search("?otes"));
        }

        private async Task<string[]> Search(string keyword)
        {
            FileSearchService service = new FileSearchService(_settings);
            IReadOnlyList<FileListEntry> results = await service.SearchAsync(_temp.Path, keyword, CancellationToken.None);

            return results.Select(entry => entry.Name).OrderBy(name => name, System.StringComparer.Ordinal).ToArray();
        }
    }

    public sealed class SearchImprovementTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly AppSettings _settings = new AppSettings { SearchMatch = SearchMatchMode.Contains, IncludeSubfolders = true };

        public SearchImprovementTests()
        {
            _temp.CreateFile(@"projects\plan.txt");
            _temp.CreateFile(@"secret\plan-hidden-folder.txt");
            _temp.CreateFile("hidden-plan.txt");

            File.SetAttributes(_temp.Combine("secret"), FileAttributes.Directory | FileAttributes.Hidden);
            File.SetAttributes(_temp.Combine("hidden-plan.txt"), FileAttributes.Hidden);
        }

        public void Dispose()
        {
            _temp.Dispose();
        }

        private async Task<List<string>> Search(string keyword)
        {
            IReadOnlyList<FileListEntry> results = await new FileSearchService(_settings).SearchAsync(_temp.Path, keyword, CancellationToken.None);

            return results.Select(entry => entry.Name).OrderBy(name => name, StringComparer.Ordinal).ToList();
        }

        [Fact]
        public async Task FolderNamesMatchToo()
        {
            List<string> names = await Search("project");

            Assert.Equal(new[] { "projects" }, names);
        }

        [Fact]
        public async Task HiddenItemsFollowTheSettingAndHiddenFoldersAreNotEntered()
        {
            _settings.ShowHiddenFiles = false;
            Assert.Equal(new[] { "plan.txt" }, await Search("plan"));

            _settings.ShowHiddenFiles = true;
            Assert.Equal(new[] { "hidden-plan.txt", "plan-hidden-folder.txt", "plan.txt" }, await Search("plan"));
        }
    }

    public sealed class SearchFollowsListRulesTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly AppSettings _settings = new AppSettings { SearchMatch = SearchMatchMode.Contains, IncludeSubfolders = true };

        public SearchFollowsListRulesTests()
        {
            _temp.CreateFile("plan.txt");
            _temp.CreateFile("plan.jpg");
            _temp.CreateFile(@"plan-folder\plan-inner.txt");
        }

        public void Dispose()
        {
            _temp.Dispose();
        }

        private async Task<string[]> Search()
        {
            IReadOnlyList<FileListEntry> results = await new FileSearchService(_settings).SearchAsync(_temp.Path, "plan", CancellationToken.None);

            return results.Select(entry => entry.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        }

        [Fact]
        public async Task FoldersOnlyLeavesOutFiles()
        {
            _settings.ListVisibility = ListVisibility.FoldersOnly;

            Assert.Equal(new[] { "plan-folder" }, await Search());
        }

        [Fact]
        public async Task FilesOnlyStillLooksInsideFolders()
        {
            _settings.ListVisibility = ListVisibility.FilesOnly;

            Assert.Equal(new[] { "plan-inner.txt", "plan.jpg", "plan.txt" }, await Search());
        }

        [Fact]
        public async Task ExtensionFilterAppliesToFilesOnly()
        {
            _settings.ExtensionFilter.Add(".txt");

            Assert.Equal(new[] { "plan-folder", "plan-inner.txt", "plan.txt" }, await Search());
        }
    }
}
