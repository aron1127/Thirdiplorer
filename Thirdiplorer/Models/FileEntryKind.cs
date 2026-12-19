namespace Thirdiplorer.Models
{
    /// <summary>목록 한 줄이 폴더인지 파일인지. 판별은 이 값으로, 화면 표시는 별도 문자열로 한다.</summary>
    public enum FileEntryKind
    {
        Directory,
        File
    }
}
