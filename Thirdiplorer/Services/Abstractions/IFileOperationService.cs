using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Models;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>
    /// 복사·이동·삭제·이름 변경·폴더 만들기. 화면도 안내창도 모르고 경로와 항목만 다룬다 —
    /// 결과와 실패 사유를 돌려주면 부른 쪽(ViewModel)이 사용자에게 알린다.
    /// 도중에 사용자의 답이 필요한 것은 덮어쓰기 확인 하나뿐이라 그것만 콜백으로 받는다.
    /// </summary>
    public interface IFileOperationService
    {
        /// <summary>선택 항목을 복사·이동 대기 목록의 줄로 바꾼다.</summary>
        IReadOnlyList<TransferEntry> Stage(IEnumerable<FileListEntry> selection);

        /// <summary>
        /// 대기 목록을 <paramref name="targetDirectory"/>로 복사한다.
        /// 백그라운드에서 돌고, 진행 상황은 <paramref name="progress"/>로 알린다.
        /// 취소되면 예외 없이 멈추고, 쓰던 파일은 지운 뒤 지금 항목과 남은 항목을 처리하지 못한 것으로 돌려준다.
        /// </summary>
        /// <param name="confirmOverwrite">
        /// 대상에 같은 이름이 있을 때 덮어쓸지(폴더면 합칠지) 묻는다. 인자는 이름과 그 뒤에 남은 항목 수, 덮어쓰면 true.
        /// <b>복사를 수행하는 스레드에서 불린다</b> — 창을 띄우는 구현은 스스로 UI 스레드로 넘어가야 한다.
        /// </param>
        Task<TransferResult> CopyAsync(IReadOnlyList<TransferEntry> entries, string targetDirectory, Func<string, int, bool> confirmOverwrite, IProgress<TransferProgress>? progress, CancellationToken cancellationToken = default);

        /// <summary>대기 목록을 <paramref name="targetDirectory"/>로 이동한다. 그 밖에는 복사와 같다.</summary>
        Task<TransferResult> MoveAsync(IReadOnlyList<TransferEntry> entries, string targetDirectory, Func<string, int, bool> confirmOverwrite, IProgress<TransferProgress>? progress, CancellationToken cancellationToken = default);

        /// <summary>
        /// 파일·폴더를 휴지통으로 보낸다(확인은 부르는 쪽이 받는다).
        /// 셸 호출이라 STA 스레드에서 돈다.
        /// </summary>
        Task<DeleteResult> RecycleAsync(IReadOnlyList<FileSystemInfo> targets);

        /// <summary>
        /// 파일·폴더를 휴지통을 거치지 않고 지운다. <b>되돌릴 수 없다</b> — 확인은 부르는 쪽이 받는다.
        /// 폴더 안의 연결(정션 · 심볼릭 링크)은 따라 들어가지 않고 연결만 지운다. 못 지운 것은 사유와 함께 돌려주고 나머지를 이어간다.
        /// 취소되면 그때까지 지운 것은 그대로 두고 멈춘다.
        /// </summary>
        Task<DeleteResult> DeleteAsync(IReadOnlyList<FileSystemInfo> targets, CancellationToken cancellationToken = default);

        /// <summary>
        /// 이름을 바꾼다. 성공하면 null, 실패하면 사용자에게 보일 사유.
        /// 이름으로 쓸 수 있는 문자열인지는 부르는 쪽이 먼저 확인한다(<c>WindowsNames.Problem</c>).
        /// </summary>
        string? Rename(FileSystemInfo target, string newName);

        /// <summary>폴더를 만든다. 성공하면 null, 같은 이름이 있거나 실패하면 사용자에게 보일 사유.</summary>
        string? CreateDirectory(string parentPath, string name);
    }
}
