using System.Collections.Generic;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>Windows 클립보드에 들어 있던 파일 목록.</summary>
    public sealed class ClipboardFiles
    {
        public ClipboardFiles(IReadOnlyList<string> paths, bool isMove)
        {
            Paths = paths;
            IsMove = isMove;
        }

        /// <summary>파일 · 폴더의 전체 경로.</summary>
        public IReadOnlyList<string> Paths { get; }

        /// <summary>잘라내기(Ctrl+X)로 올린 것인지. 거짓이면 복사다.</summary>
        public bool IsMove { get; }
    }

    /// <summary>
    /// 클립보드. ViewModel이 WPF 클립보드를 직접 만지지 않게 하는 경계다.
    ///
    /// 파일은 Windows 탐색기와 같은 형식으로 주고받는다 — 이 앱에서 복사한 것을 탐색기에 붙여넣을 수 있고,
    /// 탐색기에서 복사 · 잘라내기한 것을 이 앱에 붙여넣을 수 있다.
    /// </summary>
    public interface IClipboardService
    {
        /// <summary>글자를 클립보드에 넣는다. 다른 프로그램이 클립보드를 붙들고 있어 실패하면 false.</summary>
        bool TrySetText(string text);

        /// <summary>
        /// 파일 목록을 클립보드에 올린다. 실패해도(다른 프로그램이 붙들고 있음) 그때 클립보드에 있던 것을
        /// "이미 본 것"으로 친다 — 방금 담은 것 대신 옛 내용이 <see cref="TakeForeignFiles"/>로 나오지 않게 한다.
        /// </summary>
        /// <param name="move">잘라내기인지(붙여넣으면 옮겨진다).</param>
        bool TrySetFiles(IReadOnlyList<string> paths, bool move);

        /// <summary>
        /// <b>다른 프로그램이</b> 클립보드에 올린 파일 목록을 꺼낸다. 이 앱이 마지막으로 올리거나 꺼낸 뒤로
        /// 클립보드가 바뀌지 않았거나, 바뀌었어도 파일이 아니면 null이다. 꺼낸 것은 "이미 본 것"이 되어 다시 나오지 않는다.
        /// </summary>
        ClipboardFiles? TakeForeignFiles();

        /// <summary>
        /// 이동을 마친 뒤 부른다. 클립보드에 아직 그 파일 목록이 남아 있으면 비운다 — 옮겨서 이제 없는 파일을
        /// 다른 곳에 또 붙여넣으려 하지 않게 한다(Windows 탐색기도 잘라낸 것을 붙여넣으면 비운다).
        /// 그 사이 다른 것이 올라와 있으면 건드리지 않는다.
        /// </summary>
        void ClearFiles();
    }
}
