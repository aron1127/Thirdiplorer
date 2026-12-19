using System.Diagnostics;
using System.IO;

namespace Thirdiplorer.Tests.Support
{
    /// <summary>테스트용 디렉터리 정션(관리자 권한 없이 만들 수 있는 연결).</summary>
    internal static class Junction
    {
        /// <summary>
        /// <paramref name="link"/>가 <paramref name="target"/>을 가리키는 정션을 만든다. 만들 수 없는 환경이면 false
        /// (그 테스트는 확인할 것이 없다).
        ///
        /// 테스트가 끝나면 정션을 <c>Directory.Delete(link)</c>로 직접 지워야 한다 — 남아 있으면 임시 폴더를 통째로 지울 때
        /// .NET이 (지우고 나서도) 권한 예외를 던진다. 정션만 지워지고 가리키던 폴더의 내용은 그대로다.
        /// </summary>
        public static bool TryCreate(string link, string target)
        {
            ProcessStartInfo info = new ProcessStartInfo("cmd.exe", string.Format("/c mklink /J \"{0}\" \"{1}\"", link, target))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using (Process? process = Process.Start(info))
            {
                if (process == null)
                    return false;

                process.WaitForExit();

                return process.ExitCode == 0 && Directory.Exists(link);
            }
        }
    }
}
