using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Thirdiplorer.ViewModels;

namespace Thirdiplorer.Converters
{
    /// <summary>
    /// 지금 화면이 <c>ConverterParameter</c>에 적힌 화면 중 하나면 보이고, 아니면 숨긴다.
    ///
    /// 파라미터는 쉼표로 여러 개를 적을 수 있다 — 파일 목록처럼 두 화면에서 함께 쓰는 것이 있다
    /// (<c>"Explorer,Sharing"</c>).
    ///
    /// <b>Collapsed가 아니라 Hidden을 돌려준다.</b> 숨긴 패널도 자리를 차지해야 옆 요소들의 배치가 유지된다.
    /// </summary>
    public sealed class ScreenVisibilityConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (!(value is ShellScreen current) || parameter == null)
                return Visibility.Hidden;

            // ConverterParameter는 XAML 문자열('Explorer,Sharing')이라 ToString()이 null일 수 없다.
            foreach (string name in parameter.ToString()!.Split(','))
            {
                if (string.Equals(name.Trim(), current.ToString(), StringComparison.OrdinalIgnoreCase))
                    return Visibility.Visible;
            }

            return Visibility.Hidden;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
