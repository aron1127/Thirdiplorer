using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.Settings;

namespace Thirdiplorer.ViewModels.Explorer
{
    /// <summary>
    /// 파일 목록. 목록 자체 · 선택 · 정렬, 그리고 목록과 아이콘을 읽어 오는 일을 맡는다.
    /// 표시줄의 문구는 <see cref="StatusViewModel"/>이 들고, 여기서는 목록이 바뀔 때 항목 수만 알려 준다.
    ///
    /// <c>ListView.SelectedItems</c>는 바인딩할 수 없고, 줄마다 <c>IsSelected</c>를 묶는 방식은
    /// 가상화된 목록에서 화면 밖 줄의 선택을 놓친다. 그래서 선택은 View가 <c>SelectionChanged</c>에서
    /// <see cref="UpdateSelection"/>으로 알려 주고, 선택을 바꿀 일은 <see cref="SelectionRequested"/>로 View에 부탁한다.
    /// </summary>
    public sealed partial class FileListViewModel : ObservableObject
    {
        /// <summary>이보다 오래 걸리는 읽기만 표시줄에 "Loading..."을 띄운다. 빠른 폴더에서 문구가 깜빡이지 않게 한다.</summary>
        private static readonly TimeSpan LoadingNoticeDelay = TimeSpan.FromMilliseconds(300);

        private readonly IDirectoryListingService _listing;
        private readonly IFileSearchService _search;
        private readonly IFileIconService _icons;
        private readonly AppSettings _settings;
        private readonly StatusViewModel _status;

        private IReadOnlyList<FileListEntry> _selectedEntries = Array.Empty<FileListEntry>();

        /// <summary>
        /// 지금 목록의 읽기(와 뒤따르는 아이콘 채우기). 새 읽기가 시작되면 이것을 취소한다.
        /// 취소하는 쪽과 끝내는 쪽이 다른 시점에 만지므로 Dispose하지 않는다
        /// (타이머를 쓰지 않는 CancellationTokenSource는 네이티브 자원이 없어 GC가 걷어간다).
        /// </summary>
        private CancellationTokenSource? _listingCts;

        /// <summary>마지막으로 시작한 목록 읽기. 새로 고침(<see cref="Reload"/>)이 이것을 다시 실행한다.</summary>
        private Listing? _lastListing;

        /// <summary>지금 목록이 보여 주는 폴더. 검색 결과 · 여러 폴더를 합친 목록이면 null.</summary>
        private string? _shownDirectory;

        /// <summary>지금 목록이 검색 결과인지. 개수 문구와 빈 목록 안내가 달라진다.</summary>
        private bool _showingSearch;

        /// <summary>다음 목록이 뜨면 고를 항목(방금 만들거나 이름을 바꾼 것).</summary>
        private string? _pendingSelection;

        /// <summary>다음 목록이 뜰 때 함께 적용할 정렬. 없으면 null.</summary>
        private EntryRowComparer? _pendingSort;

        public FileListViewModel(IDirectoryListingService listing, IFileSearchService search, IFileIconService icons, AppSettings settings, StatusViewModel status)
        {
            _listing = listing;
            _search = search;
            _icons = icons;
            _settings = settings;
            _status = status;

            _status.SetIdleText(FormatCount(0, false));
        }

        /// <summary>
        /// 지금 목록이 검색 결과인지. 검색 설정이 바뀌면 다시 검색할지 정하는 데 쓰고,
        /// 목록은 이것이 참일 때만 "Location" 열(항목이 든 폴더)을 보인다 — 바뀌면 알린다.
        /// </summary>
        public bool IsShowingSearch
        {
            get { return _showingSearch; }
            private set { SetProperty(ref _showingSearch, value); }
        }

        /// <summary>
        /// 지금 목록의 줄을 화면에 보이는 순서(정렬된 순서)대로. 아이콘을 위에서부터 채울 때와,
        /// 미리보기에서 앞뒤 그림으로 넘길 때 쓴다.
        /// </summary>
        public IReadOnlyList<FileListEntry> VisibleEntries
        {
            get
            {
                List<FileListEntry> ordered = new List<FileListEntry>(Entries.Count);

                foreach (object item in CollectionViewSource.GetDefaultView(Entries))
                {
                    if (item is FileListEntry entry)
                        ordered.Add(entry);
                }

                return ordered;
            }
        }

        /// <summary>선택을 바꿔 달라고 View에 부탁한다. 선택 상태는 ListView가 들고 있기 때문이다.</summary>
        public event EventHandler<FileListSelectionRequest>? SelectionRequested;

        /// <summary>화면에 보이는 목록.</summary>
        public RangeObservableCollection<FileListEntry> Entries { get; } = new RangeObservableCollection<FileListEntry>();

        /// <summary>오른쪽 아래 현재 폴더 이름.</summary>
        [ObservableProperty]
        private string _folderName = string.Empty;

        /// <summary>표시줄의 선택 요약("3 Selected · 12.4MB"). 선택이 없으면 빈 문자열.</summary>
        [ObservableProperty]
        private string _selectionText = string.Empty;

        /// <summary>
        /// 목록이 비었을 때 가운데에 보일 안내. 항목이 있으면 빈 문자열.
        /// 빈 목록만 보이면 "빈 폴더"와 "읽지 못한 폴더"가 구분되지 않는다.
        /// </summary>
        [ObservableProperty]
        private string _emptyText = string.Empty;

        /// <summary>목록에서 선택된 항목들(화면에 보이는 순서).</summary>
        public IReadOnlyList<FileListEntry> SelectedEntries
        {
            get { return _selectedEntries; }
        }

        /// <summary>선택된 항목이 정확히 하나면 그 항목, 아니면 null.</summary>
        public FileListEntry? SingleSelectedEntry
        {
            get { return _selectedEntries.Count == 1 ? _selectedEntries[0] : null; }
        }

        /// <summary>지금 목록이 그 폴더의 내용인지. 검색 결과에서 "파일 위치 열기"를 보일지 가린다.</summary>
        public bool IsShowingDirectory(string path)
        {
            return _shownDirectory != null && PathNames.AreSame(_shownDirectory, path);
        }

        // ================= 선택 =================

        /// <summary>View가 선택이 바뀔 때마다 부른다.</summary>
        public void UpdateSelection(IEnumerable<FileListEntry> selected)
        {
            _selectedEntries = new List<FileListEntry>(selected);
            SelectionText = DescribeSelection(_selectedEntries);
        }

        public void SelectAll()
        {
            RaiseSelectionRequested(FileListSelectionRequest.SelectAll);
        }

        public void ClearSelection()
        {
            RaiseSelectionRequested(FileListSelectionRequest.Clear);
        }

        /// <summary>다음에 목록이 뜨면 그 경로의 항목을 고른다. 만들거나 이름을 바꾼 뒤 새로 고치기 전에 부른다.</summary>
        public void SelectAfterNextListing(string path)
        {
            _pendingSelection = path;
        }

        /// <summary>선택 요약 문구. 파일이 섞여 있으면 파일 크기 합을 붙인다(폴더 크기는 재지 않는다).</summary>
        internal static string DescribeSelection(IReadOnlyList<FileListEntry> selected)
        {
            if (selected.Count == 0)
                return string.Empty;

            long totalBytes = 0;
            bool anyFile = false;

            foreach (FileListEntry entry in selected)
            {
                if (entry.SizeBytes is long bytes)
                {
                    totalBytes += bytes;
                    anyFile = true;
                }
            }

            string text = string.Format("{0} Selected", selected.Count);

            return anyFile ? text + " · " + FileSizeFormatter.Format(totalBytes) : text;
        }

        private void RaiseSelectionRequested(FileListSelectionRequest request)
        {
            SelectionRequested?.Invoke(this, request);
        }

        // ================= 정렬 =================

        /// <summary>목록 자체는 그대로 두고 보기 순서만 바꾼다. 목록을 다시 읽어도 정렬은 유지된다.</summary>
        public void ApplySort(SortField field, bool ascending)
        {
            _pendingSort = null;

            ApplySort(field == SortField.None ? null : new EntryRowComparer(field, ascending));
        }

        /// <summary>
        /// 다음에 목록이 뜰 때 그 정렬을 함께 적용한다. 폴더를 옮기면서 정렬이 바뀔 때 쓴다 —
        /// 바로 적용하면 아직 화면에 있는 옛 폴더의 목록이 새 기준으로 다시 정렬됐다가 사라진다.
        /// 목록의 보기를 UI 스레드가 아닌 곳에서 만들지 않게 하는 구실도 한다(앱을 조립할 때의 첫 정렬).
        /// </summary>
        public void ApplySortOnNextListing(SortField field, bool ascending)
        {
            _pendingSort = field == SortField.None ? null : new EntryRowComparer(field, ascending);
        }

        private void ApplySort(EntryRowComparer? comparer)
        {
            ListCollectionView view = (ListCollectionView)CollectionViewSource.GetDefaultView(Entries);

            view.CustomSort = comparer;
        }

        /// <summary>표시줄의 평소 문구. 폴더면 "N Items", 검색 결과면 "N Results".</summary>
        private static string FormatCount(int count, bool search)
        {
            return string.Format(search ? "{0} Results" : "{0} Items", count);
        }

        // ================= 목록 읽기 =================

        /// <summary>그 폴더의 내용을 목록에 채운다.</summary>
        public void ShowDirectory(DirectoryInfo directory)
        {
            Start(new Listing(
                token => _listing.ListAsync(directory, token),
                string.IsNullOrEmpty(directory.Name) ? directory.FullName : directory.Name,
                directory.FullName,
                false), false);
        }

        /// <summary>
        /// 폴더를 여러 개 고르고 Enter를 눌렀을 때. 고른 폴더들의 내용을 이어 붙여 보여준다.
        /// 여러 폴더를 합친 화면이라 경로란과 이동 히스토리는 건드리지 않는다.
        /// </summary>
        public void ShowDirectories(IReadOnlyList<DirectoryInfo> directories)
        {
            if (directories.Count == 0)
                return;

            Start(new Listing(async token =>
            {
                List<FileListEntry> combined = new List<FileListEntry>();

                foreach (DirectoryInfo directory in directories)
                {
                    combined.AddRange(await _listing.ListAsync(directory, token));
                }

                return combined;
            }, string.Format("{0} Folders", directories.Count), null, false), false);
        }

        /// <summary>검색 결과를 목록에 채운다.</summary>
        public void ShowSearch(string directoryPath, string keyword)
        {
            Start(new Listing(token => _search.SearchAsync(directoryPath, keyword, token), "Search", null, true), false);
        }

        /// <summary>
        /// 새로 고침. 검색 결과나 여러 폴더를 합친 목록을 보고 있었으면 그것을 다시 읽고, 아니면 그 폴더를 다시 읽는다 —
        /// 검색 결과에서 이름을 바꾸거나 지운 뒤에도 검색 결과가 유지된다. 고른 항목과 스크롤 위치는 지킨다.
        /// </summary>
        public void Reload(DirectoryInfo current)
        {
            Listing? last = _lastListing;

            if (last != null && last.DirectoryPath == null)
            {
                Start(last, true);

                return;
            }

            ShowDirectory(current);
        }

        /// <summary>
        /// 목록을 갈아 끼우고, 이어서 고를 항목을 View에 부탁한다.
        ///
        /// 같은 목록을 다시 읽은 것(새로 고침)이면 전에 고른 항목과 스크롤 위치를 지킨다.
        /// 갈아 끼우는 순간 ListView가 선택을 비우며 <see cref="UpdateSelection"/>을 부르므로 그 전에 경로를 떠 둔다.
        /// </summary>
        private void Show(IReadOnlyList<FileListEntry> entries, Listing listing, bool isReload, string? emptyText)
        {
            bool sameListing = isReload || (listing.DirectoryPath != null && PathNames.AreSame(listing.DirectoryPath, _shownDirectory));
            List<string> select = new List<string>();
            bool keepScroll = false;

            if (_pendingSelection != null)
            {
                select.Add(_pendingSelection);
                _pendingSelection = null;
            }
            else if (sameListing)
            {
                foreach (FileListEntry entry in _selectedEntries)
                {
                    select.Add(entry.FullPath);
                }

                keepScroll = true;
            }

            // 미뤄 둔 정렬은 목록을 갈아 끼우기 직전에 건다. 같은 화면 갱신 안에서 일어나 중간 모습은 보이지 않는다.
            if (_pendingSort != null)
            {
                ApplySort(_pendingSort);
                _pendingSort = null;
            }

            Entries.ReplaceAll(entries);
            _shownDirectory = listing.DirectoryPath;
            IsShowingSearch = listing.IsSearch;

            EmptyText = entries.Count > 0
                ? string.Empty
                : emptyText ?? (listing.IsSearch ? "검색 결과가 없습니다" : EmptyFolderText());

            // 표시줄을 새 목록의 항목 수로 되돌린다(알림이 떠 있으면 알림이 남는다).
            _status.SetIdleText(FormatCount(entries.Count, listing.IsSearch));

            if (listing.FolderName != null)
                FolderName = listing.FolderName;

            if (select.Count > 0 || keepScroll)
                RaiseSelectionRequested(FileListSelectionRequest.ForPaths(select, keepScroll));
        }

        /// <summary>빈 폴더 안내. Manager의 필터가 걸려 있으면 폴더가 정말 빈 것인지 알 수 없으므로 그렇다고 말한다.</summary>
        private string EmptyFolderText()
        {
            bool filtered = _settings.ExtensionFilter.IsActive || _settings.ListVisibility != ListVisibility.All;

            return filtered ? "필터에 맞는 항목이 없습니다" : "표시할 항목이 없습니다";
        }

        /// <summary>
        /// 목록을 백그라운드에서 읽어와 화면에 올리고, 아이콘을 뒤따라 채운다.
        ///
        /// 읽는 동안에는 이전 목록을 그대로 보여준다(비웠다 채우면 폴더를 옮길 때마다 빈 화면이 스친다).
        /// 읽기가 겹치면 앞의 것을 취소하고, 돌아온 결과가 지금 기다리던 읽기인지 확인한 뒤에만 올린다 —
        /// 그러지 않으면 느린 폴더의 결과가 늦게 도착해 이미 옮겨간 화면을 덮어쓴다.
        ///
        /// 사용자 조작으로 시작되어 기다릴 사람이 없으므로 <c>async void</c>이고, 본문 전체를 감싼다.
        /// </summary>
        /// <param name="listing">읽을 목록.</param>
        /// <param name="isReload">새로 고침인지. 참이면 고른 항목과 스크롤 위치를 지킨다.</param>
        private async void Start(Listing listing, bool isReload)
        {
            CancellationTokenSource? previous = _listingCts;
            CancellationTokenSource current = new CancellationTokenSource();

            _listingCts = current;
            _lastListing = listing;

            if (previous != null)
                previous.Cancel();

            try
            {
                Task<IReadOnlyList<FileListEntry>> reading = listing.Read(current.Token);

                if (await Task.WhenAny(reading, Task.Delay(LoadingNoticeDelay)) != reading && ReferenceEquals(_listingCts, current))
                    _status.ShowProgress(listing.IsSearch ? "검색 중..." : "Loading...");

                IReadOnlyList<FileListEntry> entries = await reading;

                if (!ReferenceEquals(_listingCts, current))
                    return;

                Show(entries, listing, isReload, null);
            }
            catch (OperationCanceledException)
            {
                // 다음 읽기가 시작돼 취소됐다. 정상 경로다.
                return;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException)
            {
                AppLog.Trace(ex);

                if (!ReferenceEquals(_listingCts, current))
                    return;

                // 못 읽은 폴더를 빈 목록으로만 보이면 "빈 폴더"와 구분되지 않으므로 목록 가운데에 사정을 적는다.
                Show(Array.Empty<FileListEntry>(), listing, isReload,
                    ex is UnauthorizedAccessException ? "접근 권한이 없습니다" : "폴더를 읽을 수 없습니다");

                return;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex);

                if (!ReferenceEquals(_listingCts, current))
                    return;

                // 이전 목록을 남겨 두면 경로란 · 트리는 새 폴더를 가리키는데 목록만 옛 폴더의 것이라,
                // 삭제 · 복사가 엉뚱한 폴더의 항목을 대상으로 돈다. 비우고 사정을 적는다.
                Show(Array.Empty<FileListEntry>(), listing, isReload, "목록을 읽는 중 오류가 발생했습니다");

                return;
            }

            await LoadIconsAsync(current.Token);
        }

        /// <summary>
        /// 지금 목록의 아이콘을 보이는 순서(정렬된 순서)대로 채운다. 위쪽 줄부터 아이콘이 생긴다.
        /// 실패해도 목록은 그대로 두어야 하므로 목록 읽기와 따로 감싼다.
        /// </summary>
        private async Task LoadIconsAsync(CancellationToken cancellationToken)
        {
            IReadOnlyList<FileListEntry> ordered = VisibleEntries;

            // Progress<T>는 만든 스레드(UI)로 콜백을 돌려보낸다.
            Progress<IReadOnlyList<KeyValuePair<FileListEntry, BitmapSource>>> progress =
                new Progress<IReadOnlyList<KeyValuePair<FileListEntry, BitmapSource>>>(batch =>
                {
                    foreach (KeyValuePair<FileListEntry, BitmapSource> pair in batch)
                    {
                        pair.Key.Icon = pair.Value;
                    }
                });

            try
            {
                await _icons.LoadIconsAsync(ordered, progress, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // 다음 목록 읽기가 시작됐다.
            }
            catch (Exception ex)
            {
                AppLog.Error(ex);
            }
        }

        /// <summary>목록 읽기 하나. 새로 고침 때 같은 것을 다시 실행할 수 있도록 읽는 방법과 표시 정보를 함께 든다.</summary>
        private sealed class Listing
        {
            public Listing(Func<CancellationToken, Task<IReadOnlyList<FileListEntry>>> read, string? folderName, string? directoryPath, bool isSearch)
            {
                Read = read;
                FolderName = folderName;
                DirectoryPath = directoryPath;
                IsSearch = isSearch;
            }

            public Func<CancellationToken, Task<IReadOnlyList<FileListEntry>>> Read { get; }

            /// <summary>오른쪽 아래에 쓸 이름. null이면 건드리지 않는다.</summary>
            public string? FolderName { get; }

            /// <summary>폴더 하나를 읽는 것이면 그 경로. 검색 · 여러 폴더면 null.</summary>
            public string? DirectoryPath { get; }

            public bool IsSearch { get; }
        }
    }
}
