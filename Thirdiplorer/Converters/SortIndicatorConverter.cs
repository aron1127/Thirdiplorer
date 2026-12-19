using System;
using System.Globalization;
using System.Windows.Data;
using Thirdiplorer.Models;

namespace Thirdiplorer.Converters
{
    /// <summary>
    /// 열 머리글의 정렬 표시. 값은 순서대로 (그 열의 정렬 기준, 지금 정렬 기준, 오름차순인지)이다.
    /// 그 열로 정렬 중이면 "▲"(오름차순)/"▼"(내림차순), 아니면 빈 문자열을 돌려준다.
    /// </summary>
    public sealed class SortIndicatorConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
        {
            if (values.Length < 3 ||
                !(values[0] is SortField column) || column == SortField.None ||
                !(values[1] is SortField current) || current != column ||
                !(values[2] is bool ascending))
            {
                return string.Empty;
            }

            return ascending ? "▲" : "▼";
        }

        public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
