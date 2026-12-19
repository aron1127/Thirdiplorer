using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace Thirdiplorer.Controls
{
    /// <summary>
    /// 커스텀 창 크롬(<c>WindowStyle=None</c>)에서 가장자리를 끌어 크기를 바꾼다.
    /// 가장자리에 오면 커서를 바꾸고, 누르면 <c>WM_SYSCOMMAND</c>로 창 관리자에게 크기 조절을 넘긴다.
    /// </summary>
    public sealed class WindowResizer
    {
        private const int WM_SYSCOMMAND = 0x112;

        /// <summary><c>SC_SIZE</c>. 여기에 방향 값을 더해 보낸다.</summary>
        private const int SC_SIZE = 61440;

        /// <summary>방향마다의 커서.</summary>
        private static readonly Dictionary<ResizeDirection, Cursor> DirectionCursors = new Dictionary<ResizeDirection, Cursor>
        {
            { ResizeDirection.Top,         Cursors.SizeNS },
            { ResizeDirection.Bottom,      Cursors.SizeNS },
            { ResizeDirection.Left,        Cursors.SizeWE },
            { ResizeDirection.Right,       Cursors.SizeWE },
            { ResizeDirection.TopLeft,     Cursors.SizeNWSE },
            { ResizeDirection.BottomRight, Cursors.SizeNWSE },
            { ResizeDirection.TopRight,    Cursors.SizeNESW },
            { ResizeDirection.BottomLeft,  Cursors.SizeNESW },
        };

        private readonly Window _window;

        /// <summary>지금 가리키고 있는 가장자리. 가장자리가 아니면 null.</summary>
        private ResizeDirection? _direction;

        public WindowResizer(Window window)
        {
            _window = window;
        }

        /// <summary>여덟 방향. 값은 <c>WM_SYSCOMMAND</c>가 요구하는 번호 그대로다.</summary>
        public enum ResizeDirection
        {
            Left = 1,
            Right = 2,
            Top = 3,
            TopLeft = 4,
            TopRight = 5,
            Bottom = 6,
            BottomLeft = 7,
            BottomRight = 8,
        }

        /// <summary>가장자리로 치는 폭(픽셀).</summary>
        public double Margin { get; set; }

        /// <summary>마우스가 움직였다. 가장자리에 있으면 커서를 바꾸고 그 방향을 기억한다.</summary>
        public void MouseMove(Point point, double width, double height)
        {
            // 최대화된 창은 크기를 바꿀 수 없다.
            SetDirection(_window.WindowState == WindowState.Normal ? DirectionAt(point, width, height) : null);
        }

        /// <summary>가장자리를 눌렀다면 창 크기 조절을 시작한다.</summary>
        public void BeginResize()
        {
            if (_direction == null || _window.WindowState != WindowState.Normal)
                return;

            IntPtr handle = new WindowInteropHelper(_window).Handle;

            if (handle == IntPtr.Zero)
                return;

            _window.Cursor = DirectionCursors[_direction.Value];

            SendMessage(handle, WM_SYSCOMMAND, (IntPtr)(SC_SIZE + (int)_direction.Value), IntPtr.Zero);
        }

        /// <summary>그 좌표가 어느 가장자리인지. 가장자리가 아니면 null.</summary>
        private ResizeDirection? DirectionAt(Point point, double width, double height)
        {
            bool top = point.Y <= Margin;
            bool bottom = point.Y >= height - Margin;

            if (point.X >= width - Margin)
                return top ? ResizeDirection.TopRight : bottom ? ResizeDirection.BottomRight : ResizeDirection.Right;

            if (point.X <= Margin)
                return top ? ResizeDirection.TopLeft : bottom ? ResizeDirection.BottomLeft : ResizeDirection.Left;

            if (top)
                return ResizeDirection.Top;

            if (bottom)
                return ResizeDirection.Bottom;

            return null;
        }

        private void SetDirection(ResizeDirection? direction)
        {
            _direction = direction;

            if (direction != null)
            {
                _window.Cursor = DirectionCursors[direction.Value];

                return;
            }

            // 크기를 조절하는 동안 포인터가 안쪽으로 들어와도 방향 커서를 유지한다.
            if (Mouse.LeftButton != MouseButtonState.Pressed)
                _window.Cursor = null;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    }
}
