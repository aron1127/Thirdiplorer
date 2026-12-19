using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Tests.Support
{
    /// <summary>아이콘을 하나도 꺼내지 않는 아이콘 서비스. 목록 ViewModel을 창 없이 만들 때 쓴다.</summary>
    internal sealed class NullIconService : IFileIconService
    {
        public Task LoadIconsAsync(
            IReadOnlyList<FileListEntry> entries,
            IProgress<IReadOnlyList<KeyValuePair<FileListEntry, BitmapSource>>> progress,
            CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
