using System;
using System.Collections.Generic;
using System.IO;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Settings;

namespace Thirdiplorer.Services.FileSystem
{
    /// <summary>
    /// 목록에 무엇을 올릴지 정하는 규칙(숨김 · 폴더/파일 표시 · 확장자 필터)의 한 시점 사본.
    /// 폴더 목록(<see cref="DirectoryListingService"/>)과 검색(<see cref="FileSearchService"/>)이 같은 규칙을 쓴다 —
    /// 따로 두면 한쪽만 고쳐져 목록에서 보이지 않는 항목이 검색 결과에는 나오는 식으로 어긋난다.
    ///
    /// 설정은 UI 스레드가 바꾸고 읽기는 스레드 풀에서 돈다. 읽기를 시작할 때 <see cref="From"/>으로 떠 가면
    /// 도중에 설정이 바뀌어도 한 번의 읽기는 같은 규칙으로 끝난다.
    /// </summary>
    internal sealed class ListingRules
    {
        private ListingRules(bool showHiddenFiles, ListVisibility visibility, string[]? extensions)
        {
            ShowHiddenFiles = showHiddenFiles;
            Visibility = visibility;
            Extensions = extensions;
        }

        public bool ShowHiddenFiles { get; }

        public ListVisibility Visibility { get; }

        /// <summary>확장자 필터가 꺼져 있으면 null. 켜져 있으면 그 시점의 확장자 사본.</summary>
        public string[]? Extensions { get; }

        /// <summary>지금 설정을 떠 간다. UI 스레드에서 부른다.</summary>
        public static ListingRules From(AppSettings settings)
        {
            string[]? extensions = settings.ExtensionFilter.IsActive
                ? new List<string>(settings.ExtensionFilter.Extensions).ToArray()
                : null;

            return new ListingRules(settings.ShowHiddenFiles, settings.ListVisibility, extensions);
        }

        /// <summary>그 확장자의 파일을 올릴지. 필터가 꺼져 있으면 모두 올린다.</summary>
        public bool AcceptsExtension(string extension)
        {
            return Extensions == null || ExtensionFilter.Contains(Extensions, extension);
        }

        /// <summary>숨김 규칙을 적용해 파일의 행을 만든다. 숨겨야 할 항목이거나 읽을 수 없으면 null.</summary>
        public FileListEntry? TryCreateEntry(FileInfo file)
        {
            return TryCreateEntry(file, () => FileListEntry.FromFile(file));
        }

        /// <summary>숨김 규칙을 적용해 폴더의 행을 만든다. 숨겨야 할 항목이거나 읽을 수 없으면 null.</summary>
        public FileListEntry? TryCreateEntry(DirectoryInfo directory)
        {
            return TryCreateEntry(directory, () => FileListEntry.FromDirectory(directory));
        }

        /// <summary>설정상 보이는 항목인지. 읽을 수 없는 항목은 보이지 않는 것으로 본다.</summary>
        public bool IsVisible(FileSystemInfo item)
        {
            bool? hidden = IsHidden(item);

            return hidden != null && (!hidden.Value || ShowHiddenFiles);
        }

        /// <summary>폴더 안의 파일. 읽을 수 없는 폴더면 빈 배열(그 폴더만 건너뛴다).</summary>
        public static FileInfo[] GetFiles(DirectoryInfo directory)
        {
            try
            {
                return directory.GetFiles();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppLog.Trace(ex);

                return Array.Empty<FileInfo>();
            }
        }

        /// <summary>폴더 안의 하위 폴더. 읽을 수 없는 폴더면 빈 배열.</summary>
        public static DirectoryInfo[] GetDirectories(DirectoryInfo directory)
        {
            try
            {
                return directory.GetDirectories();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppLog.Trace(ex);

                return Array.Empty<DirectoryInfo>();
            }
        }

        private FileListEntry? TryCreateEntry(FileSystemInfo item, Func<FileListEntry> factory)
        {
            bool? hidden = IsHidden(item);

            if (hidden == null || (hidden.Value && !ShowHiddenFiles))
                return null;

            try
            {
                FileListEntry entry = factory();
                entry.IsHidden = hidden.Value;

                return entry;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // 열거한 뒤 사라졌거나 접근이 막힌 항목. 목록 전체를 잃는 대신 이 항목만 건너뛴다.
                AppLog.Trace(ex);

                return null;
            }
        }

        /// <summary>숨김 특성이 있는지. 읽을 수 없으면 null.</summary>
        private static bool? IsHidden(FileSystemInfo item)
        {
            try
            {
                return item.Attributes.HasFlag(FileAttributes.Hidden);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppLog.Trace(ex);

                return null;
            }
        }
    }
}
