using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Thirdiplorer.Controls
{
    /// <summary>
    /// 커스텀 창 크롬(<c>WindowStyle=None</c>)을 최대화할 때 작업 표시줄을 덮지 않게 한다.
    /// 테두리 없는 창은 모니터 전체 크기로 최대화되어 맨 아래 줄이 작업 표시줄에 가린다.
    /// <c>WM_GETMINMAXINFO</c>에서 최대화 위치 · 크기를 그 창이 있는 모니터의 작업 영역으로 바꾼다 —
    /// 모니터가 여러 대이거나 작업 표시줄이 옆 · 위에 있어도 맞는다.
    /// </summary>
    public sealed class WorkAreaMaximizer
    {
        private const int WM_GETMINMAXINFO = 0x0024;
        private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

        public WorkAreaMaximizer(Window window)
        {
            // 창 핸들은 SourceInitialized 뒤에야 생긴다. 훅은 창과 수명이 같아 따로 떼지 않는다.
            window.SourceInitialized += (sender, e) =>
            {
                IntPtr handle = new WindowInteropHelper(window).Handle;
                HwndSource.FromHwnd(handle)?.AddHook(WndProc);
            };
        }

        /// <summary>
        /// 최대화 위치 · 크기만 고치고 처리됨으로 표시하지 않는다.
        /// 뒤이어 WPF가 같은 메시지에서 MinWidth · MinHeight로 최소 크기를 채우게 두기 위해서다.
        /// </summary>
        private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_GETMINMAXINFO)
                FitToWorkArea(hwnd, lParam);

            return IntPtr.Zero;
        }

        private static void FitToWorkArea(IntPtr hwnd, IntPtr lParam)
        {
            IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);

            if (monitor == IntPtr.Zero)
                return;

            MONITORINFO info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

            if (!GetMonitorInfo(monitor, ref info))
                return;

            MINMAXINFO minMax = Marshal.PtrToStructure<MINMAXINFO>(lParam);

            // 위치는 모니터 왼쪽 위 기준이다.
            minMax.ptMaxPosition.x = info.rcWork.left - info.rcMonitor.left;
            minMax.ptMaxPosition.y = info.rcWork.top - info.rcMonitor.top;
            minMax.ptMaxSize.x = info.rcWork.right - info.rcWork.left;
            minMax.ptMaxSize.y = info.rcWork.bottom - info.rcWork.top;

            Marshal.StructureToPtr(minMax, lParam, false);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMinTrackSize;
            public POINT ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
    }
}
