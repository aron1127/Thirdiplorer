using System;
using System.IO;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Services.Navigation
{
    /// <summary>
    /// 폴더 이동. 히스토리를 기록하고 <see cref="Navigated"/>로 알린다.
    /// 목록 채우기 · 트리 선택 · 경로란 갱신은 이벤트를 받은 화면 쪽이 한다.
    /// </summary>
    public sealed class NavigationService : INavigationService
    {
        private readonly NavigationHistory _history = new NavigationHistory();

        public event EventHandler<NavigatedEventArgs>? Navigated;

        public DirectoryInfo? CurrentDirectory
        {
            get { return _history.Current; }
        }

        public bool CanGoBack
        {
            get { return _history.CanGoBack; }
        }

        public bool CanGoForward
        {
            get { return _history.CanGoForward; }
        }

        public void OpenDirectory(DirectoryInfo directory)
        {
            if (directory == null)
                return;

            if (!PathNames.AreSame(directory.FullName, CurrentDirectory?.FullName))
                _history.Save(directory);

            Raise(_history.Current, false);
        }

        public void Refresh()
        {
            Raise(_history.Current, true);
        }

        public void Back()
        {
            Raise(_history.Back(), false);
        }

        public void Forward()
        {
            Raise(_history.Forward(), false);
        }

        public void GoUp()
        {
            DirectoryInfo? parent = _history.Current != null ? _history.Current.Parent : null;

            if (parent != null)
                OpenDirectory(parent);
        }

        private void Raise(DirectoryInfo? directory, bool isRefresh)
        {
            if (directory == null)
                return;

            Navigated?.Invoke(this, new NavigatedEventArgs(directory, isRefresh));
        }
    }
}
