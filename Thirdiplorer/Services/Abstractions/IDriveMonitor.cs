using System;
using System.Collections.Generic;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>준비된 드라이브 목록을 지켜본다. 이동식 드라이브를 꽂거나 빼면 알린다.</summary>
    public interface IDriveMonitor
    {
        /// <summary>지금 준비된 드라이브의 루트 경로("C:\")들. 이름순이다. 첫 읽기가 끝나기 전에는 비어 있을 수 있다.</summary>
        IReadOnlyList<string> ReadyDrives { get; }

        /// <summary><see cref="ReadyDrives"/>가 바뀌었을 때. <see cref="Start"/>를 부른 스레드에서 난다.</summary>
        event EventHandler? DrivesChanged;

        /// <summary>지켜보기를 시작한다. 두 번째부터는 아무 일도 하지 않는다.</summary>
        void Start();
    }
}
