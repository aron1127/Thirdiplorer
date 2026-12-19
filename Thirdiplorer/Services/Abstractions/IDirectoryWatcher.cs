using System;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>
    /// 지금 보고 있는 폴더가 바깥에서(다른 프로그램 · Windows 탐색기) 바뀌었는지 지켜본다.
    /// 바뀌면 <see cref="Changed"/>로 알리고, 목록을 다시 읽는 일은 받는 쪽이 한다.
    /// </summary>
    public interface IDirectoryWatcher
    {
        /// <summary>
        /// 지켜보던 폴더에 항목이 생기거나 · 사라지거나 · 이름이 바뀌었다. <see cref="Watch"/>를 처음 부른 스레드에서 난다.
        /// 이미 있는 파일의 내용만 바뀐 것은 알리지 않는다.
        /// </summary>
        event EventHandler? Changed;

        /// <summary>
        /// 그 폴더를 지켜보기 시작한다(앞의 폴더는 그만 본다). 같은 폴더로 다시 부르면 "지금 상태를 방금 읽었다"는 뜻이라
        /// 그때까지의 변경은 알리지 않는다 — 목록을 읽을 때마다 부른다. null이면 지켜보지 않는다.
        /// </summary>
        void Watch(string? directoryPath);
    }
}
