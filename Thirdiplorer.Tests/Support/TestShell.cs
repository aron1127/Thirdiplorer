using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Data;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.FileSystem;
using Thirdiplorer.Services.Navigation;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.ViewModels;
using Thirdiplorer.ViewModels.Explorer;
using Thirdiplorer.ViewModels.Manager;
using Thirdiplorer.ViewModels.Sharing;

namespace Thirdiplorer.Tests.Support
{
    /// <summary>
    /// 창 없이 조립한 앱 한 벌. <c>ServiceRegistration</c>과 같은 모양이되, 사용자와 바깥 세계에 닿는 것
    /// (안내창 · FTP · 미리보기 · 클립보드 · 바로 가기 · 드라이브 감시 · 아이콘)만 가짜로 바꾼다.
    /// 파일 시스템 서비스와 이동은 진짜라서 임시 폴더에서 실제로 복사 · 이동 · 이름 변경이 일어난다.
    ///
    /// 파일 목록의 선택은 원래 ListView가 들고 있다. 여기서는 그 일을 흉내 내어, 목록이 갈아 끼워지면
    /// 선택을 비우고 ViewModel의 선택 요청을 그대로 따른다.
    ///
    /// <see cref="UiThread.Run"/> 안에서 만들고 쓴다.
    /// </summary>
    internal sealed class TestShell : IDisposable
    {
        public TestShell()
        {
            Temp = new TempDirectory();
            SettingsPath = Temp.Combine("settings", "settings.json");

            Settings = new AppSettings();
            Dialogs = new FakeDialogService();
            Navigation = new NavigationService();
            Shortcuts = new FakeShortcutService();
            Preview = new FakePreviewService();
            Clipboard = new FakeClipboardService();
            Ftp = new FakeFtpService();
            Drives = new FakeDriveMonitor();
            Watcher = new FakeDirectoryWatcher();
            DownloadsPath = Temp.Combine("Downloads");

            Status = new StatusViewModel();
            FileList = new FileListViewModel(new DirectoryListingService(Settings), new FileSearchService(Settings), new NullIconService(), Settings, Status);
            Commands = new FileCommandsViewModel(FileList, Status, Navigation, Dialogs, new FileOperationService(), Shortcuts, Preview, Clipboard, Settings);
            PathBar = new PathBarViewModel(Navigation, Dialogs, FileList);

            DirectoryTreeViewModel tree = new DirectoryTreeViewModel(
                Navigation, new FakeDirectoryTreeService(), Drives, Array.Empty<KeyValuePair<string, TreeNodeKind>>());

            Main = new MainViewModel(
                Navigation,
                new JsonSettingsStore(SettingsPath),
                Settings,
                Dialogs,
                Watcher,
                new WindowLayoutViewModel(),
                Status,
                FileList,
                Commands,
                PathBar,
                tree,
                new FavoriteTabsViewModel(Settings, Dialogs, Navigation),
                new SharingViewModel(Ftp, Dialogs, Settings, Navigation, FileList, Status),
                new ManagerToolsViewModel(Settings, FileList, DownloadsPath),
                new ThemeToolViewModel(),
                new ExtensionFilterViewModel(Settings, Dialogs, Navigation));

            // 실제 바탕화면 대신 임시 폴더 안의 자리를 쓴다(테스트가 만들지 않으면 없는 폴더다).
            Main.StartFallbackDirectory = Temp.Combine("Desktop");

            FileList.Entries.CollectionChanged += OnEntriesChanged;
            FileList.SelectionRequested += OnSelectionRequested;
        }

        public TempDirectory Temp { get; }

        /// <summary>설정 파일 경로. 임시 폴더 안이라 사용자의 실제 설정을 건드리지 않는다.</summary>
        public string SettingsPath { get; }

        public AppSettings Settings { get; }

        public FakeDialogService Dialogs { get; }

        public NavigationService Navigation { get; }

        public FakeShortcutService Shortcuts { get; }

        public FakePreviewService Preview { get; }

        public FakeClipboardService Clipboard { get; }

        public FakeFtpService Ftp { get; }

        public FakeDriveMonitor Drives { get; }

        public FakeDirectoryWatcher Watcher { get; }

        /// <summary>다운로드 폴더로 치는 경로(임시 폴더 안). 테스트가 만들어야 생긴다.</summary>
        public string DownloadsPath { get; }

        public StatusViewModel Status { get; }

        public FileListViewModel FileList { get; }

        public FileCommandsViewModel Commands { get; }

        public PathBarViewModel PathBar { get; }

        public MainViewModel Main { get; }

        /// <summary>ViewModel이 마지막으로 부탁한 선택. 부탁한 적이 없으면 null.</summary>
        public FileListSelectionRequest? LastSelectionRequest { get; private set; }

        /// <summary>지금 목록에 보이는 이름들. 화면에 보이는 순서(정렬된 순서)다.</summary>
        public IReadOnlyList<string> Names
        {
            get { return CollectionViewSource.GetDefaultView(FileList.Entries).Cast<FileListEntry>().Select(entry => entry.Name).ToList(); }
        }

        public void Dispose()
        {
            Temp.Dispose();
        }

        /// <summary>폴더를 열고 그 목록이 뜰 때까지 기다린다.</summary>
        public async Task OpenAsync(string directory)
        {
            Navigation.OpenDirectory(new DirectoryInfo(directory));

            await UiThread.WaitAsync(() => FileList.IsShowingDirectory(directory), "폴더 목록이 뜨기: " + directory);
        }

        /// <summary>복사 · 이동 · 삭제가 끝날 때까지 기다린다.</summary>
        public Task WaitIdleAsync()
        {
            return UiThread.WaitAsync(() => !Main.IsBusy, "작업이 끝나기");
        }

        /// <summary>그 이름의 항목이 목록에 나타날 때까지 기다린다(작업 뒤의 새로 고침).</summary>
        public Task WaitForNameAsync(string name)
        {
            return UiThread.WaitAsync(() => Names.Contains(name), "목록에 나타나기: " + name);
        }

        /// <summary>그 이름의 항목이 목록에서 사라질 때까지 기다린다.</summary>
        public Task WaitForNoNameAsync(string name)
        {
            return UiThread.WaitAsync(() => !Names.Contains(name), "목록에서 사라지기: " + name);
        }

        /// <summary>사용자가 목록에서 그 이름의 줄들을 고른 것처럼 한다.</summary>
        public void Select(params string[] names)
        {
            List<FileListEntry> selected = new List<FileListEntry>();

            foreach (string name in names)
            {
                selected.Add(FileList.Entries.Single(entry => entry.Name == name));
            }

            FileList.UpdateSelection(selected);
        }

        /// <summary>목록의 그 이름의 줄.</summary>
        public FileListEntry Entry(string name)
        {
            return FileList.Entries.Single(entry => entry.Name == name);
        }

        /// <summary>ListView는 목록이 갈아 끼워지면 선택을 비운다.</summary>
        private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            FileList.UpdateSelection(Array.Empty<FileListEntry>());
        }

        private void OnSelectionRequested(object? sender, FileListSelectionRequest request)
        {
            LastSelectionRequest = request;

            switch (request.Kind)
            {
                case FileListSelectionKind.SelectAll:
                    FileList.UpdateSelection(FileList.Entries.ToList());
                    break;

                case FileListSelectionKind.Clear:
                    FileList.UpdateSelection(Array.Empty<FileListEntry>());
                    break;

                case FileListSelectionKind.Paths:
                    FileList.UpdateSelection(FileList.Entries
                        .Where(entry => request.Paths.Any(path => PathNames.AreSame(path, entry.FullPath)))
                        .ToList());
                    break;
            }
        }
    }
}
