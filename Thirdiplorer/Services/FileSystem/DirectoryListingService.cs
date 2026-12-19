using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.Settings;

namespace Thirdiplorer.Services.FileSystem
{
    /// <summary>
    /// 폴더 내용을 목록 행으로 바꾼다. 무엇을 올릴지는 <see cref="ListingRules"/>가 정한다(검색과 같은 규칙).
    /// 아이콘은 넣지 않는다 — 목록을 먼저 보이고 <see cref="IFileIconService"/>가 뒤따라 채운다.
    /// </summary>
    public sealed class DirectoryListingService : IDirectoryListingService
    {
        private readonly AppSettings _settings;

        public DirectoryListingService(AppSettings settings)
        {
            _settings = settings;
        }

        public Task<IReadOnlyList<FileListEntry>> ListAsync(DirectoryInfo directory, CancellationToken cancellationToken)
        {
            // 설정은 UI 스레드가 바꾼다. 읽는 도중 바뀌어도 한 번의 목록은 같은 규칙을 쓰도록 여기서 사본을 뜬다.
            ListingRules rules = ListingRules.From(_settings);

            return Task.Run<IReadOnlyList<FileListEntry>>(() => List(directory, rules, cancellationToken), cancellationToken);
        }

        private static IReadOnlyList<FileListEntry> List(DirectoryInfo directory, ListingRules rules, CancellationToken cancellationToken)
        {
            List<FileListEntry> entries = new List<FileListEntry>();

            // 폴더 자체에 접근할 수 없는 경우를 먼저 가려낸다. 아래 열거는 실패를 빈 목록으로 바꾸므로,
            // 여기서 던지지 않으면 권한이 없는 폴더가 빈 폴더와 똑같이 보인다.
            using (IEnumerator<FileSystemInfo> probe = directory.EnumerateFileSystemInfos().GetEnumerator())
            {
                probe.MoveNext();
            }

            if (rules.Visibility != ListVisibility.FilesOnly)
            {
                foreach (DirectoryInfo child in ListingRules.GetDirectories(directory))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    FileListEntry? entry = rules.TryCreateEntry(child);

                    if (entry != null)
                        entries.Add(entry);
                }
            }

            if (rules.Visibility != ListVisibility.FoldersOnly)
            {
                foreach (FileInfo file in ListingRules.GetFiles(directory))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!rules.AcceptsExtension(file.Extension))
                        continue;

                    FileListEntry? entry = rules.TryCreateEntry(file);

                    if (entry != null)
                        entries.Add(entry);
                }
            }

            return entries;
        }
    }
}
