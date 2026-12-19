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
    public sealed class DirectoryTreeServiceTests : System.IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly AppSettings _settings = new AppSettings();

        public void Dispose()
        {
            _temp.Dispose();
        }

        private Task<IReadOnlyList<DirectoryTreeEntry>> ListAsync(string path)
        {
            return new DirectoryTreeService(_settings).ListSubfoldersAsync(new DirectoryInfo(path), CancellationToken.None);
        }

        private string CreateHiddenDirectory(string relativePath)
        {
            string path = _temp.CreateDirectory(relativePath);
            File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden);

            return path;
        }

        [Fact]
        public async Task FoldersComeInNaturalOrderWithoutFiles()
        {
            _temp.CreateDirectory("file10");
            _temp.CreateDirectory("File2");
            _temp.CreateDirectory("file1");
            _temp.CreateFile("file3.txt");

            IReadOnlyList<DirectoryTreeEntry> entries = await ListAsync(_temp.Path);

            Assert.Equal(new[] { "file1", "File2", "file10" }, entries.Select(entry => entry.Directory.Name));
        }

        [Fact]
        public async Task HiddenFoldersFollowTheSetting()
        {
            _temp.CreateDirectory("shown");
            CreateHiddenDirectory("secret");

            IReadOnlyList<DirectoryTreeEntry> hiddenOff = await ListAsync(_temp.Path);
            _settings.ShowHiddenFiles = true;
            IReadOnlyList<DirectoryTreeEntry> hiddenOn = await ListAsync(_temp.Path);

            Assert.Equal(new[] { "shown" }, hiddenOff.Select(entry => entry.Directory.Name));
            Assert.Equal(new[] { "secret", "shown" }, hiddenOn.Select(entry => entry.Directory.Name));
        }

        [Fact]
        public async Task HasChildrenIgnoresFilesAndHiddenFolders()
        {
            _temp.CreateDirectory(@"withChild\inner");
            _temp.CreateFile(@"withFileOnly\a.txt");
            _temp.CreateDirectory("withHiddenOnly");
            CreateHiddenDirectory(@"withHiddenOnly\secret");

            Dictionary<string, bool> hasChildren = (await ListAsync(_temp.Path)).ToDictionary(entry => entry.Directory.Name, entry => entry.HasChildren);

            Assert.True(hasChildren["withChild"]);
            Assert.False(hasChildren["withFileOnly"]);
            Assert.False(hasChildren["withHiddenOnly"]);
        }

        [Fact]
        public async Task MissingFolderThrows()
        {
            await Assert.ThrowsAsync<DirectoryNotFoundException>(() => ListAsync(_temp.Combine("missing")));
        }
    }
}
