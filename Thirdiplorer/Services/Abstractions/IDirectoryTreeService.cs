using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Models;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>폴더 트리에 올릴 하위 폴더를 읽는다.</summary>
    public interface IDirectoryTreeService
    {
        /// <summary>
        /// 그 폴더의 하위 폴더를 숨김 규칙에 맞춰 이름순(자연 정렬)으로 돌려준다.
        ///
        /// 백그라운드에서 읽는다. 숨김 설정은 부르는 스레드에서 한 번 떠 간다.
        /// 폴더 자체를 읽을 수 없으면 <see cref="System.UnauthorizedAccessException"/> 또는 <see cref="IOException"/>,
        /// 취소되면 <see cref="System.OperationCanceledException"/>이 난다.
        /// </summary>
        Task<IReadOnlyList<DirectoryTreeEntry>> ListSubfoldersAsync(DirectoryInfo directory, CancellationToken cancellationToken);
    }
}
