using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 진행률을 알려주는 파일 복사·이동.
    ///
    /// <b>왜 스트림 반복문이 아닌가.</b> 읽고 쓰는 반복문은 새 파일을 처음부터 만드는 것이라
    /// 만든 시각·수정 시각·파일 특성·대체 데이터 스트림(NTFS ADS)을 직접 옮겨야 하고,
    /// 하나라도 빠뜨리면 데이터 손실이 된다.
    ///
    /// <c>File.Copy</c>가 실제로 부르는 것은 Win32 <c>CopyFile</c>이고,
    /// <c>CopyFileEx</c>는 <b>거기에 진행률 콜백만 더한 같은 함수</b>다 — 같은 커널 코드가 그대로 복사한다.
    /// 이동도 같다: <c>File.Move(…, overwrite: true)</c>는 <c>MoveFileEx</c>에
    /// <c>REPLACE_EXISTING | COPY_ALLOWED</c>를 주는 것이고, <c>MoveFileWithProgress</c>가
    /// 그 함수에 콜백만 더한 것이다.
    ///
    /// 진행률 콜백은 <b>복사를 수행하는 스레드에서</b> 불린다(여기서는 스레드 풀).
    /// 화면을 직접 만지면 안 되고, 솎아내는 일은 부르는 쪽이 한다.
    ///
    /// 취소는 같은 콜백에서 <c>PROGRESS_CANCEL</c>을 돌려주는 것이다. 그러면 Win32가 쓰던 대상 파일을
    /// 스스로 지우고(이동이면 원본은 그대로) 실패로 돌아오며, 그것을 <see cref="OperationCanceledException"/>으로 바꾼다.
    /// </summary>
    internal static class FileTransfer
    {
        /// <summary><see cref="File.Copy(string,string,bool)"/>에 진행률을 더한 것.</summary>
        public static void Copy(string source, string destination, Action<long, long> onProgress, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int cancel = 0;
            CopyProgressRoutine routine = Wrap(onProgress, cancellationToken);

            bool ok = CopyFileEx(source, destination, routine, IntPtr.Zero, ref cancel, CopyDefault);

            // 델리게이트는 관리 힙에 있다. 호출이 끝날 때까지 수집되지 않도록 붙잡는다.
            GC.KeepAlive(routine);

            if (!ok)
                throw Failure(Marshal.GetLastWin32Error(), source, destination, cancellationToken);
        }

        /// <summary><see cref="File.Move(string,string,bool)"/>에 진행률을 더한 것.</summary>
        public static void Move(string source, string destination, Action<long, long> onProgress, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            CopyProgressRoutine routine = Wrap(onProgress, cancellationToken);

            bool ok = MoveFileWithProgress(source, destination, routine, IntPtr.Zero, MoveReplaceExisting | MoveCopyAllowed);

            GC.KeepAlive(routine);

            if (!ok)
                throw Failure(Marshal.GetLastWin32Error(), source, destination, cancellationToken);
        }

        private static CopyProgressRoutine Wrap(Action<long, long> onProgress, CancellationToken cancellationToken)
        {
            return (total, transferred, streamSize, streamTransferred, streamNumber, reason, source, destination, data) =>
            {
                if (cancellationToken.IsCancellationRequested)
                    return ProgressCancel;

                if (onProgress != null)
                    onProgress(transferred, total);

                return ProgressContinue;
            };
        }

        /// <summary>
        /// Win32 오류 번호를 .NET 예외로 바꾼다.
        ///
        /// 종류는 <see cref="File.Copy(string,string,bool)"/>이 같은 상황에서 내는 것과 맞춘다.
        /// 콜백이 취소해서 멈춘 것은 실패가 아니라 취소로 돌려준다.
        /// </summary>
        private static Exception Failure(int error, string source, string destination, CancellationToken cancellationToken)
        {
            if (error == ErrorRequestAborted)
                return new OperationCanceledException(cancellationToken);

            string message = string.Format("{0}\n{1} → {2}", new Win32Exception(error).Message, source, destination);

            switch (error)
            {
                case ErrorFileNotFound:
                    return new FileNotFoundException(message, source);

                case ErrorPathNotFound:
                    return new DirectoryNotFoundException(message);

                case ErrorAccessDenied:
                    return new UnauthorizedAccessException(message);

                default:
                    return new IOException(message, error);
            }
        }

        // ---- Win32 ----

        private const int ProgressContinue = 0;
        private const int ProgressCancel = 1;

        /// <summary>플래그 없음 = 대상이 있으면 덮어쓴다. <c>File.Copy(…, overwrite: true)</c>와 같다.</summary>
        private const int CopyDefault = 0;

        private const int MoveReplaceExisting = 0x1;
        private const int MoveCopyAllowed = 0x2;

        private const int ErrorFileNotFound = 2;
        private const int ErrorPathNotFound = 3;
        private const int ErrorAccessDenied = 5;
        private const int ErrorRequestAborted = 1235;

        private delegate int CopyProgressRoutine(
            long totalFileSize,
            long totalBytesTransferred,
            long streamSize,
            long streamBytesTransferred,
            uint streamNumber,
            uint callbackReason,
            IntPtr sourceFile,
            IntPtr destinationFile,
            IntPtr data);

        [DllImport("kernel32.dll", EntryPoint = "CopyFileExW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CopyFileEx(
            string existingFileName,
            string newFileName,
            CopyProgressRoutine progressRoutine,
            IntPtr data,
            ref int cancel,
            int copyFlags);

        [DllImport("kernel32.dll", EntryPoint = "MoveFileWithProgressW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileWithProgress(
            string existingFileName,
            string newFileName,
            CopyProgressRoutine progressRoutine,
            IntPtr data,
            int flags);
    }
}
