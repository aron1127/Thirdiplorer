using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Shell;

namespace Thirdiplorer.Converters
{
    /// <summary>
    /// 진행 막대를 보일지(bool)를 작업 표시줄 아이콘의 진행 상태로 바꾼다 — 참이면 초록 막대, 거짓이면 없음.
    /// 창을 가려 두거나 다른 일을 하는 동안에도 복사가 얼마나 됐는지 작업 표시줄에서 보인다.
    /// </summary>
    public sealed class TaskbarProgressConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            return value is bool visible && visible ? TaskbarItemProgressState.Normal : TaskbarItemProgressState.None;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
