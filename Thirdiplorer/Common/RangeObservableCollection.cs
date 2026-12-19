using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 내용을 한꺼번에 갈아 끼울 수 있는 <see cref="ObservableCollection{T}"/>.
    /// 한 줄씩 Add하면 줄마다 알림이 나가고, 정렬된 보기는 그때마다 다시 자리를 찾아 큰 폴더에서 느려진다.
    /// </summary>
    public sealed class RangeObservableCollection<T> : ObservableCollection<T>
    {
        /// <summary>내용을 <paramref name="items"/>로 바꾸고 Reset을 한 번만 알린다.</summary>
        public void ReplaceAll(IEnumerable<T> items)
        {
            CheckReentrancy();

            Items.Clear();

            foreach (T item in items)
            {
                Items.Add(item);
            }

            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
    }
}
