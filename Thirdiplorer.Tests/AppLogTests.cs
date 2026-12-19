using System;
using System.IO;
using Thirdiplorer.Common;
using Thirdiplorer.Tests.Support;
using Xunit;

namespace Thirdiplorer.Tests
{
    /// <summary>
    /// <see cref="AppLog"/>는 프로세스 전체가 함께 쓰는 정적 상태다. 다른 테스트 클래스가 나란히 돌며
    /// 같은 폴더에 줄을 보탤 수 있으므로, 파일 내용은 "내가 쓴 줄이 들어 있는지"로만 확인한다.
    /// </summary>
    public class AppLogTests
    {
        [Fact]
        public void WarnAndErrorAreWrittenToTheFileWithTheCaller()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                AppLog.Start(temp.Path);

                try
                {
                    AppLog.Warn(new InvalidOperationException("warn-marker"));
                    AppLog.Error(new InvalidOperationException("error-marker"));
                }
                finally
                {
                    AppLog.Stop();
                }

                string text = ReadLog(temp.Path);

                Assert.Contains("WARN [AppLogTests.WarnAndErrorAreWrittenToTheFileWithTheCaller]", text);
                Assert.Contains("warn-marker", text);
                Assert.Contains("ERROR [AppLogTests.WarnAndErrorAreWrittenToTheFileWithTheCaller]", text);
                Assert.Contains("error-marker", text);
            }
        }

        [Fact]
        public void TraceIsNotWrittenToTheFile()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                AppLog.Start(temp.Path);

                try
                {
                    AppLog.Trace(new InvalidOperationException("trace-marker"));
                }
                finally
                {
                    AppLog.Stop();
                }

                Assert.DoesNotContain("trace-marker", ReadLog(temp.Path));
            }
        }

        [Fact]
        public void NothingIsWrittenAfterStop()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                AppLog.Start(temp.Path);
                AppLog.Stop();

                AppLog.Error(new InvalidOperationException("after-stop-marker"));

                Assert.DoesNotContain("after-stop-marker", ReadLog(temp.Path));
            }
        }

        [Fact]
        public void StartDeletesOnlyOldLogFiles()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string old = temp.CreateFile("2000-01-01.log");
                string recent = temp.CreateFile("recent.log");
                string other = temp.CreateFile("notes.txt");

                File.SetLastWriteTime(old, DateTime.Now.AddDays(-60));
                File.SetLastWriteTime(other, DateTime.Now.AddDays(-60));

                AppLog.Start(temp.Path);
                AppLog.Stop();

                Assert.False(File.Exists(old));
                Assert.True(File.Exists(recent));
                Assert.True(File.Exists(other));
            }
        }

        private static string ReadLog(string directory)
        {
            string text = string.Empty;

            foreach (string path in Directory.GetFiles(directory, "*.log"))
            {
                text += File.ReadAllText(path);
            }

            return text;
        }
    }
}
