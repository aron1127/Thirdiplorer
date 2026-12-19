namespace Thirdiplorer.Models
{
    /// <summary>파일 목록의 정렬 기준. Manager 화면의 정렬 버튼 하나에 하나씩 대응한다.</summary>
    public enum SortField
    {
        /// <summary>정렬하지 않음(읽어 온 순서).</summary>
        None,
        /// <summary>종류(폴더/파일, 확장자).</summary>
        Kind,
        /// <summary>수정한 날짜.</summary>
        Modified,
        /// <summary>크기.</summary>
        Size,
        /// <summary>이름.</summary>
        Name
    }
}
