using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using Thirdiplorer.Models;

namespace Thirdiplorer.ViewModels.Manager
{
    /// <summary>
    /// 정렬 버튼 하나. 문구가 지금 상태를 그대로 말한다 — 고르지 않았으면 기준 이름만,
    /// 고른 기준이면 방향(▲ 오름차순 / ▼ 내림차순)까지. 종류 정렬은 방향 대신 "폴더 우선" / "파일 우선"이다.
    /// </summary>
    public sealed partial class SortOptionViewModel : ObservableObject
    {
        private readonly string _title;

        public SortOptionViewModel(SortField field, string title, ICommand sortBy)
        {
            Field = field;
            _title = title;
            SortCommand = sortBy;
            Label = Describe(field, title, false, true);
        }

        public SortField Field { get; }

        /// <summary>누르면 <see cref="ManagerToolsViewModel.SortByCommand"/>에 <see cref="Field"/>를 넘긴다.</summary>
        public ICommand SortCommand { get; }

        [ObservableProperty]
        private string _label = string.Empty;

        /// <summary>지금 적용된 정렬 기준인지. 버튼에 흰 테두리와 광채가 붙는다.</summary>
        [ObservableProperty]
        private bool _isActive;

        internal void Update(SortField current, bool ascending)
        {
            IsActive = current == Field;
            Label = Describe(Field, _title, IsActive, ascending);
        }

        internal static string Describe(SortField field, string title, bool active, bool ascending)
        {
            if (field == SortField.Kind)
                return active && !ascending ? "파일 우선" : title;

            if (!active)
                return title;

            return title + (ascending ? "  ▲ 오름차순" : "  ▼ 내림차순");
        }
    }
}
