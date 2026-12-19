using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Thirdiplorer.Models;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>파일 목록 줄의 셸 아이콘을 꺼낸다. 목록을 먼저 보이고 아이콘은 뒤따라 채우기 위해 따로 둔다.</summary>
    public interface IFileIconService
    {
        /// <summary>
        /// 항목들의 아이콘을 백그라운드(STA)에서 꺼내 몇 개씩 묶어 <paramref name="progress"/>로 보낸다.
        /// 꺼내지 못한 항목은 보내지 않는다. 취소되면 <see cref="OperationCanceledException"/>이 난다.
        /// </summary>
        Task LoadIconsAsync(
            IReadOnlyList<FileListEntry> entries,
            IProgress<IReadOnlyList<KeyValuePair<FileListEntry, BitmapSource>>> progress,
            CancellationToken cancellationToken);
    }
}
