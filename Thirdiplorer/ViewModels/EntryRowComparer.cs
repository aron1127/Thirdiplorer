using System;
using System.Collections;
using System.Collections.Generic;
using Thirdiplorer.Common;
using Thirdiplorer.Models;

namespace Thirdiplorer.ViewModels
{
    /// <summary>
    /// 목록의 정렬 순서. 파일 목록은 <c>ListCollectionView.CustomSort</c>에 넣고
    /// (SortDescription은 줄마다 리플렉션으로 값을 꺼내 큰 폴더에서 느리다), FTP 목록은 읽어 온 줄을 이것으로 정렬해 올린다.
    ///
    /// Windows 탐색기처럼 방향과 관계없이 폴더를 먼저 둔다. 기준 값이 같으면 이름의 자연 정렬로 가른다.
    /// </summary>
    public sealed class EntryRowComparer : IComparer, IComparer<IEntryRow>
    {
        private readonly SortField _field;
        private readonly int _direction;

        public EntryRowComparer(SortField field, bool ascending)
        {
            _field = field;
            _direction = ascending ? 1 : -1;
        }

        public int Compare(object? x, object? y)
        {
            return Compare(x as IEntryRow, y as IEntryRow);
        }

        public int Compare(IEntryRow? x, IEntryRow? y)
        {
            if (ReferenceEquals(x, y))
                return 0;
            if (x == null)
                return -1;
            if (y == null)
                return 1;

            bool xIsDirectory = x.Kind == FileEntryKind.Directory;
            bool yIsDirectory = y.Kind == FileEntryKind.Directory;

            if (xIsDirectory != yIsDirectory)
                return xIsDirectory ? -1 : 1;

            int result = CompareField(x, y) * _direction;

            if (result != 0)
                return result;

            result = NaturalStringComparer.Instance.Compare(x.Name, y.Name);

            // 이름까지 같은 것은 검색 결과처럼 여러 폴더를 합친 목록뿐이다. 순서가 흔들리지 않게 경로로 가른다.
            return result != 0 ? result : NaturalStringComparer.Instance.Compare(x.FullPath, y.FullPath);
        }

        private int CompareField(IEntryRow x, IEntryRow y)
        {
            switch (_field)
            {
                case SortField.Name:
                    return NaturalStringComparer.Instance.Compare(x.Name, y.Name);

                case SortField.Modified:
                    return Nullable.Compare(x.Modified, y.Modified);

                case SortField.Size:
                    return Nullable.Compare(x.SizeBytes, y.SizeBytes);

                case SortField.Kind:
                    return string.Compare(x.Extension, y.Extension, StringComparison.OrdinalIgnoreCase);

                default:
                    return 0;
            }
        }
    }
}
