using System;
using System.Collections.Generic;

namespace Thirdiplorer.Services.Settings
{
    /// <summary>
    /// 확장자 필터. 확장자가 하나라도 들어 있으면 켜진 것이고, 목록에는 그 확장자의 파일만 남는다.
    /// 켜짐 여부를 따로 들고 있지 않으므로 목록과 상태가 어긋날 수 없다. 대소문자는 구분하지 않는다.
    /// </summary>
    public sealed class ExtensionFilter
    {
        private readonly List<string> _extensions = new List<string>();

        /// <summary>필터를 적용 중인지.</summary>
        public bool IsActive
        {
            get { return _extensions.Count > 0; }
        }

        /// <summary>지금 걸려 있는 확장자들.</summary>
        public IReadOnlyList<string> Extensions
        {
            get { return _extensions; }
        }

        /// <summary>확장자를 넣는다. 이미 있으면 아무 일도 하지 않는다.</summary>
        public void Add(string extension)
        {
            if (string.IsNullOrWhiteSpace(extension) || Contains(_extensions, extension))
                return;

            _extensions.Add(extension);
        }

        /// <summary>확장자를 뺀다. 마지막 하나를 빼면 필터가 꺼진다.</summary>
        public void Remove(string extension)
        {
            _extensions.RemoveAll(item => string.Equals(item, extension, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 확장자 판정 규칙. 목록 읽기는 백그라운드에서 돌기 때문에 이 객체 대신
        /// 시작할 때 뜬 사본을 넘기므로 판정만 static으로 공유한다.
        /// </summary>
        public static bool Contains(IEnumerable<string> extensions, string extension)
        {
            foreach (string item in extensions)
            {
                if (string.Equals(item, extension, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}
