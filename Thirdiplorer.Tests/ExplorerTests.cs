using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Shell;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels.Explorer;
using Xunit;

namespace Thirdiplorer.Tests
{
    public sealed class ShortcutNameTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose()
        {
            _temp.Dispose();
        }

        [Fact]
        public void ShortcutNamesFollowExplorerAndNeverOverwrite()
        {
            string target = _temp.CreateFile("report.txt");

            string first = ShortcutService.MakeShortcutPath(target);
            File.WriteAllText(first, "existing");
            string second = ShortcutService.MakeShortcutPath(target);

            Assert.Equal(_temp.Combine("report.txt - 바로 가기.lnk"), first);
            Assert.Equal(_temp.Combine("report.txt - 바로 가기 (2).lnk"), second);
        }

        [Fact]
        public void FolderShortcutSitsNextToTheFolder()
        {
            string folder = _temp.CreateDirectory("docs");

            Assert.Equal(_temp.Combine("docs - 바로 가기.lnk"), ShortcutService.MakeShortcutPath(folder + @"\"));
        }
    }

    public class TransferQueueTests
    {
        private static TransferEntry Entry(string name)
        {
            return new TransferEntry { Name = name, FullPath = @"C:\" + name };
        }

        [Fact]
        public void RemoveProcessedKeepsWhatTheUserChangedDuringTheRun()
        {
            TransferQueue queue = new TransferQueue();
            TransferEntry a = Entry("a"), b = Entry("b"), c = Entry("c");
            queue.Set(new[] { a, b, c });
            List<TransferEntry> pending = queue.Entries.ToList();

            // 도는 동안 사용자가 c를 빼고 d를 새로 담았다.
            queue.RemoveCommand.Execute(new List<object> { c });
            TransferEntry d = Entry("d");
            queue.Entries.Add(d);

            // a만 처리됐다(b, c는 실패).
            queue.RemoveProcessed(pending, new[] { b, c });

            Assert.Equal(new[] { b, d }, queue.Entries);
        }

        [Fact]
        public void ClearEmptiesTheQueue()
        {
            TransferQueue queue = new TransferQueue();
            queue.Set(new[] { Entry("a"), Entry("b") });

            queue.ClearCommand.Execute(null);

            Assert.Empty(queue.Entries);
        }
    }

    public sealed class FileListEntryDateTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose()
        {
            _temp.Dispose();
        }

        [Fact]
        public void DateShowsTheTimeToo()
        {
            string path = _temp.CreateFile("a.txt");
            File.SetLastWriteTime(path, new DateTime(2024, 1, 31, 14, 5, 0));

            Assert.Equal("2024-01-31 14:05", FileListEntry.FromFile(new FileInfo(path)).Date);
        }
    }
}
