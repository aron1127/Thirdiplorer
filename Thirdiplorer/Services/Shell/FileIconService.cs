using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Services.Shell
{
    /// <summary>
    /// 파일 목록 아이콘.
    ///
    /// 대부분의 파일은 아이콘이 확장자로만 정해지므로 확장자마다 한 번만 꺼내 나눠 쓴다
    /// (<see cref="ShellIconProvider"/>가 얼려서 주므로 여러 줄 · 여러 스레드가 같은 그림을 써도 된다).
    /// 파일마다 그림이 다른 형식(<see cref="PerFileExtensions"/>)과 폴더(desktop.ini로 바꿀 수 있다)만 하나씩 꺼낸다.
    /// </summary>
    public sealed class FileIconService : IFileIconService
    {
        /// <summary>한 번에 UI 스레드로 보내는 아이콘 수. 너무 잘면 알림이 많고, 너무 크면 첫 아이콘이 늦게 뜬다.</summary>
        private const int BatchSize = 64;

        /// <summary>파일 자신이 아이콘을 담고 있거나 가리키는 형식.</summary>
        private static readonly HashSet<string> PerFileExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".exe", ".ico", ".lnk", ".url", ".cur", ".ani", ".scr"
        };

        /// <summary>확장자 → 아이콘. 꺼내지 못한 확장자는 null로 기억해 다시 묻지 않는다.</summary>
        private readonly ConcurrentDictionary<string, BitmapSource?> _byExtension =
            new ConcurrentDictionary<string, BitmapSource?>(StringComparer.OrdinalIgnoreCase);

        public Task LoadIconsAsync(
            IReadOnlyList<FileListEntry> entries,
            IProgress<IReadOnlyList<KeyValuePair<FileListEntry, BitmapSource>>> progress,
            CancellationToken cancellationToken)
        {
            // 셸 아이콘 일부는 MTA 스레드에서 일반 아이콘으로 떨어지므로 STA 스레드에서 꺼낸다.
            return StaTask.Run(() =>
            {
                List<KeyValuePair<FileListEntry, BitmapSource>> batch = new List<KeyValuePair<FileListEntry, BitmapSource>>(BatchSize);

                foreach (FileListEntry entry in entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    BitmapSource? icon = GetIcon(entry);

                    if (icon == null)
                        continue;

                    batch.Add(new KeyValuePair<FileListEntry, BitmapSource>(entry, icon));

                    if (batch.Count == BatchSize)
                    {
                        progress.Report(batch);
                        batch = new List<KeyValuePair<FileListEntry, BitmapSource>>(BatchSize);
                    }
                }

                if (batch.Count > 0)
                    progress.Report(batch);

                return true;
            });
        }

        private BitmapSource? GetIcon(FileListEntry entry)
        {
            if (entry.Kind == FileEntryKind.Directory)
                return ShellIconProvider.GetDirectoryIcon(entry.FullPath);

            string extension = entry.Extension ?? string.Empty;

            if (PerFileExtensions.Contains(extension))
                return ShellIconProvider.GetFileIcon(entry.FullPath);

            return _byExtension.GetOrAdd(extension, ShellIconProvider.GetExtensionIcon);
        }
    }
}
