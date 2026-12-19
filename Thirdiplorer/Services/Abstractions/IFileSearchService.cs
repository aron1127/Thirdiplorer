using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Models;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>파일 · 폴더 이름 검색.</summary>
    public interface IFileSearchService
    {
        /// <summary>
        /// <paramref name="directoryPath"/>에서 이름에 <paramref name="keyword"/>가 맞는 파일과 폴더를 찾는다.
        /// 일치 방식(접두어/부분)과 하위 폴더 포함 여부는 설정을 따르고, 대소문자는 구분하지 않는다.
        /// 숨김 항목은 숨김 표시 설정을 따르며, 설정이 꺼져 있으면 숨긴 폴더 안으로 들어가지 않는다.
        /// 폴더/파일 표시와 확장자 필터도 폴더 목록과 같이 적용한다.
        ///
        /// 백그라운드에서 훑는다. 취소되면 <see cref="System.OperationCanceledException"/>이 난다.
        /// </summary>
        Task<IReadOnlyList<FileListEntry>> SearchAsync(string directoryPath, string keyword, CancellationToken cancellationToken);
    }
}
