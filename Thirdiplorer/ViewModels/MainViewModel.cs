using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.ViewModels.Explorer;
using Thirdiplorer.ViewModels.Manager;
using Thirdiplorer.ViewModels.Sharing;

namespace Thirdiplorer.ViewModels
{
    /// <summary>
    /// 창 전체의 ViewModel. <c>MainWindow.DataContext</c>이고, 그 아래 UserControl들은
    /// DataContext 상속으로 같은 것을 받아 자기 부분(<see cref="FileList"/>, <see cref="Sharing"/> …)만 본다.
    ///
    /// 폴더 이동(<see cref="INavigationService.Navigated"/>)과 목록에 영향을 주는 설정 변경을 받아
    /// 목록 · 트리 · 경로란을 함께 맞추는 것, 설정을 파일에서 되돌리고 저장하는 것도 여기서 한다.
    /// </summary>
    public sealed partial class MainViewModel : ObservableObject
    {
        private readonly INavigationService _navigation;
        private readonly ISettingsStore _settingsStore;
        private readonly AppSettings _settings;
        private readonly IDialogService _dialogs;
        private readonly IDirectoryWatcher _watcher;

        /// <summary>설정 파일에 자기 몫을 싣고 내리는 ViewModel들. 되돌리는 순서이기도 하다.</summary>
        private readonly IReadOnlyList<ISettingsParticipant> _settingsParticipants;

        /// <summary>설정을 되돌리는 중인지. 그동안은 저장하지 않는다 — 반쯤 되돌린 상태가 파일을 덮어쓴다.</summary>
        private bool _restoring;

        /// <summary>지난번에 마지막으로 보던 폴더. 이번에 아무 폴더도 열지 않고 끄면 이 값을 그대로 다시 저장한다.</summary>
        private string _lastDirectory = string.Empty;

        public MainViewModel(
            INavigationService navigation,
            ISettingsStore settingsStore,
            AppSettings settings,
            IDialogService dialogs,
            IDirectoryWatcher watcher,
            WindowLayoutViewModel layout,
            StatusViewModel status,
            FileListViewModel fileList,
            FileCommandsViewModel commands,
            PathBarViewModel pathBar,
            DirectoryTreeViewModel tree,
            FavoriteTabsViewModel tabs,
            SharingViewModel sharing,
            ManagerToolsViewModel manager,
            ThemeToolViewModel themeTool,
            ExtensionFilterViewModel extensions)
        {
            _navigation = navigation;
            _settingsStore = settingsStore;
            _settings = settings;
            _dialogs = dialogs;
            _watcher = watcher;

            Layout = layout;
            Status = status;
            FileList = fileList;
            Commands = commands;
            PathBar = pathBar;
            Tree = tree;
            Tabs = tabs;
            Sharing = sharing;
            Manager = manager;
            ThemeTool = themeTool;
            Extensions = extensions;

            _settingsParticipants = new ISettingsParticipant[] { manager, tabs, extensions, themeTool, sharing, layout };

            // 화면 왼쪽부터의 순서다.
            TopButtons = new ToolbarButtonViewModel[]
            {
                new ToolbarButtonViewModel("Remove", commands.DeleteCommand, "선택한 항목을 휴지통으로 보내기 (Del) — 완전히 지우려면 Shift+Del"),
                new ToolbarButtonViewModel("Open", commands.OpenCommand, "선택한 항목 열기 (Enter)"),
                new ToolbarButtonViewModel("Copy", commands.StageCopyCommand, "선택한 항목을 복사 대기 목록에 담기 (Ctrl+C)"),
                new ToolbarButtonViewModel("New Folder", commands.CreateFolderCommand, "새 폴더 만들기 (Ctrl+Shift+N)"),
                new ToolbarButtonViewModel("Paste", commands.ExecuteCopyCommand, "복사 대기 목록을 이 폴더에 복사 (Ctrl+V)"),
                new ToolbarButtonViewModel("Move", commands.StageMoveCommand, "선택한 항목을 이동 대기 목록에 담기 (Ctrl+X)"),
                new ToolbarButtonViewModel("Move Here", commands.ExecuteMoveCommand, "이동 대기 목록을 이 폴더로 이동 (Ctrl+V)"),
                new ToolbarButtonViewModel("Rename", commands.RenameCommand, "이름 바꾸기 (F2)"),
                new ToolbarButtonViewModel("Select All", commands.SelectAllCommand, "모두 선택 (Ctrl+A)"),
                new ToolbarButtonViewModel("Deselect", commands.ClearSelectionCommand, "선택 해제"),
                new ToolbarButtonViewModel("Shortcut", commands.CreateShortcutCommand, "선택한 항목의 바로 가기 만들기"),
                new ToolbarButtonViewModel("Copy Path", commands.CopyPathCommand, "지금 폴더의 경로를 클립보드에 복사"),
            };

            // 모두 창과 수명이 같아 해제하지 않는다.
            navigation.Navigated += OnNavigated;
            settings.PropertyChanged += OnSettingsChanged;
            extensions.FilterChanged += (sender, e) => UpdateFilterSummary();
            commands.PropertyChanged += OnWorkStateChanged;
            sharing.PropertyChanged += OnWorkStateChanged;
            watcher.Changed += OnDirectoryChangedOutside;

            // 즐겨찾기는 사용자가 손수 모은 것이라 바뀔 때마다 저장한다(강제 종료로 잃지 않게).
            tabs.Tabs.CollectionChanged += (sender, e) => SaveSettings();
        }

        /// <summary>폴더 밖에서 시작할 때 여는 폴더(바탕화면). 테스트가 실제 사용자 폴더 대신 넣는다.</summary>
        internal string StartFallbackDirectory { get; set; } = KnownFolders.Desktop;

        /// <summary>창 제목(작업 표시줄 · Alt+Tab에 보인다). 지금 폴더의 이름을 앞에 둔다.</summary>
        [ObservableProperty]
        private string _windowTitle = AppName;

        private const string AppName = "Thirdiplorer";

        /// <summary>지금 보고 있는 화면. XAML이 이 값을 보고 각 패널을 보이거나 숨긴다.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsFileScreen))]
        private ShellScreen _screen = ShellScreen.Explorer;

        /// <summary>
        /// 파일 목록을 보고 있는 화면(Explorer · Sharing)인지. 아니면(Manager) 툴바 · 경로란 · 검색칸 · TabBar를 막는다 —
        /// 그대로 두면 보이지 않는 목록의 선택을 대상으로 삭제 · 붙여넣기가 돈다.
        /// </summary>
        public bool IsFileScreen
        {
            get { return Screen != ShellScreen.Manager; }
        }

        /// <summary>목록에서 항목을 빼고 있는 Manager 설정(예: "필터: .txt .jpg · 폴더만"). 없으면 빈 문자열이다.</summary>
        [ObservableProperty]
        private string _filterSummary = string.Empty;

        /// <summary>복사 · 이동 또는 FTP 조작이 돌고 있는지. 창을 닫을 때 확인하고, 닫기를 미뤘으면 이것이 false가 될 때 닫는다.</summary>
        public bool IsBusy
        {
            get { return Commands.IsBusy || Sharing.IsBusy; }
        }

        /// <summary>표시줄의 "취소" 버튼을 보일지. 복사 · 이동 또는 FTP 올리기 · 내려받기 중이다.</summary>
        public bool CanCancel
        {
            get { return Commands.CanCancel || Sharing.CanCancel; }
        }

        /// <summary>상단 단축 버튼. ItemsControl이 이 목록을 그린다.</summary>
        public IReadOnlyList<ToolbarButtonViewModel> TopButtons { get; }

        /// <summary>창의 위치 · 크기 · 열 너비. 본 창과 파일 목록이 읽고 쓴다.</summary>
        public WindowLayoutViewModel Layout { get; }

        /// <summary>창 아래 표시줄의 문구(항목 수 · 진행 · 알림).</summary>
        public StatusViewModel Status { get; }

        public FileListViewModel FileList { get; }

        /// <summary>파일 목록에 대한 조작(단축 버튼 · 단축키 · 컨텍스트 메뉴)과 복사·이동 대기 목록.</summary>
        public FileCommandsViewModel Commands { get; }

        public PathBarViewModel PathBar { get; }

        public DirectoryTreeViewModel Tree { get; }

        public FavoriteTabsViewModel Tabs { get; }

        public SharingViewModel Sharing { get; }

        public ManagerToolsViewModel Manager { get; }

        public ThemeToolViewModel ThemeTool { get; }

        public ExtensionFilterViewModel Extensions { get; }

        [RelayCommand]
        private void ShowExplorer()
        {
            Screen = ShellScreen.Explorer;
        }

        [RelayCommand]
        private void ShowManager()
        {
            Screen = ShellScreen.Manager;
        }

        [RelayCommand]
        private void ShowSharing()
        {
            Screen = ShellScreen.Sharing;
        }

        /// <summary>표시줄 "취소" · Esc. 돌고 있는 복사 · 이동과 FTP 전송을 모두 멈춘다 — 버튼이 하나라 어느 쪽인지 고르게 하지 않는다.</summary>
        [RelayCommand]
        private void CancelOperation()
        {
            Commands.CancelOperationCommand.Execute(null);
            Sharing.CancelOperation();
        }

        /// <summary>
        /// 창을 닫으려 할 때. 작업 중이면 물어서, 멈추기로 하면 모두 취소를 걸고 끝날 때까지 기다리라고 답한다 —
        /// 쓰던 파일(로컬 · 서버)이 중간에 끊기지 않게 한다.
        /// </summary>
        public ExitDecision ConfirmExit()
        {
            if (!IsBusy)
                return ExitDecision.CloseNow;

            if (!_dialogs.Confirm("작업이 진행 중입니다. 작업을 멈추고 종료하시겠습니까?"))
                return ExitDecision.Stay;

            Commands.CancelOperationCommand.Execute(null);
            Sharing.StopForExit();

            return ExitDecision.CloseWhenIdle;
        }

        /// <summary>
        /// Manager를 떠날 때 설정을 저장한다. 종료할 때만 저장하면 강제 종료 · 오류로 꺼졌을 때 방금 바꾼 설정을 잃는다.
        /// </summary>
        partial void OnScreenChanged(ShellScreen oldValue, ShellScreen newValue)
        {
            if (oldValue == ShellScreen.Manager)
                SaveSettings();
        }

        /// <summary>저장된 설정(도구 · 즐겨찾기 · 확장자 · 배경 · 창 배치)을 되돌린다. 창을 띄우기 전에 한 번 부른다.</summary>
        public void RestoreSettings()
        {
            SettingsData data = _settingsStore.Load();

            _restoring = true;

            try
            {
                foreach (ISettingsParticipant participant in _settingsParticipants)
                {
                    participant.Restore(data);
                }
            }
            finally
            {
                _restoring = false;
            }

            _lastDirectory = data.LastDirectory;
        }

        /// <summary>지금 설정을 저장한다. 앱이 끝날 때, Manager를 떠날 때, 즐겨찾기가 바뀔 때 부른다.</summary>
        public void SaveSettings()
        {
            if (_restoring)
                return;

            SettingsData data = new SettingsData();

            foreach (ISettingsParticipant participant in _settingsParticipants)
            {
                participant.Capture(data);
            }

            data.LastDirectory = _navigation.CurrentDirectory?.FullName ?? _lastDirectory;

            _settingsStore.Save(data);
        }

        /// <summary>
        /// 시작할 때 마지막으로 보던 폴더를 연다. 그 폴더가 없어졌으면 바탕화면을 연다 — 빈 화면으로 시작하지 않는다.
        ///
        /// 폴더가 있는지는 스레드 풀에서 확인한다. 끊긴 네트워크 경로는 답이 오는 데 수십 초가 걸리는데,
        /// 그동안 창이 멈추면 안 된다. 기다리는 사이 사용자가 이미 다른 폴더를 열었으면 건드리지 않는다.
        /// 창을 띄운 뒤에 부르고 기다리지 않으므로 예외는 안에서 모두 잡는다.
        /// </summary>
        public async Task OpenStartDirectoryAsync()
        {
            try
            {
                string last = _lastDirectory;
                string fallback = StartFallbackDirectory;

                string? start = await Task.Run(() => FirstExistingDirectory(last, fallback));

                if (start != null && _navigation.CurrentDirectory == null)
                    _navigation.OpenDirectory(new DirectoryInfo(start));
            }
            catch (Exception ex)
            {
                AppLog.Error(ex);
            }
        }

        /// <summary>후보 가운데 실제로 있는 첫 폴더. 없으면 null.</summary>
        private static string? FirstExistingDirectory(params string[] candidates)
        {
            foreach (string candidate in candidates)
            {
                if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
                    return candidate;
            }

            return null;
        }

        private void OnNavigated(object? sender, NavigatedEventArgs e)
        {
            DirectoryInfo directory = e.Directory;

            PathBar.Path = directory.FullName;
            WindowTitle = DescribeWindowTitle(directory);

            // 폴더마다 다른 정렬(다운로드 폴더는 최신순)은 그 폴더의 목록이 뜰 때 함께 적용된다.
            Manager.UseSortFor(directory);

            // 방금 읽는 상태를 기준으로 삼아, 그 뒤 바깥에서 바뀌는 것만 알림받는다.
            _watcher.Watch(directory.FullName);

            if (e.IsRefresh)
            {
                FileList.Reload(directory);
            }
            else
            {
                FileList.ShowDirectory(directory);
            }

            // 조상 폴더를 읽어 가며 내려가므로 기다리지 않는다. 예외는 안에서 모두 잡는다.
            _ = Tree.RevealAsync(directory);
        }

        private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(AppSettings.ShowHiddenFiles):
                    Tree.ReloadChildren();
                    _navigation.Refresh();
                    break;

                case nameof(AppSettings.ListVisibility):
                    UpdateFilterSummary();
                    _navigation.Refresh();
                    break;

                // 폴더 목록에는 영향이 없고, 검색 결과를 보고 있을 때만 새 조건으로 다시 찾는다.
                case nameof(AppSettings.SearchMatch):
                case nameof(AppSettings.IncludeSubfolders):
                    if (FileList.IsShowingSearch)
                        _navigation.Refresh();
                    break;
            }
        }

        /// <summary>
        /// 지금 폴더가 바깥에서(다른 프로그램 · Windows 탐색기) 바뀌었다. 목록을 다시 읽는다 —
        /// 새로 고침은 고른 항목과 스크롤 위치를 지키므로 보던 화면이 튀지 않는다.
        ///
        /// 복사 · 이동 · FTP 전송 중에는 하지 않는다(끝나면 그쪽이 다시 읽는다). 검색 결과나 여러 폴더를 합친 목록을
        /// 보고 있을 때도 하지 않는다 — 새로 고침이 검색을 처음부터 다시 돌린다.
        /// </summary>
        private void OnDirectoryChangedOutside(object? sender, EventArgs e)
        {
            DirectoryInfo? current = _navigation.CurrentDirectory;

            if (current == null || IsBusy || !FileList.IsShowingDirectory(current.FullName))
                return;

            _navigation.Refresh();
        }

        /// <summary>"폴더 이름 - Thirdiplorer". 드라이브 루트처럼 이름이 없으면 경로를 쓴다.</summary>
        internal static string DescribeWindowTitle(DirectoryInfo directory)
        {
            string name = string.IsNullOrEmpty(directory.Name) ? directory.FullName : directory.Name;

            return name + " - " + AppName;
        }

        /// <summary>두 작업 쪽의 상태가 바뀌면 합친 값(<see cref="IsBusy"/> · <see cref="CanCancel"/>)도 바뀌었다고 알린다.</summary>
        private void OnWorkStateChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(IsBusy))
            {
                OnPropertyChanged(nameof(IsBusy));
            }
            else if (e.PropertyName == nameof(CanCancel))
            {
                OnPropertyChanged(nameof(CanCancel));
            }
        }

        private void UpdateFilterSummary()
        {
            FilterSummary = DescribeFilters(_settings);
        }

        /// <summary>목록에서 항목을 빼는 설정을 한 줄로 쓴다. 확장자 필터와 폴더/파일 표시만 해당한다.</summary>
        internal static string DescribeFilters(AppSettings settings)
        {
            List<string> parts = new List<string>();

            if (settings.ExtensionFilter.IsActive)
                parts.Add(string.Join(" ", settings.ExtensionFilter.Extensions));

            if (settings.ListVisibility == ListVisibility.FoldersOnly)
            {
                parts.Add("폴더만");
            }
            else if (settings.ListVisibility == ListVisibility.FilesOnly)
            {
                parts.Add("파일만");
            }

            return parts.Count == 0 ? string.Empty : "필터: " + string.Join(" · ", parts);
        }
    }
}
