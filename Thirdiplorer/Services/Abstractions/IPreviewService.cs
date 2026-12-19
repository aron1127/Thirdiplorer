using System.Collections.Generic;
using System.IO;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>미리보기 창 띄우기.</summary>
    public interface IPreviewService
    {
        /// <summary>
        /// 목록에서 Space를 눌렀을 때. 소리 파일(mp3·wav·flac)은 재생 창, 그림 파일은 보기 창, 글 파일은 읽기 창,
        /// 폴더는 정보 창을 연다. 미리보기가 없는 형식이면 아무것도 열지 않고 false를 돌려준다
        /// (파일을 읽다 실패한 것은 안내한 뒤 true다).
        /// </summary>
        /// <param name="target">미리 볼 항목.</param>
        /// <param name="siblings">
        /// <paramref name="target"/>이 든 목록의 항목들(화면에 보이는 순서). 그림 보기 창이 ←/→로 앞뒤 그림을 넘길 때 쓴다.
        /// </param>
        bool ShowPreview(FileSystemInfo target, IReadOnlyList<FileSystemInfo> siblings);

        /// <summary>트레이 아이콘 더블클릭으로 뜨는 시스템 정보 창.</summary>
        void ShowSystemInfo();
    }
}
