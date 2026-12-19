using System;
using System.IO;
using Thirdiplorer.Common;

namespace Thirdiplorer.Models
{
    /// <summary>
    /// FTP 목록의 한 줄. 선택 상태는 들고 있지 않다 — 가상화된 목록에서 줄마다 IsSelected를 묶으면
    /// 화면 밖 줄의 선택이 빠지므로, 파일 목록처럼 <c>SelectionChanged</c>로 ViewModel에 알린다.
    /// </summary>
    public sealed class FtpEntry : IEntryRow
    {
        public string Name { get; set; } = string.Empty;

        public FileEntryKind Kind { get; set; }

        public string FullPath { get; set; } = string.Empty;

        /// <summary>파일 크기(바이트). 폴더면 null이고, 그때 Size 열은 비워 둔다.</summary>
        public long? SizeBytes { get; set; }

        /// <summary>수정한 시각. 서버가 알려 주지 않으면 null이고, 그때 날짜 열은 비워 둔다.</summary>
        public DateTime? Modified { get; set; }

        /// <summary>앞의 점을 포함한 확장자(".txt"). 폴더면 null. 종류 순으로 정렬할 때 쓴다.</summary>
        public string? Extension
        {
            get { return Kind == FileEntryKind.Directory ? null : Path.GetExtension(Name); }
        }

        // ---- 화면 표시용 (XAML DisplayMemberBinding이 이 이름을 쓴다) ----

        /// <summary>FTP 목록은 확장자를 붙이지 않고 "File"이라고만 쓴다.</summary>
        public string Type
        {
            get { return Kind == FileEntryKind.Directory ? "Directory" : "File"; }
        }

        public string Size
        {
            get { return EntryDisplay.OptionalSize(SizeBytes); }
        }

        public string Date
        {
            get { return EntryDisplay.Date(Modified); }
        }
    }
}
