using System;
using System.Globalization;
using Thirdiplorer.Models;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 목록 한 줄의 "종류"·"크기" 칸에 넣을 문자열을 만든다.
    /// FTP 목록은 확장자 없이 "File"이라고만 쓰므로 <see cref="FileTypeLabel"/>을 쓰지 않는다.
    /// </summary>
    internal static class EntryDisplay
    {
        /// <summary>파일의 종류 표시. "TXT File"처럼 쓰고, 확장자가 없으면 "File"이다.</summary>
        public static string FileTypeLabel(string? extension)
        {
            // ToUpper()가 아니라 ToUpperInvariant() — 현재 문화권을 타면 안 되는 표시 문자열이다
            // (터키어 로캘에서 "i"가 "İ"가 된다).
            string name = (extension ?? string.Empty).Trim('.').ToUpperInvariant();

            return name.Length == 0 ? "File" : name + " File";
        }

        /// <summary>
        /// 수정한 날짜와 시각("2024-01-31 14:05"). 같은 날 바뀐 파일도 구분되도록 시각까지 보인다.
        /// 모르면(FTP 서버가 알려 주지 않은 경우) 빈 칸으로 둔다. 파일 목록과 FTP 목록이 같은 모양을 쓴다.
        /// </summary>
        public static string Date(DateTime? modified)
        {
            return modified.HasValue ? modified.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : string.Empty;
        }

        /// <summary>크기 표시. 폴더처럼 크기가 없는 줄은 빈 칸으로 둔다.</summary>
        public static string OptionalSize(long? bytes)
        {
            return bytes.HasValue ? FileSizeFormatter.Format(bytes.Value) : string.Empty;
        }

        /// <summary>
        /// 표시줄의 진행 한 줄. 예: "복사 중 3/10  photo.jpg  42%".
        /// 백분율은 작업 전체의 것이다(진행 막대와 같은 값). 전체 크기를 모르면 지금 쓰고 있는 파일의 것을 보인다.
        /// </summary>
        public static string Progress(string verb, TransferProgress p)
        {
            string text = string.Format("{0} 중 {1}/{2}  {3}", verb, p.Completed + 1, p.Total, p.CurrentName);

            if (p.OverallBytesTotal > 0)
            {
                text += string.Format("  {0}%", (int)(p.Fraction * 100));
            }
            else if (p.BytesTotal > 0)
            {
                text += string.Format("  {0}%", p.BytesCompleted * 100 / p.BytesTotal);
            }

            return text;
        }
    }
}
