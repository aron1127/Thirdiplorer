using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Tests.Support
{
    /// <summary>
    /// 메모리에 적어 둔 폴더 구조를 돌려주는 트리 서비스. 결과를 바로(동기로) 돌려주므로
    /// 트리 ViewModel의 await가 모두 테스트 스레드에서 이어져 순서가 흔들리지 않는다.
    /// </summary>
    internal sealed class FakeDirectoryTreeService : IDirectoryTreeService
    {
        private readonly Dictionary<string, List<string>> _children = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>그 폴더의 하위 폴더 이름을 정한다(적은 순서 그대로 돌려준다).</summary>
        public void SetChildren(string path, params string[] names)
        {
            _children[Path.TrimEndingDirectorySeparator(path)] = new List<string>(names);
        }

        public Task<IReadOnlyList<DirectoryTreeEntry>> ListSubfoldersAsync(DirectoryInfo directory, CancellationToken cancellationToken)
        {
            List<DirectoryTreeEntry> entries = new List<DirectoryTreeEntry>();

            if (_children.TryGetValue(Path.TrimEndingDirectorySeparator(directory.FullName), out List<string>? names))
            {
                foreach (string name in names)
                {
                    string path = Path.Combine(directory.FullName, name);
                    bool hasChildren = _children.TryGetValue(path, out List<string>? grandChildren) && grandChildren.Count > 0;

                    entries.Add(new DirectoryTreeEntry(new DirectoryInfo(path), hasChildren));
                }
            }

            return Task.FromResult<IReadOnlyList<DirectoryTreeEntry>>(entries);
        }
    }

    /// <summary>드라이브 목록을 테스트가 정하고, 바뀜을 직접 알리는 감시기.</summary>
    internal sealed class FakeDriveMonitor : IDriveMonitor
    {
        public IReadOnlyList<string> ReadyDrives { get; set; } = Array.Empty<string>();

        public event EventHandler? DrivesChanged;

        public void Start()
        {
        }

        public void Change(params string[] drives)
        {
            ReadyDrives = drives;
            DrivesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>폴더를 실제로 지켜보지 않고, 테스트가 "바깥에서 바뀌었다"를 직접 알리는 감시기.</summary>
    internal sealed class FakeDirectoryWatcher : IDirectoryWatcher
    {
        public event EventHandler? Changed;

        /// <summary>지금 지켜보라고 받은 폴더.</summary>
        public string? WatchedPath { get; private set; }

        /// <summary><see cref="Watch"/>가 불린 횟수(이동과 새로 고침마다 한 번).</summary>
        public int WatchCount { get; private set; }

        public void Watch(string? directoryPath)
        {
            WatchedPath = directoryPath;
            WatchCount++;
        }

        public void RaiseChanged()
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>이동 요청을 기록만 하는 내비게이션.</summary>
    internal sealed class FakeNavigationService : INavigationService
    {
        public List<string> Opened { get; } = new List<string>();

        public DirectoryInfo? CurrentDirectory { get; private set; }

        public bool CanGoBack
        {
            get { return false; }
        }

        public bool CanGoForward
        {
            get { return false; }
        }

        public event EventHandler<NavigatedEventArgs>? Navigated;

        public void OpenDirectory(DirectoryInfo directory)
        {
            Opened.Add(directory.FullName);
            CurrentDirectory = directory;
            Navigated?.Invoke(this, new NavigatedEventArgs(directory, false));
        }

        public int RefreshCount { get; private set; }

        public void Refresh()
        {
            RefreshCount++;
        }

        public void Back()
        {
        }

        public void Forward()
        {
        }

        public void GoUp()
        {
        }
    }
}
