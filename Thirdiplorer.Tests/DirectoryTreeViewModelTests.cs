using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels.Explorer;
using Xunit;

namespace Thirdiplorer.Tests
{
    public sealed class DirectoryTreeViewModelTests : System.IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();
        private readonly FakeDirectoryTreeService _service = new FakeDirectoryTreeService();
        private readonly FakeDriveMonitor _drives = new FakeDriveMonitor();
        private readonly FakeNavigationService _navigation = new FakeNavigationService();

        public void Dispose()
        {
            _temp.Dispose();
        }

        /// <summary>임시 폴더 하나를 바탕화면 루트로 둔 트리.</summary>
        private DirectoryTreeViewModel CreateTree(params KeyValuePair<string, TreeNodeKind>[] roots)
        {
            if (roots.Length == 0)
                roots = new[] { new KeyValuePair<string, TreeNodeKind>(_temp.Path, TreeNodeKind.Desktop) };

            return new DirectoryTreeViewModel(_navigation, _service, _drives, roots);
        }

        private string P(params string[] parts)
        {
            return _temp.Combine(parts);
        }

        private static DirectoryNodeViewModel Child(DirectoryNodeViewModel node, string name)
        {
            return node.Items.Single(child => child.Header == name);
        }

        [Fact]
        public async Task RevealExpandsAncestorsAndSelectsTheTarget()
        {
            _service.SetChildren(P(), "a");
            _service.SetChildren(P("a"), "b");
            DirectoryTreeViewModel tree = CreateTree();

            await tree.RevealAsync(new DirectoryInfo(P("a", "b")));

            DirectoryNodeViewModel root = tree.Roots.Single();
            DirectoryNodeViewModel a = Child(root, "a");
            DirectoryNodeViewModel b = Child(a, "b");
            Assert.True(root.IsExpanded);
            Assert.True(a.IsExpanded);
            Assert.True(b.IsSelected);
            Assert.False(b.IsExpanded);
        }

        [Fact]
        public async Task RevealDoesNotNavigateAgain()
        {
            _service.SetChildren(P(), "a");
            DirectoryTreeViewModel tree = CreateTree();

            await tree.RevealAsync(new DirectoryInfo(P("a")));

            Assert.Empty(_navigation.Opened);
        }

        [Fact]
        public void SelectingANodeOpensItsFolder()
        {
            _service.SetChildren(P(), "a");
            DirectoryTreeViewModel tree = CreateTree();

            Child(tree.Roots.Single(), "a").IsSelected = true;

            Assert.Equal(new[] { P("a") }, _navigation.Opened);
        }

        [Fact]
        public async Task RevealRaisesRevealRequestedWithTheTarget()
        {
            _service.SetChildren(P(), "a");
            DirectoryTreeViewModel tree = CreateTree();
            DirectoryNodeViewModel? revealed = null;
            tree.RevealRequested += (sender, node) => revealed = node;

            await tree.RevealAsync(new DirectoryInfo(P("a")));

            Assert.Same(Child(tree.Roots.Single(), "a"), revealed);
        }

        [Fact]
        public async Task RevealPrefersTheLongestMatchingRoot()
        {
            string desktop = _temp.CreateDirectory("desk");
            _service.SetChildren(P(), "desk");
            _service.SetChildren(desktop, "x");
            DirectoryTreeViewModel tree = CreateTree(
                new KeyValuePair<string, TreeNodeKind>(desktop, TreeNodeKind.Desktop),
                new KeyValuePair<string, TreeNodeKind>(_temp.Path, TreeNodeKind.Downloads));

            await tree.RevealAsync(new DirectoryInfo(Path.Combine(desktop, "x")));

            DirectoryNodeViewModel desktopRoot = tree.Roots[0];
            DirectoryNodeViewModel downloadsRoot = tree.Roots[1];
            Assert.True(Child(desktopRoot, "x").IsSelected);
            Assert.False(downloadsRoot.IsExpanded);
        }

        [Fact]
        public async Task RevealFindsAFolderCreatedAfterItsParentWasRead()
        {
            _service.SetChildren(P(), "a");
            DirectoryTreeViewModel tree = CreateTree();

            // 루트의 자식을 읽은 뒤 바깥에서 폴더가 생겼다.
            _service.SetChildren(P(), "a", "late");
            await tree.RevealAsync(new DirectoryInfo(P("late")));

            Assert.True(Child(tree.Roots.Single(), "late").IsSelected);
        }

        [Fact]
        public async Task RevealOfAPathOutsideTheTreeClearsTheSelection()
        {
            _service.SetChildren(P(), "a");
            DirectoryTreeViewModel tree = CreateTree();
            await tree.RevealAsync(new DirectoryInfo(P("a")));

            await tree.RevealAsync(new DirectoryInfo(P("missing")));

            Assert.False(Child(tree.Roots.Single(), "a").IsSelected);
        }

        [Fact]
        public async Task RefreshKeepsExistingNodesAndTheirExpandedState()
        {
            _service.SetChildren(P(), "a");
            _service.SetChildren(P("a"), "b");
            DirectoryTreeViewModel tree = CreateTree();
            await tree.RevealAsync(new DirectoryInfo(P("a", "b")));
            DirectoryNodeViewModel root = tree.Roots.Single();
            DirectoryNodeViewModel a = Child(root, "a");

            _service.SetChildren(P(), "a", "c");
            await tree.RefreshNodeCommand.ExecuteAsync(root);

            Assert.Equal(new[] { "a", "c" }, root.Items.Select(child => child.Header));
            Assert.Same(a, root.Items[0]);
            Assert.True(a.IsExpanded);
        }

        [Fact]
        public async Task RevealRereadsTheTargetSoNewFoldersAppear()
        {
            _service.SetChildren(P(), "a");
            DirectoryTreeViewModel tree = CreateTree();
            DirectoryNodeViewModel root = tree.Roots.Single();

            _service.SetChildren(P(), "a", "new");
            await tree.RevealAsync(new DirectoryInfo(P()));

            Assert.Equal(new[] { "a", "new" }, root.Items.Select(child => child.Header));
        }

        [Fact]
        public async Task RemovedFolderDropsItsSelectionSoTheNextRevealWorks()
        {
            _service.SetChildren(P(), "a", "c");
            DirectoryTreeViewModel tree = CreateTree();
            await tree.RevealAsync(new DirectoryInfo(P("a")));
            DirectoryNodeViewModel root = tree.Roots.Single();

            _service.SetChildren(P(), "c");
            await tree.RefreshNodeCommand.ExecuteAsync(root);
            await tree.RevealAsync(new DirectoryInfo(P("c")));

            Assert.True(Child(root, "c").IsSelected);
            Assert.Single(root.Items);
        }

        [Fact]
        public async Task HasChildrenFollowsWhatWasRead()
        {
            _service.SetChildren(P(), "empty", "full");
            _service.SetChildren(P("full"), "inner");
            DirectoryTreeViewModel tree = CreateTree();
            DirectoryNodeViewModel root = tree.Roots.Single();

            Assert.False(Child(root, "empty").HasChildren);
            Assert.True(Child(root, "full").HasChildren);

            _service.SetChildren(P());
            await tree.RefreshNodeCommand.ExecuteAsync(root);

            Assert.False(root.HasChildren);
        }

        [Fact]
        public void DriveRootsFollowTheMonitorInNameOrderAfterSpecialRoots()
        {
            _drives.ReadyDrives = new[] { @"X:\" };
            DirectoryTreeViewModel tree = CreateTree();

            _drives.Change(@"W:\", @"X:\");

            Assert.Equal(new[] { "Desktop", @"W:\", @"X:\" }, tree.Roots.Select(root => root.Header));
            Assert.Equal(TreeNodeKind.Drive, tree.Roots[1].Kind);

            _drives.Change(@"W:\");

            Assert.Equal(new[] { "Desktop", @"W:\" }, tree.Roots.Select(root => root.Header));
        }

        [Fact]
        public void MissingSpecialRootIsNotAdded()
        {
            DirectoryTreeViewModel tree = CreateTree(new KeyValuePair<string, TreeNodeKind>(P("nowhere"), TreeNodeKind.Downloads));

            Assert.Empty(tree.Roots);
        }
    }
}
