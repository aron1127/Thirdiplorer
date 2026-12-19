using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 파일 · 폴더를 휴지통으로 보낸다(셸의 <c>SHFileOperation</c>). 셸 함수라 STA 스레드에서 불러야 한다(<see cref="StaTask"/>).
    ///
    /// <b>왜 <c>Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(…, SendToRecycleBin)</c>이 아닌가.</b>
    /// 그 함수는 확인창을 숨기려고 <c>FOF_NOCONFIRMATION</c>을 켠다. 그러면 휴지통이 없는 곳(네트워크 공유 · 일부 USB)이나
    /// 휴지통보다 큰 파일은 <b>묻지 않고 영구 삭제</b>된다 — 사용자는 "휴지통으로 보내시겠습니까?"에 답했으므로
    /// 되돌릴 수 있다고 믿는다.
    ///
    /// <b>실측(Windows 10, <c>\\localhost\C$</c>의 파일)</b>: 문서는 <c>FOF_WANTNUKEWARNING</c>이 <c>FOF_NOCONFIRMATION</c>을
    /// "일부 무시한다"고 하지만, 둘을 함께 켜면 경고 없이 지워진다. <c>FOF_NOCONFIRMATION</c>을 빼야 셸이 "영구 삭제할까요?"를 묻는다.
    /// 휴지통에 넣을 수 있는 항목(읽기 전용 파일이 든 폴더 포함)은 그래도 묻지 않는다 — Windows의 "삭제 확인 대화 상자 표시"를
    /// 켜 둔 사용자에게만 셸이 한 번 더 묻는데, Windows 탐색기도 그렇게 한다.
    /// 경고에서 "아니오"를 고르면 셸은 <c>ERROR_CANCELLED</c>와 <c>fAnyOperationsAborted</c>를 돌려주고 파일은 남는다.
    /// </summary>
    internal static class ShellRecycleBin
    {
        /// <summary>
        /// 휴지통으로 보낸다. 휴지통에 넣을 수 없어 셸이 영구 삭제를 물었을 때 사용자가 그만두면 false.
        /// 실패는 <see cref="IOException"/> · <see cref="UnauthorizedAccessException"/>으로 던진다(셸이 오류 창도 띄운다).
        /// </summary>
        /// <param name="fullPath">전체 경로. 상대 경로면 셸이 휴지통을 쓰지 않고 지운다.</param>
        public static bool Send(string fullPath)
        {
            if (!Path.IsPathFullyQualified(fullPath))
                throw new ArgumentException("전체 경로여야 합니다.", nameof(fullPath));

            // pFrom은 이름 목록이라 끝에 빈 문자열이 하나 더 붙어야 한다(\0\0). 마샬러가 마지막 \0 하나를 붙인다.
            string from = fullPath + "\0";
            int result;
            bool aborted;

            if (IntPtr.Size == 8)
            {
                FileOperation64 operation = new FileOperation64 { Function = FoDelete, From = from, Flags = Flags };
                result = SHFileOperation64(ref operation);
                aborted = operation.AnyOperationsAborted;
            }
            else
            {
                FileOperation32 operation = new FileOperation32 { Function = FoDelete, From = from, Flags = Flags };
                result = SHFileOperation32(ref operation);
                aborted = operation.AnyOperationsAborted;
            }

            if (aborted || result == ErrorCancelled)
                return false;

            if (result != 0)
                throw Failure(result, fullPath);

            return true;
        }

        /// <summary>
        /// 셸이 돌려준 번호를 예외로 바꾼다. Win32 오류 번호와 셸 고유 번호(DE_*)가 섞여 온다 —
        /// 사유를 가를 수 있는 것만 종류를 나누고, 번호는 문구에 남겨 로그에서 볼 수 있게 한다.
        /// </summary>
        private static Exception Failure(int code, string path)
        {
            string message = string.Format("휴지통으로 보내지 못했습니다 (SHFileOperation 0x{0:X}): {1}", code, path);

            switch (code)
            {
                case ErrorAccessDenied:
                case DeAccessDeniedSource:
                    return new UnauthorizedAccessException(message);

                default:
                    // HResult에 번호를 넣어 둔다. 공유 위반(32)처럼 Win32 번호면 실패 사유를 가를 수 있다.
                    return new IOException(message, code);
            }
        }

        // ---- Win32 ----

        private const uint FoDelete = 0x0003;

        private const ushort FofSilent = 0x0004;
        private const ushort FofAllowUndo = 0x0040;
        private const ushort FofNoConfirmMkdir = 0x0200;
        private const ushort FofNoConnectedElements = 0x2000;
        private const ushort FofWantNukeWarning = 0x4000;

        /// <summary>
        /// 진행 창은 숨기고 오류 창은 셸에 맡긴다(VB의 <c>UIOption.OnlyErrorDialogs</c>와 같다).
        /// <c>FOF_NOCONFIRMATION</c>은 <b>일부러 켜지 않는다</b> — 켜면 영구 삭제 경고(<c>FOF_WANTNUKEWARNING</c>)까지 꺼진다(위 실측).
        /// </summary>
        private const ushort Flags = FofAllowUndo | FofWantNukeWarning | FofSilent | FofNoConfirmMkdir | FofNoConnectedElements;

        private const int ErrorAccessDenied = 5;
        private const int ErrorCancelled = 1223;
        private const int DeAccessDeniedSource = 0x78;

        /// <summary>64비트 배치. shellapi.h는 64비트에서 기본 정렬을 쓴다.</summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileOperation64
        {
            public IntPtr Window;
            public uint Function;
            public string From;
            public string? To;
            public ushort Flags;
            public bool AnyOperationsAborted;
            public IntPtr NameMappings;
            public string? ProgressTitle;
        }

        /// <summary>32비트 배치. shellapi.h는 32비트에서 1바이트 정렬(pshpack1)이다.</summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
        private struct FileOperation32
        {
            public IntPtr Window;
            public uint Function;
            public string From;
            public string? To;
            public ushort Flags;
            public bool AnyOperationsAborted;
            public IntPtr NameMappings;
            public string? ProgressTitle;
        }

        [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation64(ref FileOperation64 operation);

        [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation32(ref FileOperation32 operation);
    }
}
