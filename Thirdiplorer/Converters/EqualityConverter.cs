using System;
using System.Globalization;
using System.Windows.Data;

namespace Thirdiplorer.Converters
{
    /// <summary>
    /// 두 값이 같은지. <c>DataTrigger</c>의 <c>Value</c>에는 바인딩을 쓸 수 없어, 요소마다 비교할 값이 다른 트리거를
    /// 한 스타일로 쓰려면 "같은가"를 먼저 계산해 참/거짓으로 넘겨야 한다. 화면 전환 버튼이 쓴다
    /// (지금 화면과 그 버튼의 Tag에 적힌 화면).
    /// </summary>
    public sealed class EqualityConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
        {
            // 바인딩이 아직 값을 얻지 못한 동안에는 UnsetValue가 온다. 서로 같지 않으므로 거짓이다.
            return values.Length == 2 && Equals(values[0], values[1]);
        }

        public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
