using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Models;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>폴더 하나를 읽어 파일 목록의 행들을 만든다.</summary>
    public interface IDirectoryListingService
    {
        /// <summary>
        /// 설정(숨김 표시 · 폴더/파일 표시 · 확장자 필터)을 적용해 그 폴더의 목록을 만든다.
        ///
        /// 백그라운드에서 읽는다. 설정 값은 부르는 스레드에서 한 번 떠 가므로 읽는 도중에
        /// 필터가 바뀌어도 한 번의 목록은 같은 규칙으로 만들어진다.
        /// 폴더 자체에 접근할 수 없으면 <see cref="System.UnauthorizedAccessException"/>,
        /// 취소되면 <see cref="System.OperationCanceledException"/>이 난다.
        /// </summary>
        Task<IReadOnlyList<FileListEntry>> ListAsync(DirectoryInfo directory, CancellationToken cancellationToken);
    }
}
