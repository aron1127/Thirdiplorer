namespace Thirdiplorer.ViewModels.Explorer
{
    /// <summary><see cref="FileListSelectionRequest"/>의 종류.</summary>
    public enum FileListSelectionKind
    {
        /// <summary>전체 선택.</summary>
        SelectAll,

        /// <summary>선택 해제.</summary>
        Clear,

        /// <summary>경로가 맞는 항목만 선택.</summary>
        Paths
    }
}
