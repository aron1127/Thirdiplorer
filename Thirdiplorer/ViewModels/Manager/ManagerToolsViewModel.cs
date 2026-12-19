using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.ViewModels.Explorer;

namespace Thirdiplorer.ViewModels.Manager
{
    /// <summary>
    /// Manager 화면의 도구 패널(목록 정렬 · 표시, 검색, 잠금).
    /// 버튼 하나하나를 작은 ViewModel(<see cref="SortOptionViewModel"/> · <see cref="ChoiceOptionViewModel{T}"/> ·
    /// <see cref="ToggleOptionViewModel"/>)로 두고 XAML은 그 목록을 같은 모양으로 그리기만 한다.
    /// 값은 모두 <see cref="AppSettings"/>에 있고, 목록을 다시 읽어야 하는 변경은 <see cref="MainViewModel"/>이 받아 처리한다.
    /// </summary>
    public sealed partial class ManagerToolsViewModel : ObservableObject, ISettingsParticipant
    {
        private readonly FileListViewModel _fileList;

        /// <summary>일반 폴더의 정렬. 처음에는 Windows 탐색기처럼 이름순이다.</summary>
        private readonly SortState _generalSort = new SortState(SortField.Name, true);

        /// <summary>다운로드 폴더의 정렬. 방금 받은 파일이 맨 위에 오도록 처음에는 최신 날짜순이다.</summary>
        private readonly SortState _downloadsSort = new SortState(SortField.Modified, false);

        /// <summary>다운로드 폴더의 경로. 알 수 없으면 null이고, 그때는 모든 폴더가 일반 정렬을 쓴다.</summary>
        private readonly string? _downloadsPath;

        /// <summary>지금 열려 있는 폴더에 적용되는 정렬. 정렬 버튼과 열 머리글은 이것을 바꾼다.</summary>
        private SortState _activeSort;

        public ManagerToolsViewModel(AppSettings settings, FileListViewModel fileList)
            : this(settings, fileList, KnownFolders.Downloads)
        {
        }

        /// <param name="downloadsPath">다운로드 폴더의 경로. 테스트가 실제 사용자 폴더 대신 넣는다.</param>
        internal ManagerToolsViewModel(AppSettings settings, FileListViewModel fileList, string? downloadsPath)
        {
            Settings = settings;
            _fileList = fileList;
            _downloadsPath = downloadsPath;
            _activeSort = _generalSort;

            SortOptions = new[]
            {
                new SortOptionViewModel(SortField.Kind, "폴더 우선", SortByCommand),
                new SortOptionViewModel(SortField.Modified, "수정한 날짜 순", SortByCommand),
                new SortOptionViewModel(SortField.Size, "크기 순", SortByCommand),
                new SortOptionViewModel(SortField.Name, "이름 순 (영어/한글)", SortByCommand)
            };

            VisibilityChoices = new[]
            {
                Visibility("폴더+파일", "폴더와 파일을 모두 보입니다", ListVisibility.All),
                Visibility("폴더만", "파일을 숨기고 폴더만 보입니다", ListVisibility.FoldersOnly),
                Visibility("파일만", "폴더를 숨기고 파일만 보입니다", ListVisibility.FilesOnly)
            };

            OpenChoices = new[]
            {
                Open("모두 열기", "폴더와 파일을 모두 열 수 있습니다", OpenPermission.Both),
                Open("폴더만", "파일은 열지 못합니다 (선택 · 복사는 됩니다)", OpenPermission.FoldersOnly),
                Open("파일만", "폴더에는 들어가지 못합니다 (선택 · 복사는 됩니다)", OpenPermission.FilesOnly)
            };

            MatchChoices = new[]
            {
                new ChoiceOptionViewModel<SearchMatchMode>("처음 단어부터", "검색어로 시작하는 이름을 찾습니다",
                    SearchMatchMode.Prefix, () => Settings.SearchMatch, value => Settings.SearchMatch = value),
                new ChoiceOptionViewModel<SearchMatchMode>("중간 단어 포함", "검색어가 들어 있는 이름을 모두 찾습니다",
                    SearchMatchMode.Contains, () => Settings.SearchMatch, value => Settings.SearchMatch = value)
            };

            Locks = new[]
            {
                Lock("TabBar 추가", "폴더를 TabBar에 추가하지 못하게 합니다",
                    () => Settings.TabBarLocked, value => Settings.TabBarLocked = value),
                Lock("Sharing 파일 전송", "FTP 업로드 · 다운로드를 막습니다",
                    () => Settings.SharingLocked, value => Settings.SharingLocked = value),
                Lock("복사 · 이동", "복사 · 이동 대기 목록에 담기, 붙여넣기, 끌어서 복사하기를 막습니다",
                    () => Settings.FileTransferLocked, value => Settings.FileTransferLocked = value),
                Lock("오른쪽 버튼 메뉴", "파일 목록과 트리의 오른쪽 버튼 메뉴를 막습니다",
                    () => Settings.ContextMenuLocked, value => Settings.ContextMenuLocked = value)
            };

            HiddenToggle = new ToggleOptionViewModel("숨긴 항목", "표시", "숨김", "숨김 속성이 있는 파일 · 폴더를 목록 · 트리 · 검색에 보일지 정합니다",
                () => Settings.ShowHiddenFiles, value => Settings.ShowHiddenFiles = value);

            SubfolderToggle = new ToggleOptionViewModel("하위 폴더 포함 검색", "켜짐", "꺼짐", "지금 폴더 아래의 모든 폴더까지 찾습니다",
                () => Settings.IncludeSubfolders, value => Settings.IncludeSubfolders = value);

            // 모두 앱과 수명이 같아 해제하지 않는다.
            settings.PropertyChanged += OnSettingsChanged;
            _generalSort.PropertyChanged += OnSortStateChanged;
            _downloadsSort.PropertyChanged += OnSortStateChanged;

            // 정렬은 첫 목록이 뜰 때 함께 적용된다(목록의 보기는 UI 스레드에서 만들어야 한다).
            UpdateSortOptions();
            _fileList.ApplySortOnNextListing(SortField, SortAscending);
        }

        /// <summary>XAML과 다른 ViewModel이 지금 설정을 본다.</summary>
        public AppSettings Settings { get; }

        public IReadOnlyList<SortOptionViewModel> SortOptions { get; }

        /// <summary>목록 표시 대상: 폴더+파일 | 폴더만 | 파일만.</summary>
        public IReadOnlyList<ChoiceOptionViewModel<ListVisibility>> VisibilityChoices { get; }

        /// <summary>열기 제한: 모두 열기 | 폴더만 | 파일만. 여는 것만 막고 선택 · 복사 · 끌기는 막지 않는다.</summary>
        public IReadOnlyList<ChoiceOptionViewModel<OpenPermission>> OpenChoices { get; }

        /// <summary>검색 일치 방식: 처음 단어부터 | 중간 단어 포함.</summary>
        public IReadOnlyList<ChoiceOptionViewModel<SearchMatchMode>> MatchChoices { get; }

        /// <summary>잠금 4종. 켜짐(IsOn)이 잠김이다.</summary>
        public IReadOnlyList<ToggleOptionViewModel> Locks { get; }

        public ToggleOptionViewModel HiddenToggle { get; }

        public ToggleOptionViewModel SubfolderToggle { get; }

        // ---- 설정 저장 ----

        /// <summary>저장된 표시 · 열기 · 검색 · 잠금 · 정렬 설정을 되돌린다.</summary>
        public void Restore(SettingsData data)
        {
            Settings.ShowHiddenFiles = data.ShowHiddenFiles;
            Settings.ListVisibility = data.ListVisibility;
            Settings.OpenPermission = data.OpenPermission;
            Settings.SearchMatch = data.SearchMatch;
            Settings.IncludeSubfolders = data.IncludeSubfolders;
            Settings.TabBarLocked = data.TabBarLocked;
            Settings.SharingLocked = data.SharingLocked;
            Settings.FileTransferLocked = data.FileTransferLocked;
            Settings.ContextMenuLocked = data.ContextMenuLocked;

            _generalSort.Restore(data.SortField, data.SortAscending);
            _downloadsSort.Restore(data.DownloadsSortField, data.DownloadsSortAscending);

            _fileList.ApplySortOnNextListing(SortField, SortAscending);
        }

        public void Capture(SettingsData data)
        {
            data.ShowHiddenFiles = Settings.ShowHiddenFiles;
            data.ListVisibility = Settings.ListVisibility;
            data.OpenPermission = Settings.OpenPermission;
            data.SearchMatch = Settings.SearchMatch;
            data.IncludeSubfolders = Settings.IncludeSubfolders;
            data.TabBarLocked = Settings.TabBarLocked;
            data.SharingLocked = Settings.SharingLocked;
            data.FileTransferLocked = Settings.FileTransferLocked;
            data.ContextMenuLocked = Settings.ContextMenuLocked;
            data.SortField = _generalSort.Field;
            data.SortAscending = _generalSort.Ascending;
            data.DownloadsSortField = _downloadsSort.Field;
            data.DownloadsSortAscending = _downloadsSort.Ascending;
        }

        // ---- 정렬 ----

        /// <summary>지금 열려 있는 폴더에 적용된 정렬 기준.</summary>
        public SortField SortField
        {
            get { return _activeSort.Field; }
        }

        /// <summary>오름차순인지. 정렬 버튼 문구와 열 머리글의 ▲▼가 이 값을 따른다.</summary>
        public bool SortAscending
        {
            get { return _activeSort.Ascending; }
        }

        /// <summary>
        /// 같은 기준을 다시 고르면 방향을 뒤집고, 다른 기준을 고르면 오름차순부터 시작한다(<see cref="SortState.Toggle"/>).
        /// Manager의 정렬 버튼과 파일 목록의 열 머리글이 모두 여기로 온다.
        /// 다운로드 폴더를 보고 있으면 다운로드 폴더의 정렬만, 그 밖에서는 일반 정렬만 바뀐다.
        /// </summary>
        [RelayCommand]
        private void SortBy(SortField field)
        {
            if (field == SortField.None)
                return;

            _activeSort.Toggle(field);
            _fileList.ApplySort(SortField, SortAscending);
        }

        /// <summary>
        /// 그 폴더에 맞는 정렬로 바꾼다. 폴더를 옮길 때마다 부른다 — 다운로드 폴더는 따로 기억한 정렬(처음에는 최신 날짜순)을 쓴다.
        /// 정렬은 그 폴더의 목록이 뜰 때 함께 적용되므로, 옛 목록이 새 기준으로 잠깐 다시 정렬돼 보이지 않는다.
        /// </summary>
        public void UseSortFor(DirectoryInfo directory)
        {
            SortState next = PathNames.AreSame(directory.FullName, _downloadsPath) ? _downloadsSort : _generalSort;

            if (ReferenceEquals(next, _activeSort))
                return;

            _activeSort = next;
            OnActiveSortChanged();
            _fileList.ApplySortOnNextListing(SortField, SortAscending);
        }

        private void OnSortStateChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (ReferenceEquals(sender, _activeSort))
                OnActiveSortChanged();
        }

        private void OnActiveSortChanged()
        {
            OnPropertyChanged(nameof(SortField));
            OnPropertyChanged(nameof(SortAscending));
            UpdateSortOptions();
        }

        private void UpdateSortOptions()
        {
            foreach (SortOptionViewModel option in SortOptions)
            {
                option.Update(SortField, SortAscending);
            }
        }

        // ---- 설정 변경 알림 ----

        /// <summary>어느 값이 바뀌었든 버튼 전부를 새로 그린다. 버튼이 열네 개뿐이라 가려 낼 이유가 없다.</summary>
        private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
        {
            RefreshAll(VisibilityChoices);
            RefreshAll(OpenChoices);
            RefreshAll(MatchChoices);

            foreach (ToggleOptionViewModel toggle in Locks)
            {
                toggle.Refresh();
            }

            HiddenToggle.Refresh();
            SubfolderToggle.Refresh();
        }

        private static void RefreshAll<T>(IEnumerable<ChoiceOptionViewModel<T>> choices) where T : struct, Enum
        {
            foreach (ChoiceOptionViewModel<T> choice in choices)
            {
                choice.Refresh();
            }
        }

        private ChoiceOptionViewModel<ListVisibility> Visibility(string label, string toolTip, ListVisibility value)
        {
            return new ChoiceOptionViewModel<ListVisibility>(label, toolTip, value,
                () => Settings.ListVisibility, chosen => Settings.ListVisibility = chosen);
        }

        private ChoiceOptionViewModel<OpenPermission> Open(string label, string toolTip, OpenPermission value)
        {
            return new ChoiceOptionViewModel<OpenPermission>(label, toolTip, value,
                () => Settings.OpenPermission, chosen => Settings.OpenPermission = chosen);
        }

        private static ToggleOptionViewModel Lock(string title, string toolTip, Func<bool> get, Action<bool> set)
        {
            return new ToggleOptionViewModel(title, "잠김", "허용", toolTip, get, set);
        }
    }
}
