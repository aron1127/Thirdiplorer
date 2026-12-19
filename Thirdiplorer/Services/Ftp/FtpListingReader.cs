using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentFTP;
using Thirdiplorer.Models;

namespace Thirdiplorer.Services.Ftp
{
    /// <summary>서버 목록을 읽어 <see cref="FtpEntry"/>로 바꾼다. 스레드 풀에서 부른다.</summary>
    internal static class FtpListingReader
    {
        public static async Task<List<FtpEntry>> ReadAsync(AsyncFtpClient client, string path, CancellationToken cancellationToken)
        {
            List<FtpEntry> entries = new List<FtpEntry>();

            foreach (FtpListItem item in await client.GetListing(path, cancellationToken))
            {
                // 폴더와 파일만 올린다(링크 등은 다루지 않는다).
                if (item.Type != FtpObjectType.Directory && item.Type != FtpObjectType.File)
                    continue;

                bool isDirectory = item.Type == FtpObjectType.Directory;

                entries.Add(new FtpEntry
                {
                    Name = item.Name,
                    Kind = isDirectory ? FileEntryKind.Directory : FileEntryKind.File,
                    FullPath = item.FullName,
                    SizeBytes = isDirectory ? (long?)null : item.Size,

                    // 서버가 시각을 알려 주지 않으면 라이브러리가 최솟값을 넣어 둔다.
                    Modified = item.Modified == DateTime.MinValue ? (DateTime?)null : item.Modified
                });
            }

            return entries;
        }
    }
}
