using System;
using System.Collections.Generic;
using System.IO;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// Windows에서 파일 · 폴더 이름으로 쓸 수 있는지. 이름 바꾸기 · 새 폴더(입력한 이름)와
    /// FTP 내려받기(서버의 이름 — 서버는 <c>:</c> <c>?</c> 같은 문자를 허용한다)가 같은 규칙을 쓴다.
    /// </summary>
    internal static class WindowsNames
    {
        /// <summary>Windows가 장치 이름으로 예약해 둔 이름. 파일·폴더 이름으로 쓸 수 없다.</summary>
        private static readonly HashSet<string> ReservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        /// <summary>쓸 수 없는 이름이면 그 이유(안내 문장), 쓸 수 있으면 null.</summary>
        public static string? Problem(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "이름을 입력하여 주십시오.";

            // "."과 ".."은 금지 문자가 아니어서 아래 검사를 통과한다. Path.Combine이 상위 폴더를 가리키게 된다.
            if (name == "." || name == "..")
                return "그 이름은 쓸 수 없습니다.";

            // GetInvalidFileNameChars는 경로 구분자 \ 와 / 도 포함하므로 경로 이탈이 함께 막힌다.
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return "이름에 \\ / : * ? \" < > | 는 쓸 수 없습니다.";

            // Windows가 끝의 점과 공백을 조용히 떼어내므로, 입력한 이름과 실제 이름이 달라진다.
            if (name.EndsWith(".", StringComparison.Ordinal) || name != name.TrimEnd())
                return "이름은 점이나 공백으로 끝날 수 없습니다.";

            int dot = name.IndexOf('.');
            string baseName = dot >= 0 ? name.Substring(0, dot) : name;

            if (ReservedNames.Contains(baseName))
                return string.Format("\"{0}\"은(는) Windows가 예약한 이름이라 쓸 수 없습니다.", baseName);

            return null;
        }
    }
}
