using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.Settings;

namespace Thirdiplorer.ViewModels.Explorer
{
    /// <summary>위쪽 TabBar의 즐겨찾기 폴더들. 폴더를 끌어다 놓아 추가하고, 칩을 눌러 연다.</summary>
    public sealed partial class FavoriteTabsViewModel : ISettingsParticipant
    {
        private readonly AppSettings _settings;
        private readonly IDialogService _dialogs;
        private readonly INavigationService _navigation;

        public FavoriteTabsViewModel(AppSettings settings, IDialogService dialogs, INavigationService navigation)
        {
            _settings = settings;
            _dialogs = dialogs;
            _navigation = navigation;
        }

        public ObservableCollection<FavoriteTab> Tabs { get; } = new ObservableCollection<FavoriteTab>();

        /// <summary>
        /// 끌어다 놓은 경로들 가운데 폴더를 탭으로 추가한다. 이미 있는 폴더는 건너뛴다.
        /// </summary>
        public void AddPaths(IEnumerable<string> paths)
        {
            if (_settings.TabBarLocked)
            {
                _dialogs.ShowMessage("TabBar 추가가 잠겨 있습니다.\nManager 화면의 Lock에서 풀 수 있습니다.");

                return;
            }

            bool anyDirectory = false;

            foreach (string path in paths)
            {
                if (!Directory.Exists(path))
                    continue;

                anyDirectory = true;

                DirectoryInfo directory = new DirectoryInfo(path);

                if (!Contains(directory))
                    Tabs.Add(new FavoriteTab(directory));
            }

            if (!anyDirectory)
                _dialogs.ShowMessage("파일은 TabBar에 추가하실 수 없습니다.");
        }

        /// <summary>폴더 하나를 탭으로 추가한다(트리의 오른쪽 버튼 메뉴). 잠금 안내는 <see cref="AddPaths"/>와 같다.</summary>
        [RelayCommand]
        private void AddDirectory(DirectoryInfo? directory)
        {
            if (directory != null)
                AddPaths(new[] { directory.FullName });
        }

        /// <summary>저장된 즐겨찾기 폴더를 되돌린다. 잠금과 상관없이 복원하고, 없는 폴더도 탭은 남긴다(누르면 안내한다).</summary>
        public void Restore(SettingsData data)
        {
            foreach (string path in data.FavoriteFolders)
            {
                DirectoryInfo directory;

                try
                {
                    directory = new DirectoryInfo(path);
                }
                catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
                {
                    // 경로로 볼 수 없는 값. 그 탭만 건너뛴다.
                    AppLog.Warn(ex);

                    continue;
                }

                if (!Contains(directory))
                    Tabs.Add(new FavoriteTab(directory));
            }
        }

        public void Capture(SettingsData data)
        {
            data.FavoriteFolders.Clear();

            foreach (FavoriteTab tab in Tabs)
            {
                data.FavoriteFolders.Add(tab.Directory.FullName);
            }
        }

        [RelayCommand]
        private void Open(FavoriteTab? tab)
        {
            if (tab == null)
                return;

            if (!tab.Directory.Exists)
            {
                _dialogs.ShowMessage(string.Format("폴더를 찾을 수 없습니다.\n{0}", tab.Directory.FullName));

                return;
            }

            _navigation.OpenDirectory(tab.Directory);
        }

        [RelayCommand]
        private void Remove(FavoriteTab? tab)
        {
            if (tab != null)
                Tabs.Remove(tab);
        }

        private bool Contains(DirectoryInfo directory)
        {
            foreach (FavoriteTab tab in Tabs)
            {
                if (PathNames.AreSame(tab.Directory.FullName, directory.FullName))
                    return true;
            }

            return false;
        }
    }
}
