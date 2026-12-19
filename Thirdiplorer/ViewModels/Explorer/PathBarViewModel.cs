using System;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.ViewModels.Explorer
{
    /// <summary>
    /// 위쪽 두 입력란(경로 · 검색어). 경로란에서 Enter를 치면 그 폴더로 가고(Esc는 되돌리기),
    /// 검색란에서 Enter를 치면 검색한다(Esc는 검색을 끝내고 폴더로 돌아가기).
    /// </summary>
    public sealed partial class PathBarViewModel : ObservableObject
    {
        private readonly INavigationService _navigation;
        private readonly IDialogService _dialogs;
        private readonly FileListViewModel _fileList;

        public PathBarViewModel(INavigationService navigation, IDialogService dialogs, FileListViewModel fileList)
        {
            _navigation = navigation;
            _dialogs = dialogs;
            _fileList = fileList;
        }

        /// <summary>경로 입력란. 폴더를 옮기면 그 경로로 바뀐다.</summary>
        [ObservableProperty]
        private string _path = string.Empty;

        /// <summary>검색어 입력란.</summary>
        [ObservableProperty]
        private string _searchKeyword = string.Empty;

        /// <summary>
        /// 경로란에 적힌 곳으로 간다. 폴더면 그 폴더를 열고, 파일이면 그 파일이 든 폴더를 열어 파일을 고른다.
        /// 상대 경로("..", "sub\folder")는 지금 폴더를 기준으로 푼다.
        /// </summary>
        [RelayCommand]
        private void GoToPath()
        {
            string text = Path.Trim();

            if (text.Length == 0)
                return;

            string fullPath;

            try
            {
                fullPath = ResolvePath(text, _navigation.CurrentDirectory?.FullName);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                _dialogs.ShowMessage(string.Format("경로 형식이 올바르지 않습니다.\n{0}", text));

                return;
            }

            if (Directory.Exists(fullPath))
            {
                _navigation.OpenDirectory(new DirectoryInfo(fullPath));

                return;
            }

            string? parent = File.Exists(fullPath) ? System.IO.Path.GetDirectoryName(fullPath) : null;

            if (parent == null)
            {
                _dialogs.ShowMessage(string.Format("폴더를 찾을 수 없습니다.\n{0}", text));

                return;
            }

            _fileList.SelectAfterNextListing(fullPath);
            _navigation.OpenDirectory(new DirectoryInfo(parent));
        }

        /// <summary>Esc. 고치던 경로를 버리고 지금 폴더의 경로로 되돌린다.</summary>
        [RelayCommand]
        private void RevertPath()
        {
            Path = _navigation.CurrentDirectory?.FullName ?? string.Empty;
        }

        /// <summary>
        /// 입력한 경로를 절대 경로로 푼다. 앞뒤 공백 · 따옴표(탐색기의 "경로로 복사"가 붙인다)를 떼고
        /// 환경 변수(%USERPROFILE% 등)를 펼친 뒤, 상대 경로면 <paramref name="currentDirectory"/>를 기준으로 삼는다.
        /// 기준이 없으면(아직 연 폴더가 없으면) 절대 경로만 받는다.
        /// </summary>
        internal static string ResolvePath(string text, string? currentDirectory)
        {
            string expanded = Environment.ExpandEnvironmentVariables(text.Trim().Trim('"'));

            // 프로세스 작업 폴더를 기준으로 풀면 사용자가 보는 폴더와 무관한 곳이 열린다.
            if (currentDirectory != null)
                return System.IO.Path.GetFullPath(expanded, currentDirectory);

            if (!System.IO.Path.IsPathFullyQualified(expanded))
                throw new ArgumentException("상대 경로의 기준 폴더가 없습니다.", nameof(text));

            return System.IO.Path.GetFullPath(expanded);
        }

        /// <summary>지금 열려 있는 폴더에서 검색어로 파일 · 폴더를 찾는다.</summary>
        [RelayCommand]
        private void Search()
        {
            DirectoryInfo? current = _navigation.CurrentDirectory;

            if (current == null)
            {
                _dialogs.ShowMessage("검색할 폴더가 없습니다. 폴더를 먼저 열어 주십시오.");

                return;
            }

            if (string.IsNullOrWhiteSpace(SearchKeyword))
            {
                _dialogs.ShowMessage("검색어를 입력하여 주십시오.");

                return;
            }

            _fileList.ShowSearch(current.FullName, SearchKeyword.Trim());
        }

        /// <summary>검색란의 Esc. 검색어를 지우고 지금 폴더의 목록으로 돌아간다.</summary>
        [RelayCommand]
        private void ClearSearch()
        {
            SearchKeyword = string.Empty;

            DirectoryInfo? current = _navigation.CurrentDirectory;

            if (current != null)
                _navigation.OpenDirectory(current);
        }
    }
}
