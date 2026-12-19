using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 오류 기록. <c>Debug.WriteLine</c>은 Release 빌드에서 사라지므로, 사용자의 PC에서 난 문제를
    /// 나중에 들여다볼 수 있도록 파일(<c>%AppData%\Thirdiplorer\logs\날짜.log</c>)에도 남긴다.
    ///
    /// 세 단계로 나눈다.
    /// <list type="bullet">
    /// <item><see cref="Error(Exception, string, string)"/> — 예상하지 못한 예외(안전망 catch · 전역 처리기). 파일에 남긴다.</item>
    /// <item><see cref="Warn"/> — 예상한 실패지만 사용자에게 알렸거나 조용히 다른 길로 돌아간 것. 파일에 남긴다.</item>
    /// <item><see cref="Trace"/> — 흔하고 양이 많은 것(폴더를 훑다 만난 권한 없는 항목 등). 디버그 출력에만 쓴다.</item>
    /// </list>
    ///
    /// 정적 도우미에서도 써야 하므로 DI에 올리지 않는다. <see cref="Start"/>를 부르기 전에는 파일에 쓰지 않는다 —
    /// 테스트가 앱 코드를 돌릴 때 사용자의 로그 폴더를 더럽히지 않게 하기 위해서다.
    /// 기록 자체의 실패는 삼킨다(로그를 못 써서 앱이 죽으면 안 된다).
    /// </summary>
    internal static class AppLog
    {
        /// <summary>이보다 오래된 로그 파일은 <see cref="Start"/>에서 지운다.</summary>
        private const int KeepDays = 14;

        /// <summary>
        /// 한 번 실행하는 동안 파일에 남기는 최대 건수. 같은 오류가 되풀이될 때(2초마다 도는 감시 등)
        /// 로그가 디스크를 채우지 않게 한다.
        /// </summary>
        private const int MaxEntriesPerSession = 2000;

        private static readonly object Gate = new object();

        private static string? _directory;
        private static int _written;

        /// <summary><c>%AppData%\Thirdiplorer\logs</c>.</summary>
        public static string DefaultDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Thirdiplorer",
                    "logs");
            }
        }

        /// <summary>로그 파일을 쓰는 폴더. <see cref="Start"/> 전이면 null.</summary>
        public static string? Directory
        {
            get
            {
                lock (Gate)
                {
                    return _directory;
                }
            }
        }

        /// <summary>그 폴더에 파일로 남기기 시작한다. 앱이 뜰 때 한 번 부른다.</summary>
        public static void Start(string directory)
        {
            lock (Gate)
            {
                _directory = directory;
                _written = 0;

                try
                {
                    System.IO.Directory.CreateDirectory(directory);
                    DeleteOldFiles(directory);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
                {
                    Debug.WriteLine(ex);
                }
            }
        }

        /// <summary>파일에 남기기를 그친다. 테스트가 끝날 때 부른다.</summary>
        public static void Stop()
        {
            lock (Gate)
            {
                _directory = null;
            }
        }

        /// <summary>예상하지 못한 예외.</summary>
        public static void Error(Exception exception, [CallerFilePath] string file = "", [CallerMemberName] string member = "")
        {
            Write("ERROR", exception.ToString(), file, member, true);
        }

        /// <summary>예외 개체가 아닌 것으로 올라온 예상 밖의 실패(<c>AppDomain.UnhandledException</c>).</summary>
        public static void Error(string message, [CallerFilePath] string file = "", [CallerMemberName] string member = "")
        {
            Write("ERROR", message, file, member, true);
        }

        /// <summary>예상한 실패. 사용자에게 알렸거나 다른 길로 돌아갔다.</summary>
        public static void Warn(Exception exception, [CallerFilePath] string file = "", [CallerMemberName] string member = "")
        {
            Write("WARN", exception.ToString(), file, member, true);
        }

        /// <summary>흔하고 양이 많은 실패. 디버그 출력에만 쓴다.</summary>
        public static void Trace(Exception exception, [CallerFilePath] string file = "", [CallerMemberName] string member = "")
        {
            Write("TRACE", exception.ToString(), file, member, false);
        }

        private static void Write(string level, string text, string file, string member, bool toFile)
        {
            string line = string.Format(
                CultureInfo.InvariantCulture,
                "{0:yyyy-MM-dd HH:mm:ss.fff} {1} [{2}.{3}] {4}",
                DateTime.Now, level, Path.GetFileNameWithoutExtension(file), member, text);

            Debug.WriteLine(line);

            if (!toFile)
                return;

            lock (Gate)
            {
                if (_directory == null || _written > MaxEntriesPerSession)
                    return;

                // 한도를 넘는 첫 줄 자리에 그쳤다는 알림을 한 번 쓰고, 그 뒤로는 쓰지 않는다.
                if (_written == MaxEntriesPerSession)
                    line = string.Format(CultureInfo.InvariantCulture, "{0:yyyy-MM-dd HH:mm:ss.fff} WARN 기록이 {1}건을 넘어 이번 실행에서는 더 남기지 않습니다.", DateTime.Now, MaxEntriesPerSession);

                _written++;

                try
                {
                    string path = Path.Combine(_directory, DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".log");

                    File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
                {
                    Debug.WriteLine(ex);
                }
            }
        }

        private static void DeleteOldFiles(string directory)
        {
            DateTime limit = DateTime.Now.AddDays(-KeepDays);

            foreach (string path in System.IO.Directory.GetFiles(directory, "*.log"))
            {
                // 하나를 지우지 못해도(다른 프로세스가 열어 둔 로그) 나머지는 지운다.
                try
                {
                    if (File.GetLastWriteTime(path) < limit)
                        File.Delete(path);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Debug.WriteLine(ex);
                }
            }
        }
    }
}
