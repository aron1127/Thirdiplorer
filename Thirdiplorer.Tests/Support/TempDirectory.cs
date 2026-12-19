using System;
using System.IO;

namespace Thirdiplorer.Tests.Support
{
    /// <summary>테스트마다 쓰고 버리는 임시 폴더. Dispose하면 안의 내용까지 지운다.</summary>
    internal sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Thirdiplorer.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        /// <summary>임시 폴더 아래 경로.</summary>
        public string Combine(params string[] parts)
        {
            string result = Path;

            foreach (string part in parts)
            {
                result = System.IO.Path.Combine(result, part);
            }

            return result;
        }

        /// <summary>파일을 만들고 전체 경로를 돌려준다. 필요한 상위 폴더도 만든다.</summary>
        public string CreateFile(string relativePath, string content = "data")
        {
            string path = Combine(relativePath);
            string? directory = System.IO.Path.GetDirectoryName(path);

            if (directory != null)
                Directory.CreateDirectory(directory);

            File.WriteAllText(path, content);

            return path;
        }

        public string CreateDirectory(string relativePath)
        {
            string path = Combine(relativePath);
            Directory.CreateDirectory(path);

            return path;
        }

        public void Dispose()
        {
            try
            {
                foreach (string file in Directory.GetFiles(Path, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                Directory.Delete(Path, true);
            }
            catch (IOException)
            {
                // 다른 프로세스가 잠깐 붙잡은 경우. 임시 폴더라 남아도 해는 없다.
            }
        }
    }
}
