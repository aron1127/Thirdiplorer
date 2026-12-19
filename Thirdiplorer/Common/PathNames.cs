using System;
using System.IO;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 경로 비교. Windows 파일 시스템은 대소문자를 가리지 않고, 같은 폴더도 끝의 구분자 유무로 문자열이 달라진다
    /// ("C:\a"와 "C:\a\"). 경로를 비교하는 곳은 모두 이것을 거쳐 같은 규칙을 쓴다.
    /// </summary>
    internal static class PathNames
    {
        /// <summary>두 경로가 같은 곳을 가리키는지. 경로로 볼 수 없는 문자열이면 false.</summary>
        public static bool AreSame(string? a, string? b)
        {
            string? left = Normalize(a);
            string? right = Normalize(b);

            return left != null && right != null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// <paramref name="path"/>가 <paramref name="ancestor"/> 자신이거나 그 아래인지.
        /// 이름의 앞부분만 같은 형제("C:\ab"와 "C:\a")는 아래로 보지 않는다.
        /// </summary>
        public static bool IsSameOrUnder(string? ancestor, string? path)
        {
            string? root = Normalize(ancestor);
            string? target = Normalize(path);

            if (root == null || target == null)
                return false;

            if (string.Equals(root, target, StringComparison.OrdinalIgnoreCase))
                return true;

            // 드라이브 루트("C:\")는 정규화한 뒤에도 끝의 구분자가 남는다.
            string prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;

            return target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 두 경로가 같은 드라이브(또는 같은 네트워크 공유)에 있는지. 같으면 이동은 이름만 바꾸는 일이고, 다르면 복사한 뒤 원본을 지운다.
        /// 끌어다 놓을 때 "이동이 기본인가 복사가 기본인가"도 이것으로 가린다(Windows 탐색기와 같다). 경로로 볼 수 없으면 false.
        /// </summary>
        public static bool HaveSameRoot(string? a, string? b)
        {
            string? left = Normalize(a);
            string? right = Normalize(b);

            return left != null && right != null
                && string.Equals(Path.GetPathRoot(left), Path.GetPathRoot(right), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>절대 경로로 풀고 끝의 구분자를 뗀다(드라이브 루트는 남는다). 경로가 아니면 null.</summary>
        public static string? Normalize(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            try
            {
                return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                return null;
            }
        }
    }
}
