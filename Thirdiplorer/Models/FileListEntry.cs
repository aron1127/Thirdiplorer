using System;
using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Thirdiplorer.Common;

namespace Thirdiplorer.Models
{
    /// <summary>
    /// 파일 목록의 한 줄.
    ///
    /// 정렬은 원래 값(<see cref="Modified"/>, <see cref="SizeBytes"/>, <see cref="Kind"/>)으로 하고,
    /// 화면에는 그 값에서 파생한 문자열(<see cref="Date"/>, <see cref="Type"/>, <see cref="Size"/>)을 보인다.
    /// 문자열로 정렬하면 "9KB"가 "10MB"보다 뒤에 오는 식으로 사전순이 되기 때문이다.
    ///
    /// 아이콘은 목록이 뜬 뒤에 채워지므로 <see cref="Icon"/>만 변경을 알린다.
    /// </summary>
    public sealed class FileListEntry : ObservableObject, IEntryRow
    {
        private BitmapSource? _icon;

        private FileListEntry(FileSystemInfo info, FileEntryKind kind)
        {
            Info = info;
            Kind = kind;
            Name = info.Name;
            Modified = info.LastWriteTime;
        }

        /// <summary>이 줄이 가리키는 파일 또는 폴더.</summary>
        public FileSystemInfo Info { get; }

        /// <summary>목록 아이콘. 아직 꺼내지 않았거나 셸에서 꺼내지 못하면 null이다.</summary>
        public BitmapSource? Icon
        {
            get { return _icon; }
            set { SetProperty(ref _icon, value); }
        }

        public string Name { get; }

        public FileEntryKind Kind { get; }

        /// <summary>앞의 점을 포함한 확장자(".txt"). 폴더면 null.</summary>
        public string? Extension { get; private set; }

        public DateTime Modified { get; }

        /// <summary>정렬용(<see cref="IEntryRow"/>). 파일 목록의 줄은 수정 시각을 늘 안다.</summary>
        DateTime? IEntryRow.Modified
        {
            get { return Modified; }
        }

        /// <summary>파일 크기(바이트). 폴더면 null이고, 그때 Size 열은 비워 둔다.</summary>
        public long? SizeBytes { get; private set; }

        /// <summary>숨김 특성이 있는지. 숨김 항목을 보이는 설정에서 흐리게 그린다.</summary>
        public bool IsHidden { get; set; }

        public string FullPath
        {
            get { return Info.FullName; }
        }

        // ---- 화면 표시용 (XAML DisplayMemberBinding이 이 이름을 쓴다) ----

        /// <summary>수정한 날짜와 시각("2024-01-31 14:05").</summary>
        public string Date
        {
            get { return EntryDisplay.Date(Modified); }
        }

        public string Type
        {
            get { return Kind == FileEntryKind.Directory ? "Directory" : EntryDisplay.FileTypeLabel(Extension); }
        }

        public string Size
        {
            get { return EntryDisplay.OptionalSize(SizeBytes); }
        }

        /// <summary>
        /// 이 항목이 들어 있는 폴더의 경로. 검색 결과처럼 여러 폴더의 항목이 섞인 목록에서 "어디에 있는 것인지"를 보인다.
        /// 드라이브 루트처럼 상위가 없으면 빈 문자열.
        /// </summary>
        public string Location
        {
            get { return Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(FullPath)) ?? string.Empty; }
        }

        public static FileListEntry FromDirectory(DirectoryInfo directory)
        {
            return new FileListEntry(directory, FileEntryKind.Directory);
        }

        public static FileListEntry FromFile(FileInfo file)
        {
            return new FileListEntry(file, FileEntryKind.File)
            {
                Extension = file.Extension,
                SizeBytes = file.Length
            };
        }
    }
}
