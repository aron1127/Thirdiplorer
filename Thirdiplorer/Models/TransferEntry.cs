using System.IO;
using Thirdiplorer.Common;

namespace Thirdiplorer.Models
{
    /// <summary>복사·이동 대기 목록(Copy State / Move State)의 한 줄.</summary>
    public sealed class TransferEntry
    {
        public string Name { get; set; } = string.Empty;

        public FileEntryKind Kind { get; set; }

        /// <summary>앞의 점을 포함한 확장자(".txt"). 폴더면 null.</summary>
        public string? Extension { get; set; }

        public string FullPath { get; set; } = string.Empty;

        /// <summary>화면 표시용. XAML의 DisplayMemberBinding이 이 이름을 쓴다.</summary>
        public string Type
        {
            get { return Kind == FileEntryKind.Directory ? "Directory" : EntryDisplay.FileTypeLabel(Extension); }
        }

        /// <summary>
        /// 경로만 아는 항목(Windows 클립보드에서 온 것 · 끌어다 놓은 것)을 대기 목록의 줄로 바꾼다.
        /// 지금 그 경로에 폴더가 있으면 폴더, 아니면 파일로 본다 — 사라진 경로는 옮길 때 "원본이 없습니다"로 걸러진다.
        /// </summary>
        public static TransferEntry FromPath(string path)
        {
            string trimmed = Path.TrimEndingDirectorySeparator(path);
            bool isDirectory = Directory.Exists(path);

            return new TransferEntry
            {
                Name = Path.GetFileName(trimmed),
                Kind = isDirectory ? FileEntryKind.Directory : FileEntryKind.File,
                Extension = isDirectory ? null : Path.GetExtension(trimmed),
                FullPath = path
            };
        }
    }
}
