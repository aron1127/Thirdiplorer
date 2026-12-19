using System.Collections.Generic;
using System.IO;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.Navigation;
using Thirdiplorer.Tests.Support;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class NavigationHistoryTests
    {
        [Fact]
        public void EmptyHistoryHasNoCurrentAndCannotMove()
        {
            NavigationHistory history = new NavigationHistory();

            Assert.Null(history.Current);
            Assert.Null(history.Back());
            Assert.Null(history.Forward());
        }

        [Fact]
        public void BackAndForwardWalkTheSavedPath()
        {
            NavigationHistory history = new NavigationHistory();
            history.Save(new DirectoryInfo(@"C:\a"));
            history.Save(new DirectoryInfo(@"C:\b"));

            Assert.Equal(@"C:\a", history.Back()!.FullName);
            Assert.Equal(@"C:\b", history.Forward()!.FullName);
            Assert.False(history.CanGoForward);
        }

        [Fact]
        public void SavingAfterGoingBackDropsTheForwardEntries()
        {
            NavigationHistory history = new NavigationHistory();
            history.Save(new DirectoryInfo(@"C:\a"));
            history.Save(new DirectoryInfo(@"C:\b"));
            history.Back();

            history.Save(new DirectoryInfo(@"C:\c"));

            Assert.Equal(@"C:\c", history.Current!.FullName);
            Assert.False(history.CanGoForward);
            Assert.Equal(@"C:\a", history.Back()!.FullName);
        }
    }

    public class NavigationServiceTests
    {
        [Fact]
        public void OpenDirectoryRaisesNavigatedWithTheNewCurrent()
        {
            NavigationService navigation = new NavigationService();
            List<string> raised = new List<string>();
            navigation.Navigated += (sender, e) => raised.Add(e.Directory.FullName);

            navigation.OpenDirectory(new DirectoryInfo(@"C:\a"));

            Assert.Equal(new[] { @"C:\a" }, raised);
            Assert.Equal(@"C:\a", navigation.CurrentDirectory!.FullName);
        }

        [Fact]
        public void GoUpOpensTheParentFolder()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                NavigationService navigation = new NavigationService();
                navigation.OpenDirectory(new DirectoryInfo(temp.CreateDirectory("child")));

                navigation.GoUp();

                Assert.Equal(temp.Path, navigation.CurrentDirectory!.FullName);
            }
        }

        [Fact]
        public void GoUpAtDriveRootDoesNothing()
        {
            NavigationService navigation = new NavigationService();
            navigation.OpenDirectory(new DirectoryInfo(@"C:\"));
            int raised = 0;
            navigation.Navigated += (sender, e) => raised++;

            navigation.GoUp();

            Assert.Equal(0, raised);
            Assert.Equal(@"C:\", navigation.CurrentDirectory!.FullName);
        }

        [Fact]
        public void RefreshBeforeOpeningAnythingDoesNothing()
        {
            NavigationService navigation = new NavigationService();
            int raised = 0;
            navigation.Navigated += (sender, e) => raised++;

            navigation.Refresh();

            Assert.Equal(0, raised);
        }

        [Fact]
        public void ReopeningTheCurrentFolderIsNotRecordedTwice()
        {
            NavigationService navigation = new NavigationService();
            navigation.OpenDirectory(new DirectoryInfo(@"C:\a"));
            navigation.OpenDirectory(new DirectoryInfo(@"C:\b"));
            List<bool> refreshes = new List<bool>();
            navigation.Navigated += (sender, e) => refreshes.Add(e.IsRefresh);

            navigation.OpenDirectory(new DirectoryInfo(@"C:\B\"));
            navigation.Back();

            Assert.Equal(new[] { false, false }, refreshes);
            Assert.Equal(@"C:\a", navigation.CurrentDirectory!.FullName);
        }

        [Fact]
        public void RefreshIsMarkedAsRefresh()
        {
            NavigationService navigation = new NavigationService();
            navigation.OpenDirectory(new DirectoryInfo(@"C:\a"));
            NavigatedEventArgs? raised = null;
            navigation.Navigated += (sender, e) => raised = e;

            navigation.Refresh();

            Assert.NotNull(raised);
            Assert.True(raised!.IsRefresh);
            Assert.Equal(@"C:\a", raised.Directory.FullName);
        }

        [Fact]
        public void CanGoBackAndForwardFollowTheHistory()
        {
            NavigationService navigation = new NavigationService();
            navigation.OpenDirectory(new DirectoryInfo(@"C:\a"));

            Assert.False(navigation.CanGoBack);

            navigation.OpenDirectory(new DirectoryInfo(@"C:\b"));
            Assert.True(navigation.CanGoBack);
            Assert.False(navigation.CanGoForward);

            navigation.Back();
            Assert.False(navigation.CanGoBack);
            Assert.True(navigation.CanGoForward);
        }
    }
}
