using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Models;

namespace Thirdiplorer.ViewModels.Explorer
{
    /// <summary>
    /// 복사·이동 대기 목록. Copy State / Move State 패널이 <see cref="Entries"/>를 그대로 보여주고,
    /// 패널의 오른쪽 버튼 메뉴 · Delete 키로 항목을 빼거나 비운다.
    /// </summary>
    public sealed partial class TransferQueue
    {
        public ObservableCollection<TransferEntry> Entries { get; } = new ObservableCollection<TransferEntry>();

        /// <summary>목록을 통째로 갈아 끼운다. 바인딩이 유지되도록 같은 컬렉션을 비우고 다시 채운다.</summary>
        public void Set(IEnumerable<TransferEntry> entries)
        {
            Entries.Clear();

            foreach (TransferEntry entry in entries)
            {
                Entries.Add(entry);
            }
        }

        /// <summary>
        /// 복사·이동이 끝났을 때 처리된 항목만 덜어낸다(<paramref name="pending"/> 가운데 <paramref name="remaining"/>에 없는 것).
        /// 목록을 통째로 갈아 끼우지 않으므로, 도는 동안 사용자가 뺀 항목이 되살아나거나 새로 담은 항목이 사라지지 않는다.
        /// </summary>
        public void RemoveProcessed(IReadOnlyList<TransferEntry> pending, IReadOnlyList<TransferEntry> remaining)
        {
            // TransferEntry는 값 비교를 하지 않으므로 같은 줄(참조)만 가린다. 같은 파일을 다시 담은 줄은 다른 줄이다.
            HashSet<TransferEntry> left = new HashSet<TransferEntry>(remaining);

            foreach (TransferEntry entry in pending)
            {
                if (!left.Contains(entry))
                    Entries.Remove(entry);
            }
        }

        /// <summary>고른 줄들을 뺀다. 인자는 ListView의 <c>SelectedItems</c>다.</summary>
        [RelayCommand]
        private void Remove(IList? selected)
        {
            if (selected == null || selected.Count == 0)
                return;

            // SelectedItems는 지우는 동안 함께 줄어드므로 사본을 뜬다.
            List<TransferEntry> targets = new List<TransferEntry>();

            foreach (object item in selected)
            {
                if (item is TransferEntry entry)
                    targets.Add(entry);
            }

            foreach (TransferEntry entry in targets)
            {
                Entries.Remove(entry);
            }
        }

        [RelayCommand]
        private void Clear()
        {
            Entries.Clear();
        }
    }
}
