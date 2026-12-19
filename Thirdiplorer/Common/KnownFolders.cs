using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 트리 루트로 쓰는 사용자 폴더 경로. 경로를 직접 조립하지 않고 셸에 물어,
    /// 프로필이 다른 드라이브에 있거나 OneDrive로 리디렉션된 환경도 따라간다.
    /// </summary>
    internal static class KnownFolders
    {
        /// <summary>바탕화면. 리디렉션(OneDrive 등)을 따라간다.</summary>
        public static string Desktop
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); }
        }

        /// <summary>
        /// 다운로드. .NET의 <see cref="Environment.SpecialFolder"/>에는 항목이 없어서
        /// 셸에 직접 묻는다. 실패하면 프로필 아래 Downloads로 되돌아간다.
        /// </summary>
        public static string Downloads
        {
            get
            {
                try
                {
                    return GetKnownFolder(DownloadsFolderId);
                }
                catch (Exception ex) when (ex is COMException || ex is DllNotFoundException || ex is EntryPointNotFoundException)
                {
                    AppLog.Warn(ex);

                    return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                }
            }
        }

        private static readonly Guid DownloadsFolderId = new Guid("374DE290-123F-4565-9164-39C4925E467B");

        private static string GetKnownFolder(Guid id)
        {
            IntPtr buffer = IntPtr.Zero;

            try
            {
                int hr = SHGetKnownFolderPath(id, 0, IntPtr.Zero, out buffer);

                if (hr != 0)
                    throw new COMException("SHGetKnownFolderPath", hr);

                // hr == 0이면 셸이 버퍼를 채워 준 것이므로 null이 아니다.
                // 컴파일러는 그 사실을 모르지만, null이면 위에서 이미 COMException으로 나갔다.
                return Marshal.PtrToStringUni(buffer)!;
            }
            finally
            {
                if (buffer != IntPtr.Zero)
                    Marshal.FreeCoTaskMem(buffer);
            }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);
    }
}
