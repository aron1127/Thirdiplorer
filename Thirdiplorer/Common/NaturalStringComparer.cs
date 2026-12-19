using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// Windows 탐색기와 같은 이름 순서. 숫자는 값으로 비교해 "file2"가 "file10"보다 앞에 오고, 대소문자는 가리지 않는다.
    /// 트리와 파일 목록이 같은 순서를 쓰도록 셸의 비교 함수를 그대로 쓴다.
    /// </summary>
    internal sealed class NaturalStringComparer : IComparer<string?>
    {
        public static readonly NaturalStringComparer Instance = new NaturalStringComparer();

        private NaturalStringComparer()
        {
        }

        public int Compare(string? x, string? y)
        {
            if (ReferenceEquals(x, y))
                return 0;
            if (x == null)
                return -1;
            if (y == null)
                return 1;

            return StrCmpLogicalW(x, y);
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int StrCmpLogicalW(string psz1, string psz2);
    }
}
