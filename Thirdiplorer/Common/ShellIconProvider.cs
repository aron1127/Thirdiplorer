using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 셸에서 파일·폴더 아이콘을 가져와 WPF <see cref="BitmapSource"/>로 바꾼다.
    ///
    /// 셸이 준 아이콘 핸들(HICON)은 변환 직후 반드시 해제한다 — 해제하지 않으면 폴더를 열 때마다
    /// 항목 수만큼 GDI 핸들이 쌓여 프로세스 한도(기본 10,000)에 닿는다.
    /// <c>CreateBitmapSourceFromHIcon</c>은 픽셀을 즉시 복사하므로 해제해도 그림은 남는다.
    /// 가져오지 못하면 null을 돌려주고, XAML의 Image는 null 소스를 조용히 무시한다.
    /// </summary>
    internal static class ShellIconProvider
    {
        // 함수를 W 판으로 부르므로 구조체도 유니코드 배치여야 한다. 기본값(ANSI)이면 문자열 칸의 크기가
        // 절반으로 잡혀 SHFILEINFOW와 크기가 어긋난다.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        private const uint SHGFI_ICON = 0x100;
        private const uint SHGFI_LARGEICON = 0x0;
        private const uint SHGFI_USEFILEATTRIBUTES = 0x10;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x80;

        // CharSet.Unicode로 SHGetFileInfoW를 부른다. ANSI 판(A)은 코드페이지로 표현할 수 없는 문자가 든
        // 경로(일본어·중국어·이모지 폴더명)에서 조용히 실패한다.
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes,
            ref SHFILEINFO psfi, uint cbSizeFileInfo, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        /// <summary>폴더 아이콘. 가져오지 못하면 null.</summary>
        public static BitmapSource? GetDirectoryIcon(string path)
        {
            return GetShellIcon(path, 0, SHGFI_ICON | SHGFI_LARGEICON);
        }

        /// <summary>
        /// 확장자(".txt", 없으면 빈 문자열)의 문서 아이콘. 파일을 열지 않고 등록 정보만 본다.
        /// 아이콘이 확장자로만 정해지는 파일에서 <see cref="GetFileIcon"/>과 같은 그림이다.
        /// </summary>
        public static BitmapSource? GetExtensionIcon(string extension)
        {
            // 파일이 실제로 있지 않아도 되는 호출이다. 확장자가 없으면 확장자 없는 이름을 준다.
            string name = extension.Length == 0 ? "file" : extension;

            return GetShellIcon(name, FILE_ATTRIBUTE_NORMAL, SHGFI_ICON | SHGFI_LARGEICON | SHGFI_USEFILEATTRIBUTES);
        }

        private static BitmapSource? GetShellIcon(string path, uint attributes, uint flags)
        {
            SHFILEINFO shinfo = new SHFILEINFO();
            SHGetFileInfo(path, attributes, ref shinfo, (uint)Marshal.SizeOf(shinfo), flags);

            if (shinfo.hIcon == IntPtr.Zero)
                return null;

            try
            {
                return ToBitmapSource(shinfo.hIcon);
            }
            finally
            {
                DestroyIcon(shinfo.hIcon);
            }
        }

        /// <summary>파일 아이콘. 가져오지 못하면 null.</summary>
        public static BitmapSource? GetFileIcon(string path)
        {
            System.Drawing.Icon? icon;

            try
            {
                icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is UnauthorizedAccessException || ex is Win32Exception)
            {
                // 열거한 뒤 사라졌거나(FileNotFoundException) 읽을 수 없는 파일.
                return null;
            }

            if (icon == null)
                return null;

            try
            {
                return ToBitmapSource(icon.Handle);
            }
            finally
            {
                // ExtractAssociatedIcon이 준 Icon은 핸들을 소유하므로 Dispose가 곧 해제다.
                icon.Dispose();
            }
        }

        private static BitmapSource? ToBitmapSource(IntPtr hIcon)
        {
            try
            {
                BitmapSource source = Imaging.CreateBitmapSourceFromHIcon(
                    hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());

                // 목록은 백그라운드 스레드에서 만든다. BitmapSource는 만든 스레드에 묶이므로
                // 얼려서(Freeze) 스레드 소속을 없애야 UI 스레드가 그릴 수 있다.
                if (source.CanFreeze)
                    source.Freeze();

                return source;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is Win32Exception)
            {
                return null;
            }
        }
    }
}
