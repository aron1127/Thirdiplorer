using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.ViewModels.Explorer
{
    /// <summary>
    /// 왼쪽 폴더 트리. 루트(바탕화면 · 다운로드 · 준비된 드라이브)와 그 아래 노드의 읽기 · 선택 · 따라 펼치기를 맡는다.
    ///
    /// 노드의 <c>IsSelected</c>·<c>IsExpanded</c>가 TreeViewItem과 TwoWay로 묶여 있으므로,
    /// 화면 조작은 노드를 거쳐 <see cref="OnNodeSelected"/>·<see cref="OnNodeExpanded"/>로 들어오고
    /// 프로그램이 고른 결과는 노드의 프로퍼티를 세팅해 화면에 나간다.
    /// </summary>
    public sealed partial class DirectoryTreeViewModel
    {
        private readonly INavigationService _navigation;
        private readonly IDirectoryTreeService _treeService;
        private readonly IDriveMonitor _drives;

        /// <summary>드라이브보다 앞에 오는 루트(바탕화면 · 다운로드)의 수.</summary>
        private int _specialRootCount;

        /// <summary>
        /// 프로그램이 선택을 옮기는 중인지. 그동안은 선택 변경이 이동을 시작하지 않는다 —
        /// 없으면 "폴더를 열었다 → 트리를 그 노드로 옮겼다 → 그 노드가 다시 폴더를 연다"로 돈다.
        /// </summary>
        private bool _selecting;

        /// <summary>지금 선택된 노드. 선택을 옮길 때 트리 전체를 훑지 않도록 들고 있는다.</summary>
        private DirectoryNodeViewModel? _selected;

        /// <summary>따라 펼치기의 세대 번호. 이동이 겹치면 늦게 끝난 앞의 것이 선택을 덮어쓰지 않게 한다.</summary>
        private int _revealVersion;

        public DirectoryTreeViewModel(INavigationService navigation, IDirectoryTreeService treeService, IDriveMonitor drives)
            : this(navigation, treeService, drives, new[]
            {
                new KeyValuePair<string, TreeNodeKind>(KnownFolders.Desktop, TreeNodeKind.Desktop),
                new KeyValuePair<string, TreeNodeKind>(KnownFolders.Downloads, TreeNodeKind.Downloads)
            })
        {
        }

        /// <param name="specialRoots">드라이브 앞에 둘 루트의 경로와 종류. 테스트가 실제 사용자 폴더 대신 넣는다.</param>
        internal DirectoryTreeViewModel(
            INavigationService navigation,
            IDirectoryTreeService treeService,
            IDriveMonitor drives,
            IEnumerable<KeyValuePair<string, TreeNodeKind>> specialRoots)
        {
            _navigation = navigation;
            _treeService = treeService;
            _drives = drives;

            foreach (KeyValuePair<string, TreeNodeKind> root in specialRoots)
            {
                AddSpecialRoot(root.Key, root.Value);
            }

            SyncDriveRoots();

            // 트리와 수명이 같아 해제하지 않는다.
            _drives.DrivesChanged += OnDrivesChanged;
            _drives.Start();
        }

        /// <summary>트리의 루트들(바탕화면 · 다운로드 · 드라이브).</summary>
        public ObservableCollection<DirectoryNodeViewModel> Roots { get; } = new ObservableCollection<DirectoryNodeViewModel>();

        /// <summary>
        /// 따라 펼치기로 노드를 골랐을 때. View가 그 노드가 보이도록 스크롤한다 —
        /// 가상화된 트리는 화면 밖 노드의 컨테이너가 없어 데이터만으로는 스크롤할 수 없다.
        /// </summary>
        public event EventHandler<DirectoryNodeViewModel>? RevealRequested;

        // ================= 따라 펼치기 =================

        /// <summary>
        /// 그 폴더의 노드까지 조상을 펼치며 내려가 선택한다. 폴더를 이동할 때마다 부른다.
        ///
        /// 노드가 이미 자식을 읽은 상태면 자식을 다시 읽어 맞춘다 — 목록에서 만든 새 폴더,
        /// 바꾼 이름, 지운 폴더가 새로 고침(같은 폴더로 다시 이동)을 거쳐 트리에도 나타나게 하기 위해서다.
        /// 트리에 없는 경로(숨긴 폴더 · 네트워크 경로 등)면 선택만 비운다.
        /// 예외는 안에서 모두 잡으므로 부르는 쪽은 기다리지 않아도 된다.
        /// </summary>
        public async Task RevealAsync(DirectoryInfo target)
        {
            int version = ++_revealVersion;

            try
            {
                DirectoryNodeViewModel? node = FindRoot(target.FullName, out IReadOnlyList<string> segments);

                if (node == null)
                {
                    Select(null);

                    return;
                }

                foreach (string segment in segments)
                {
                    await EnsureLoadedAsync(node);

                    if (version != _revealVersion)
                        return;

                    DirectoryNodeViewModel? child = FindChild(node, segment);

                    // 부모를 읽은 뒤 바깥에서 만든 폴더일 수 있다. 한 번 다시 읽어 본다.
                    if (child == null)
                    {
                        await ReloadAsync(node);

                        if (version != _revealVersion)
                            return;

                        child = FindChild(node, segment);
                    }

                    if (child == null)
                    {
                        Select(null);

                        return;
                    }

                    node = child;
                }

                for (DirectoryNodeViewModel? ancestor = node.Parent; ancestor != null; ancestor = ancestor.Parent)
                {
                    ancestor.IsExpanded = true;
                }

                if (!ReferenceEquals(_selected, node))
                    Select(node);

                RevealRequested?.Invoke(this, node);

                if (node.IsLoaded)
                    await ReloadAsync(node);
            }
            catch (Exception ex)
            {
                AppLog.Error(ex);
            }
        }

        /// <summary>경로의 조상인 루트 가운데 가장 긴 것. 바탕화면이 C:\ 아래 있어도 바탕화면 루트가 이긴다.</summary>
        private DirectoryNodeViewModel? FindRoot(string path, out IReadOnlyList<string> segments)
        {
            string target = Path.TrimEndingDirectorySeparator(path);
            DirectoryNodeViewModel? best = null;
            string bestPath = string.Empty;

            foreach (DirectoryNodeViewModel root in Roots)
            {
                string rootPath = Path.TrimEndingDirectorySeparator(root.Directory.FullName);

                if (rootPath.Length <= bestPath.Length || !PathNames.IsSameOrUnder(rootPath, target))
                    continue;

                best = root;
                bestPath = rootPath;
            }

            segments = best == null
                ? Array.Empty<string>()
                : target.Substring(bestPath.Length).Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);

            return best;
        }

        private static DirectoryNodeViewModel? FindChild(DirectoryNodeViewModel node, string name)
        {
            foreach (DirectoryNodeViewModel child in node.Items)
            {
                if (string.Equals(child.Directory.Name, name, StringComparison.OrdinalIgnoreCase))
                    return child;
            }

            return null;
        }

        // ================= 선택 =================

        /// <summary>프로그램이 선택을 옮긴다. null이면 선택을 비운다.</summary>
        private void Select(DirectoryNodeViewModel? node)
        {
            _selecting = true;

            try
            {
                if (_selected != null && !ReferenceEquals(_selected, node))
                    _selected.IsSelected = false;

                _selected = node;

                if (node != null)
                    node.IsSelected = true;
            }
            finally
            {
                _selecting = false;
            }
        }

        /// <summary>노드가 선택되었을 때. 사용자가 고른 것이면 그 폴더로 이동한다.</summary>
        internal void OnNodeSelected(DirectoryNodeViewModel node)
        {
            if (_selecting)
                return;

            _selected = node;
            _navigation.OpenDirectory(node.Directory);
        }

        internal void OnNodeDeselected(DirectoryNodeViewModel node)
        {
            if (!_selecting && ReferenceEquals(_selected, node))
                _selected = null;
        }

        /// <summary>그 노드 아래(자신 포함)에 선택 노드가 있으면 선택 참조를 비운다. 노드를 트리에서 떼기 전에 부른다.</summary>
        private void ForgetSelectionUnder(DirectoryNodeViewModel removed)
        {
            for (DirectoryNodeViewModel? node = _selected; node != null; node = node.Parent)
            {
                if (ReferenceEquals(node, removed))
                {
                    _selected = null;

                    return;
                }
            }
        }

        // ================= 읽기 =================

        /// <summary>노드를 펼쳤을 때. 자식을 아직 안 읽었으면 읽는다.</summary>
        internal void OnNodeExpanded(DirectoryNodeViewModel node)
        {
            _ = EnsureLoadedAsync(node);
        }

        /// <summary>
        /// 숨김 표시 설정이 바뀌었을 때. 이미 읽은 노드의 자식을 새 규칙으로 다시 읽는다.
        /// 기존 노드를 이어 쓰므로 펼쳐 둔 가지는 그대로 남는다.
        /// </summary>
        public void ReloadChildren()
        {
            List<DirectoryNodeViewModel> loaded = new List<DirectoryNodeViewModel>();

            foreach (DirectoryNodeViewModel root in Roots)
            {
                CollectLoaded(root, loaded);
            }

            foreach (DirectoryNodeViewModel node in loaded)
            {
                _ = ReloadAsync(node);
            }
        }

        private static void CollectLoaded(DirectoryNodeViewModel node, List<DirectoryNodeViewModel> loaded)
        {
            if (!node.IsLoaded)
                return;

            loaded.Add(node);

            foreach (DirectoryNodeViewModel child in node.Items)
            {
                CollectLoaded(child, loaded);
            }
        }

        /// <summary>자식을 한 번만 읽는다. 읽는 중이면 그 읽기를 함께 기다린다. 실패하면 다음에 다시 시도한다.</summary>
        private Task EnsureLoadedAsync(DirectoryNodeViewModel node)
        {
            if (node.IsLoaded)
                return Task.CompletedTask;

            if (node.PendingLoad == null || node.PendingLoad.IsCompleted)
                node.PendingLoad = LoadAsync(node);

            return node.PendingLoad;
        }

        private async Task LoadAsync(DirectoryNodeViewModel node)
        {
            IReadOnlyList<DirectoryTreeEntry>? fresh = await ReadAsync(node);

            if (fresh == null)
            {
                // 읽지 못한 폴더는 펼쳐도 보일 것이 없다. IsLoaded를 세우지 않아 다음 이동 · 새로 고침 때 다시 시도한다.
                node.HasChildren = node.Items.Count > 0;

                return;
            }

            MergeChildren(node, fresh);
            node.IsLoaded = true;
        }

        /// <summary>이미 읽은 노드의 자식을 다시 읽어 맞춘다. 아직 안 읽은 노드면 처음 읽기와 같다.</summary>
        private async Task ReloadAsync(DirectoryNodeViewModel node)
        {
            if (!node.IsLoaded)
            {
                await EnsureLoadedAsync(node);

                return;
            }

            IReadOnlyList<DirectoryTreeEntry>? fresh = await ReadAsync(node);

            if (fresh != null)
                MergeChildren(node, fresh);
        }

        /// <summary>하위 폴더를 읽는다. 읽지 못하면 null.</summary>
        private async Task<IReadOnlyList<DirectoryTreeEntry>?> ReadAsync(DirectoryNodeViewModel node)
        {
            try
            {
                return await _treeService.ListSubfoldersAsync(node.Directory, CancellationToken.None);
            }
            catch (Exception ex)
            {
                // 권한 없음 · 꺼낸 드라이브 · 사라진 폴더. 펼치기에서 시작되어 알릴 곳이 없다.
                AppLog.Trace(ex);

                return null;
            }
        }

        /// <summary>
        /// 읽어 온 자식 목록에 노드의 자식을 맞춘다. UI 스레드에서만 부른다.
        ///
        /// 이름이 같은 노드는 이어 쓰고 <c>Remove</c>·<c>Insert</c>·<c>Move</c>만 쓴다. <c>Clear</c>로 비우면
        /// TreeViewItem이 모두 버려져 펼침·선택 상태가 흔들리고, 가지 전체를 다시 읽어야 한다.
        /// </summary>
        private void MergeChildren(DirectoryNodeViewModel node, IReadOnlyList<DirectoryTreeEntry> fresh)
        {
            Dictionary<string, DirectoryTreeEntry> freshByName = new Dictionary<string, DirectoryTreeEntry>(StringComparer.OrdinalIgnoreCase);

            foreach (DirectoryTreeEntry entry in fresh)
            {
                freshByName[entry.Directory.Name] = entry;
            }

            Dictionary<string, DirectoryNodeViewModel> existing = new Dictionary<string, DirectoryNodeViewModel>(StringComparer.OrdinalIgnoreCase);

            for (int i = node.Items.Count - 1; i >= 0; i--)
            {
                DirectoryNodeViewModel child = node.Items[i];

                if (freshByName.ContainsKey(child.Directory.Name))
                {
                    existing[child.Directory.Name] = child;
                }
                else
                {
                    ForgetSelectionUnder(child);
                    node.Items.RemoveAt(i);
                }
            }

            for (int i = 0; i < fresh.Count; i++)
            {
                DirectoryTreeEntry entry = fresh[i];

                if (existing.TryGetValue(entry.Directory.Name, out DirectoryNodeViewModel? child))
                {
                    child.Directory = entry.Directory;
                    child.Header = entry.Directory.Name;

                    // 자식을 이미 읽은 노드는 자기 읽기 결과(자식 수)가 더 정확하다.
                    if (!child.IsLoaded)
                        child.HasChildren = entry.HasChildren;

                    // 이름순이 그대로면 대부분 제자리다. 어긋났을 때만 찾아 옮긴다.
                    if (!ReferenceEquals(node.Items[i], child))
                        node.Items.Move(node.Items.IndexOf(child), i);
                }
                else
                {
                    node.Items.Insert(i, new DirectoryNodeViewModel(this, entry.Directory, entry.Directory.Name, TreeNodeKind.Folder, node, entry.HasChildren));
                }
            }

            node.HasChildren = node.Items.Count > 0;
        }

        // ================= 루트 · 드라이브 =================

        private void AddSpecialRoot(string path, TreeNodeKind kind)
        {
            DirectoryInfo directory;

            try
            {
                directory = new DirectoryInfo(path);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                // 셸이 경로를 주지 못한 경우(빈 문자열 등). 그 루트만 올리지 않는다.
                AppLog.Warn(ex);

                return;
            }

            if (!directory.Exists)
                return;

            // 실제 폴더 이름은 리디렉션(OneDrive 등)이나 지역화에 따라 달라지므로 표시 이름은 고정한다.
            string header = kind == TreeNodeKind.Desktop ? "Desktop" : "Downloads";

            AddRoot(_specialRootCount, directory, header, kind);
            _specialRootCount++;
        }

        /// <summary>루트를 넣고 자식을 읽기 시작한다. 읽기 전까지는 펼침 화살표를 보인다.</summary>
        private void AddRoot(int index, DirectoryInfo directory, string header, TreeNodeKind kind)
        {
            DirectoryNodeViewModel root = new DirectoryNodeViewModel(this, directory, header, kind, null, true);

            Roots.Insert(index, root);
            _ = EnsureLoadedAsync(root);
        }

        private void OnDrivesChanged(object? sender, EventArgs e)
        {
            SyncDriveRoots();
        }

        /// <summary>드라이브 루트를 준비된 드라이브 목록에 맞춘다. 드라이브 루트는 특수 루트 뒤에 이름순으로 둔다.</summary>
        private void SyncDriveRoots()
        {
            HashSet<string> ready = new HashSet<string>(_drives.ReadyDrives, StringComparer.OrdinalIgnoreCase);

            for (int i = Roots.Count - 1; i >= _specialRootCount; i--)
            {
                DirectoryNodeViewModel root = Roots[i];

                if (ready.Remove(root.Directory.FullName))
                    continue;

                ForgetSelectionUnder(root);
                Roots.RemoveAt(i);
            }

            // 남은 것이 새로 준비된 드라이브다.
            foreach (string drive in ready)
            {
                int index = _specialRootCount;

                while (index < Roots.Count && StringComparer.OrdinalIgnoreCase.Compare(Roots[index].Directory.FullName, drive) < 0)
                {
                    index++;
                }

                AddRoot(index, new DirectoryInfo(drive), drive, TreeNodeKind.Drive);
            }
        }

        // ================= 오른쪽 버튼 메뉴 =================

        [RelayCommand]
        private void OpenNode(DirectoryNodeViewModel? node)
        {
            if (node != null)
                _navigation.OpenDirectory(node.Directory);
        }

        [RelayCommand]
        private Task RefreshNode(DirectoryNodeViewModel? node)
        {
            return node == null ? Task.CompletedTask : ReloadAsync(node);
        }
    }
}
