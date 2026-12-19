using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 셸(탐색기)에 연결된 기본 프로그램으로 파일·폴더를 연다.
    ///
    /// .NET(Core)에서는 <see cref="ProcessStartInfo.UseShellExecute"/> 기본값이 false라
    /// 실행 파일이 아닌 경로를 그냥 넘기면 Win32Exception이 난다. 셸로 여는 곳은 모두 이 메서드를 거친다.
    /// </summary>
    internal static class ShellExecutor
    {
        /// <summary>
        /// 지정한 경로를 셸 연결 프로그램으로 연다. 실패하면 예외를 그대로 던진다.
        ///
        /// 돌려받는 <see cref="Process"/>는 지켜볼 일이 없으므로 핸들만 바로 닫는다
        /// (해제해도 시작한 프로그램은 그대로 돈다).
        /// </summary>
        public static void Open(string path)
        {
            using (Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }))
            {
            }
        }

        /// <summary>"연결 프로그램" 창을 띄워 어떤 프로그램으로 열지 고르게 한다. 실패하면 예외를 그대로 던진다.</summary>
        public static void OpenWith(string path)
        {
            // 셸의 "openas" 동사는 연결 프로그램이 이미 있는 형식에서 거부되기도 한다. 그 창을 직접 띄우는 쪽이 늘 된다.
            using (Process.Start(new ProcessStartInfo("rundll32.exe") { UseShellExecute = false, ArgumentList = { "shell32.dll,OpenAs_RunDLL", path } }))
            {
            }
        }

        /// <summary>Windows 탐색기를 열어 그 항목을 고른 상태로 보인다. 실패하면 예외를 그대로 던진다.</summary>
        public static void RevealInExplorer(string path)
        {
            // "/select,경로"는 한 인자다. 경로에 공백이 있어도 되도록 따옴표로 감싼다.
            using (Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = false }))
            {
            }
        }

        /// <summary>
        /// Windows의 속성 창을 띄운다. 띄우지 못하면 false.
        /// <c>Process.Start</c>의 동사로는 폴더 · 드라이브의 속성을 열 수 없어 <c>ShellExecuteEx</c>를 직접 부른다.
        /// </summary>
        public static bool ShowProperties(string path)
        {
            SHELLEXECUTEINFO info = new SHELLEXECUTEINFO
            {
                cbSize = Marshal.SizeOf<SHELLEXECUTEINFO>(),
                lpVerb = "properties",
                lpFile = path,
                nShow = ShowNormal,
                fMask = InvokeIdList
            };

            return ShellExecuteEx(ref info);
        }

        // ---- Win32 ----

        /// <summary>SEE_MASK_INVOKEIDLIST. 동사를 셸 확장(속성 창)에서도 찾게 한다.</summary>
        private const uint InvokeIdList = 0x0000000C;

        private const int ShowNormal = 1;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHELLEXECUTEINFO
        {
            public int cbSize;
            public uint fMask;
            public IntPtr hwnd;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string lpVerb;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string lpFile;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string? lpParameters;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string? lpDirectory;
            public int nShow;
            public IntPtr hInstApp;
            public IntPtr lpIDList;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string? lpClass;
            public IntPtr hkeyClass;
            public uint dwHotKey;
            public IntPtr hIcon;
            public IntPtr hProcess;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShellExecuteEx(ref SHELLEXECUTEINFO info);
    }
}
