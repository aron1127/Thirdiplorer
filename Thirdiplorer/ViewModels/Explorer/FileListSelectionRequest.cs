using System;
using System.Collections.Generic;

namespace Thirdiplorer.ViewModels.Explorer
{
    /// <summary>
    /// 목록 선택을 바꿔 달라는 부탁. 선택 상태는 ListView가 들고 있으므로
    /// ViewModel은 <see cref="FileListViewModel.SelectionRequested"/>로 이것을 보내고 View가 따른다.
    /// </summary>
    public sealed class FileListSelectionRequest
    {
        public static readonly FileListSelectionRequest SelectAll = new FileListSelectionRequest(FileListSelectionKind.SelectAll, Array.Empty<string>(), false);

        public static readonly FileListSelectionRequest Clear = new FileListSelectionRequest(FileListSelectionKind.Clear, Array.Empty<string>(), false);

        private FileListSelectionRequest(FileListSelectionKind kind, IReadOnlyCollection<string> paths, bool keepScroll)
        {
            Kind = kind;
            Paths = paths;
            KeepScroll = keepScroll;
        }

        public FileListSelectionKind Kind { get; }

        /// <summary><see cref="FileListSelectionKind.Paths"/>일 때 고를 항목의 전체 경로. 비어 있으면 아무것도 고르지 않는다.</summary>
        public IReadOnlyCollection<string> Paths { get; }

        /// <summary>
        /// 목록을 다시 읽기 전의 스크롤 위치를 지킬지. 같은 폴더를 새로 고칠 때 참이고,
        /// 거짓이면 고른 첫 항목이 보이게 스크롤한다.
        /// </summary>
        public bool KeepScroll { get; }

        public static FileListSelectionRequest ForPaths(IReadOnlyCollection<string> paths, bool keepScroll)
        {
            return new FileListSelectionRequest(FileListSelectionKind.Paths, paths, keepScroll);
        }
    }
}
