namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>바로가기(.lnk) 생성.</summary>
    public interface IShortcutService
    {
        /// <summary>
        /// <paramref name="targetPath"/>를 가리키는 바로 가기를 같은 폴더에 만든다.
        /// 이름은 Windows 탐색기처럼 <c>{이름} - 바로 가기.lnk</c>이고, 이미 있으면 번호를 붙인다(덮어쓰지 않는다).
        /// </summary>
        /// <param name="problem">실패했을 때 사용자에게 보일 사유. 성공하면 null.</param>
        /// <returns>만든 바로 가기의 전체 경로. 실패하면 null.</returns>
        string? CreateShortcut(string targetPath, out string? problem);
    }
}
