using System.Globalization;

namespace Thirdiplorer.Common
{
    /// <summary>바이트 크기를 화면 표시용 문자열로 바꾼다("512", "3.4KB", "1.9GB").</summary>
    internal static class FileSizeFormatter
    {
        private const long OneKB = 1L << 10;
        private const long OneMB = 1L << 20;
        private const long OneGB = 1L << 30;
        private const long OneTB = 1L << 40;

        /// <summary>
        /// 1KB 미만은 바이트 수("512B"), 그 이상은 알맞은 단위로 소수 첫째 자리까지 보인다.
        /// 단위를 늘 붙인다 — 숫자만 있으면 "4"가 4바이트인지 4KB인지 알 수 없다.
        /// </summary>
        public static string Format(long bytes)
        {
            if (bytes >= OneTB)
                return Scaled(bytes, OneTB, "TB");
            if (bytes >= OneGB)
                return Scaled(bytes, OneGB, "GB");
            if (bytes >= OneMB)
                return Scaled(bytes, OneMB, "MB");
            if (bytes >= OneKB)
                return Scaled(bytes, OneKB, "KB");

            return bytes.ToString(CultureInfo.InvariantCulture) + "B";
        }

        private static string Scaled(long bytes, long unit, string suffix)
        {
            return ((double)bytes / unit).ToString("0.#", CultureInfo.InvariantCulture) + suffix;
        }
    }
}
