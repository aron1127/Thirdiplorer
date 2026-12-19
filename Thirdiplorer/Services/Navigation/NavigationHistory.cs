using System.Collections.Generic;
using System.IO;

namespace Thirdiplorer.Services.Navigation
{
    /// <summary>
    /// 이동 히스토리(뒤로·앞으로). 웹 브라우저와 같은 방식이다 —
    /// 커서(<see cref="_index"/>) 하나로 현재 위치를 잡고, 새 이동이 들어오면
    /// 커서 뒤쪽 기록을 잘라낸 다음 덧붙인다.
    /// </summary>
    public sealed class NavigationHistory
    {
        private readonly List<DirectoryInfo> _entries = new List<DirectoryInfo>();

        private int _index = -1;

        /// <summary>지금 보고 있는 폴더. 비어 있으면 null.</summary>
        public DirectoryInfo? Current
        {
            get { return _index >= 0 && _index < _entries.Count ? _entries[_index] : null; }
        }

        public bool CanGoBack
        {
            get { return _index > 0; }
        }

        public bool CanGoForward
        {
            get { return _index >= 0 && _index < _entries.Count - 1; }
        }

        /// <summary>이동을 기록한다. 커서보다 뒤에 있던 기록은 버린다.</summary>
        public void Save(DirectoryInfo directory)
        {
            int keep = _index + 1;

            if (keep < _entries.Count)
                _entries.RemoveRange(keep, _entries.Count - keep);

            _entries.Add(directory);
            _index = _entries.Count - 1;
        }

        /// <summary>뒤로 갈 곳. 갈 수 없으면 null.</summary>
        public DirectoryInfo? Back()
        {
            if (!CanGoBack)
                return null;

            _index--;

            return _entries[_index];
        }

        /// <summary>앞으로 갈 곳. 갈 수 없으면 null.</summary>
        public DirectoryInfo? Forward()
        {
            if (!CanGoForward)
                return null;

            _index++;

            return _entries[_index];
        }
    }
}
