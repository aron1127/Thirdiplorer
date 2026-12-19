using CommunityToolkit.Mvvm.ComponentModel;
using Thirdiplorer.Models;

namespace Thirdiplorer.ViewModels
{
    /// <summary>
    /// 목록 하나의 정렬 상태(기준과 방향). 열 머리글이나 정렬 버튼을 누를 때의 규칙 —
    /// 같은 기준을 다시 고르면 방향을 뒤집고, 다른 기준을 고르면 오름차순부터 — 을 한곳에 둔다.
    /// 파일 목록(일반 폴더용 · 다운로드 폴더용)과 FTP 목록이 하나씩 든다.
    /// </summary>
    public sealed partial class SortState : ObservableObject
    {
        public SortState(SortField field, bool ascending)
        {
            _field = field;
            _ascending = ascending;
        }

        [ObservableProperty]
        private SortField _field;

        [ObservableProperty]
        private bool _ascending;

        /// <summary>그 기준을 눌렀다. <see cref="SortField.None"/>은 무시한다.</summary>
        public void Toggle(SortField field)
        {
            if (field == SortField.None)
                return;

            if (Field == field)
            {
                Ascending = !Ascending;
            }
            else
            {
                Field = field;
                Ascending = true;
            }
        }

        /// <summary>
        /// 저장된 값으로 되돌린다. 기준이 <see cref="SortField.None"/>이면(한 번도 고르지 않은 옛 설정) 지금 값을 그대로 둔다.
        /// </summary>
        public void Restore(SortField field, bool ascending)
        {
            if (field == SortField.None)
                return;

            Field = field;
            Ascending = ascending;
        }
    }
}
