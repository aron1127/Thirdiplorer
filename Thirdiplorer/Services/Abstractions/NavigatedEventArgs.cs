using System;
using System.IO;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary><see cref="INavigationService.Navigated"/>의 인자.</summary>
    public sealed class NavigatedEventArgs : EventArgs
    {
        public NavigatedEventArgs(DirectoryInfo directory, bool isRefresh)
        {
            Directory = directory;
            IsRefresh = isRefresh;
        }

        /// <summary>보여줄 폴더. <see cref="INavigationService.CurrentDirectory"/>와 같다.</summary>
        public DirectoryInfo Directory { get; }

        /// <summary>
        /// 새로 고침(<see cref="INavigationService.Refresh"/>)인지. 참이면 화면은 폴더 목록으로 돌아가지 말고
        /// 지금 보이는 목록(검색 결과 등)을 다시 읽는다 — 파일 조작 뒤의 새로 고침도 이 경로라
        /// 검색 결과에서 이름을 바꿔도 검색 결과가 유지된다.
        /// </summary>
        public bool IsRefresh { get; }
    }
}
