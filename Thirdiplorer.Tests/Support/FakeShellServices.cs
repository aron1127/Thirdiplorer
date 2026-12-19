using System.Collections.Generic;
using System.IO;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Tests.Support
{
    /// <summary>바로 가기를 만들지 않고 요청만 기록한다. 돌려줄 경로는 테스트가 정한다.</summary>
    internal sealed class FakeShortcutService : IShortcutService
    {
        public List<string> Targets { get; } = new List<string>();

        /// <summary>돌려줄 바로 가기 경로. null이면 실패한 것으로 본다.</summary>
        public string? Result { get; set; }

        /// <summary>실패할 때 돌려줄 사유.</summary>
        public string Problem { get; set; } = "바로가기를 만들 수 없습니다.";

        public string? CreateShortcut(string targetPath, out string? problem)
        {
            Targets.Add(targetPath);
            problem = Result == null ? Problem : null;

            return Result;
        }
    }

    /// <summary>창을 띄우지 않고 미리보기 요청만 기록한다.</summary>
    internal sealed class FakePreviewService : IPreviewService
    {
        public List<string> Previewed { get; } = new List<string>();

        /// <summary><see cref="ShowPreview"/>가 돌려줄 값. 거짓이면 미리보기가 없는 형식이다.</summary>
        public bool Supported { get; set; } = true;

        public int SystemInfoCount { get; private set; }

        /// <summary>마지막 미리보기에 함께 넘어온 목록(화면에 보이는 순서의 이름).</summary>
        public List<string> Siblings { get; } = new List<string>();

        public bool ShowPreview(FileSystemInfo target, IReadOnlyList<FileSystemInfo> siblings)
        {
            Previewed.Add(target.FullName);
            Siblings.Clear();

            foreach (FileSystemInfo sibling in siblings)
            {
                Siblings.Add(sibling.Name);
            }

            return Supported;
        }

        public void ShowSystemInfo()
        {
            SystemInfoCount++;
        }
    }

    /// <summary>
    /// 실제 클립보드를 건드리지 않는 클립보드. 앱이 올린 것을 들고 있고, 테스트가 "다른 프로그램이 올린 파일"을 넣어 둘 수 있다.
    /// </summary>
    internal sealed class FakeClipboardService : IClipboardService
    {
        public string? Text { get; private set; }

        /// <summary>거짓이면 다른 프로그램이 클립보드를 붙잡고 있는 것처럼 실패한다.</summary>
        public bool Available { get; set; } = true;

        /// <summary>앱이 마지막으로 올린 파일 목록. 올린 적이 없거나 비웠으면 null.</summary>
        public ClipboardFiles? Files { get; private set; }

        /// <summary>다른 프로그램(Windows 탐색기)이 올린 것으로 칠 파일 목록. 앱이 꺼내 가면 null이 된다.</summary>
        public ClipboardFiles? ForeignFiles { get; set; }

        /// <summary><see cref="ClearFiles"/>가 불린 횟수.</summary>
        public int ClearCount { get; private set; }

        public bool TrySetText(string text)
        {
            if (!Available)
                return false;

            Text = text;

            return true;
        }

        public bool TrySetFiles(IReadOnlyList<string> paths, bool move)
        {
            // 올리지 못했어도 그때 있던 것은 "이미 본 것"이 된다.
            ForeignFiles = null;

            if (!Available)
                return false;

            Files = new ClipboardFiles(new List<string>(paths), move);

            return true;
        }

        public ClipboardFiles? TakeForeignFiles()
        {
            ClipboardFiles? files = ForeignFiles;
            ForeignFiles = null;

            return files;
        }

        public void ClearFiles()
        {
            ClearCount++;
            Files = null;
        }
    }
}
