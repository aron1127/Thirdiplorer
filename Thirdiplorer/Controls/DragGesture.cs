using System;
using System.Windows;
using System.Windows.Input;

namespace Thirdiplorer.Controls
{
    /// <summary>
    /// "눌러서 조금 끌었다"를 가려낸다. 목록(파일 목록 · FTP 목록)이 끌어다 놓기를 시작할 때 쓴다.
    /// 줄 위에서 누른 자리를 기억해 두었다가, 누른 채 시스템이 정한 거리 이상 움직이면 끌기가 시작된 것으로 본다 —
    /// 그보다 덜 움직인 것은 클릭이나 범위 선택이다.
    /// </summary>
    internal sealed class DragGesture
    {
        /// <summary>왼쪽 버튼을 누른 자리. 끌 수 있는 곳(줄 위)에서 눌렀을 때만 값이 있다.</summary>
        private Point? _start;

        /// <summary>버튼을 눌렀다. 끌 수 없는 곳(빈 곳)을 눌렀으면 <paramref name="position"/>에 null을 준다.</summary>
        public void Press(Point? position)
        {
            _start = position;
        }

        /// <summary>
        /// 마우스가 움직였다. 지금 끌기를 시작해야 하면 true — 한 번 시작하면 다시 누를 때까지는 false다.
        /// </summary>
        public bool TryBegin(MouseButtonState leftButton, Point position)
        {
            if (leftButton != MouseButtonState.Pressed || _start == null)
                return false;

            Vector moved = position - _start.Value;

            if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return false;
            }

            _start = null;

            return true;
        }
    }
}
