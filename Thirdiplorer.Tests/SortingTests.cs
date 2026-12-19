using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels;
using Thirdiplorer.ViewModels.Explorer;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class NaturalStringComparerTests
    {
        [Theory]
        [InlineData("file2", "file10")]
        [InlineData("a", "B")]
        [InlineData("photo 9.jpg", "photo 10.jpg")]
        public void ComparesNumbersByValueAndIgnoresCase(string smaller, string larger)
        {
            Assert.True(NaturalStringComparer.Instance.Compare(smaller, larger) < 0);
            Assert.True(NaturalStringComparer.Instance.Compare(larger, smaller) > 0);
        }

        [Fact]
        public void SameTextDifferingOnlyInCaseIsEqual()
        {
            Assert.Equal(0, NaturalStringComparer.Instance.Compare("Readme", "README"));
        }
    }

    public sealed class EntryRowComparerTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose()
        {
            _temp.Dispose();
        }

        private FileListEntry File(string name, int size, int day)
        {
            string path = _temp.CreateFile(name, new string('x', size));
            System.IO.File.SetLastWriteTime(path, new DateTime(2024, 1, day));

            return FileListEntry.FromFile(new FileInfo(path));
        }

        private FileListEntry Folder(string name, int day)
        {
            string path = _temp.CreateDirectory(name);
            Directory.SetLastWriteTime(path, new DateTime(2024, 1, day));

            return FileListEntry.FromDirectory(new DirectoryInfo(path));
        }

        private static IEnumerable<string> Sort(IEnumerable<FileListEntry> entries, SortField field, bool ascending)
        {
            List<FileListEntry> list = entries.ToList();
            list.Sort(new EntryRowComparer(field, ascending));

            return list.Select(entry => entry.Name);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void FoldersComeFirstInBothDirections(bool ascending)
        {
            FileListEntry[] entries = { File("a.txt", 1, 1), Folder("z", 1), File("b.txt", 1, 1), Folder("y", 1) };

            List<string> names = Sort(entries, SortField.Name, ascending).ToList();

            Assert.Equal(new[] { "y", "z" }, names.Take(2).OrderBy(name => name));
            Assert.Equal(new[] { "a.txt", "b.txt" }, names.Skip(2).OrderBy(name => name));
        }

        [Fact]
        public void NameUsesNaturalOrder()
        {
            FileListEntry[] entries = { File("file10.txt", 1, 1), File("file2.txt", 1, 1), File("file1.txt", 1, 1) };

            Assert.Equal(new[] { "file1.txt", "file2.txt", "file10.txt" }, Sort(entries, SortField.Name, true));
            Assert.Equal(new[] { "file10.txt", "file2.txt", "file1.txt" }, Sort(entries, SortField.Name, false));
        }

        [Fact]
        public void SizeComparesBytesAndBreaksTiesByName()
        {
            FileListEntry[] entries = { File("big.txt", 300, 1), File("b-small.txt", 10, 1), File("a-small.txt", 10, 1) };

            Assert.Equal(new[] { "a-small.txt", "b-small.txt", "big.txt" }, Sort(entries, SortField.Size, true));
            Assert.Equal(new[] { "big.txt", "a-small.txt", "b-small.txt" }, Sort(entries, SortField.Size, false));
        }

        [Fact]
        public void ModifiedSortsFoldersAmongThemselvesToo()
        {
            FileListEntry[] entries = { Folder("new", 20), Folder("old", 2), File("mid.txt", 1, 10) };

            Assert.Equal(new[] { "old", "new", "mid.txt" }, Sort(entries, SortField.Modified, true));
            Assert.Equal(new[] { "new", "old", "mid.txt" }, Sort(entries, SortField.Modified, false));
        }

        [Fact]
        public void KindGroupsByExtensionThenName()
        {
            FileListEntry[] entries = { File("b.txt", 1, 1), File("a.zip", 1, 1), File("a.txt", 1, 1), Folder("dir", 1) };

            Assert.Equal(new[] { "dir", "a.txt", "b.txt", "a.zip" }, Sort(entries, SortField.Kind, true));
        }
    }

    public class RangeObservableCollectionTests
    {
        [Fact]
        public void ReplaceAllRaisesASingleReset()
        {
            RangeObservableCollection<int> collection = new RangeObservableCollection<int> { 1, 2 };
            List<System.Collections.Specialized.NotifyCollectionChangedAction> raised = new List<System.Collections.Specialized.NotifyCollectionChangedAction>();
            collection.CollectionChanged += (sender, e) => raised.Add(e.Action);

            collection.ReplaceAll(new[] { 3, 4, 5 });

            Assert.Equal(new[] { System.Collections.Specialized.NotifyCollectionChangedAction.Reset }, raised);
            Assert.Equal(new[] { 3, 4, 5 }, collection);
        }
    }

    public sealed class SelectionSummaryTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose()
        {
            _temp.Dispose();
        }

        [Fact]
        public void NothingSelectedGivesEmptyText()
        {
            Assert.Equal(string.Empty, FileListViewModel.DescribeSelection(Array.Empty<FileListEntry>()));
        }

        [Fact]
        public void FilesAddTheirTotalSize()
        {
            FileListEntry[] selected =
            {
                FileListEntry.FromFile(new FileInfo(_temp.CreateFile("a.bin", new string('x', 1024)))),
                FileListEntry.FromFile(new FileInfo(_temp.CreateFile("b.bin", new string('x', 512)))),
                FileListEntry.FromDirectory(new DirectoryInfo(_temp.CreateDirectory("folder")))
            };

            Assert.Equal("3 Selected · 1.5KB", FileListViewModel.DescribeSelection(selected));
        }

        [Fact]
        public void FoldersOnlyShowJustTheCount()
        {
            FileListEntry[] selected = { FileListEntry.FromDirectory(new DirectoryInfo(_temp.CreateDirectory("folder"))) };

            Assert.Equal("1 Selected", FileListViewModel.DescribeSelection(selected));
        }
    }
}
