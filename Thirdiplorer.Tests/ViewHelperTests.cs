using System.Globalization;
using System.Windows;
using System.Windows.Input;
using Thirdiplorer.Controls;
using Thirdiplorer.Converters;
using Thirdiplorer.ViewModels;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class EqualityConverterTests
    {
        private static bool Convert(params object[] values)
        {
            return (bool)new EqualityConverter().Convert(values, typeof(bool), null, CultureInfo.InvariantCulture);
        }

        /// <summary>화면 전환 버튼: 지금 화면과 버튼의 Tag가 같을 때만 "선택됨"으로 그린다.</summary>
        [Fact]
        public void TrueOnlyWhenBothValuesAreEqual()
        {
            Assert.True(Convert(ShellScreen.Manager, ShellScreen.Manager));
            Assert.True(Convert(ShellScreen.Sharing, ShellScreen.Sharing));
            Assert.False(Convert(ShellScreen.Explorer, ShellScreen.Manager));
        }

        [Fact]
        public void UnsetBindingsAndWrongCountsAreNotEqual()
        {
            Assert.False(Convert(ShellScreen.Explorer, DependencyProperty.UnsetValue));
            Assert.False(Convert(ShellScreen.Explorer));
            Assert.False(Convert(ShellScreen.Explorer, ShellScreen.Explorer, ShellScreen.Explorer));
        }
    }

    public class DragGestureTests
    {
        private static readonly Point Start = new Point(100, 100);

        /// <summary>시스템이 정한 끌기 거리보다 확실히 먼 자리.</summary>
        private static Point Far
        {
            get { return new Point(Start.X + SystemParameters.MinimumHorizontalDragDistance + 10, Start.Y); }
        }

        [Fact]
        public void SmallMovementIsAClickNotADrag()
        {
            DragGesture gesture = new DragGesture();
            gesture.Press(Start);

            Assert.False(gesture.TryBegin(MouseButtonState.Pressed, new Point(Start.X + 1, Start.Y)));
        }

        [Fact]
        public void DragBeginsOnceAfterMovingFarEnough()
        {
            DragGesture gesture = new DragGesture();
            gesture.Press(Start);

            Assert.True(gesture.TryBegin(MouseButtonState.Pressed, Far));

            // 한 번 시작하면 다시 누를 때까지는 시작하지 않는다.
            Assert.False(gesture.TryBegin(MouseButtonState.Pressed, Far));
        }

        [Fact]
        public void NothingBeginsWithoutAPressOnARowOrWithTheButtonUp()
        {
            DragGesture gesture = new DragGesture();

            Assert.False(gesture.TryBegin(MouseButtonState.Pressed, Far));

            // 빈 곳을 눌렀다.
            gesture.Press(null);
            Assert.False(gesture.TryBegin(MouseButtonState.Pressed, Far));

            gesture.Press(Start);
            Assert.False(gesture.TryBegin(MouseButtonState.Released, Far));
        }
    }
}
