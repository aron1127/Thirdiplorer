using System;
using System.Collections.Generic;
using System.IO;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.Media;
using Thirdiplorer.ViewModels.Preview;
using Thirdiplorer.Views.Preview;

namespace Thirdiplorer.Services.Shell
{
    /// <summary>미리보기 창을 띄운다. 파일 종류와 창의 대응은 여기 한 곳에서 정한다.</summary>
    public sealed class PreviewService : IPreviewService
    {
        private static readonly HashSet<string> AudioExtensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp3", ".wav", ".flac" };

        private static readonly HashSet<string> ImageExtensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".bmp", ".gif" };

        /// <summary>글로 읽을 수 있는 파일. 확장자가 없는 설정 파일(".gitignore")은 이름 전체가 확장자로 잡힌다.</summary>
        private static readonly HashSet<string> TextExtensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".txt", ".log", ".md", ".json", ".xml", ".csv", ".tsv", ".ini", ".cfg", ".conf", ".config", ".yml", ".yaml", ".toml",
                ".cs", ".xaml", ".csproj", ".props", ".targets", ".sln", ".slnx", ".editorconfig", ".gitignore",
                ".html", ".htm", ".css", ".js", ".ts", ".py", ".java", ".c", ".cpp", ".h", ".hpp", ".sql",
                ".bat", ".cmd", ".ps1", ".sh", ".reg", ".srt", ".smi"
            };

        private readonly IDialogService _dialogs;

        public PreviewService(IDialogService dialogs)
        {
            _dialogs = dialogs;
        }

        public bool ShowPreview(FileSystemInfo target, IReadOnlyList<FileSystemInfo> siblings)
        {
            if (target is DirectoryInfo directory)
            {
                ShowFolderInfo(directory);

                return true;
            }

            string extension = target.Extension;

            if (AudioExtensions.Contains(extension))
            {
                AudioPlayerViewModel viewModel = new AudioPlayerViewModel(target.FullName);
                AudioPlayerView window = new AudioPlayerView(viewModel, _dialogs);
                window.Owner = AppWindows.Owner;
                window.Show();

                // 실패는 예외가 아니라 Failed 이벤트로 오고, 창이 받아 안내한다.
                _ = viewModel.StartAsync();

                return true;
            }

            if (ImageExtensions.Contains(extension))
            {
                ShowImage(target, siblings);

                return true;
            }

            if (TextExtensions.Contains(extension))
            {
                ShowText(target.FullName);

                return true;
            }

            return false;
        }

        /// <summary>
        /// 그림 보기 창. 큰 사진은 디코딩에 시간이 걸리므로 백그라운드에서 읽은 뒤 창을 띄운다 —
        /// UI 스레드에서 읽으면 그동안 창 전체가 멈춘다.
        /// Space로 시작되어 기다릴 사람이 없으므로 <c>async void</c>이고, 본문 전체를 감싼다.
        /// </summary>
        private async void ShowImage(FileSystemInfo target, IReadOnlyList<FileSystemInfo> siblings)
        {
            try
            {
                // 창에 그릴 수 있는 크기와 화면 배율은 UI 스레드에서 미리 떠 간다.
                Size box = ImageViewerView.MaxImageSize;
                Window? owner = AppWindows.Owner;
                double dpiScale = owner != null ? VisualTreeHelper.GetDpi(owner).DpiScaleX : 1.0;

                // 넘겨 볼 때도 같은 방법으로 읽는다.
                Func<string, Task<LoadedImage>> load = path => Task.Run(() => ImageLoader.Load(path, box.Width, box.Height, dpiScale));

                LoadedImage image = await load(target.FullName);

                int index;
                IReadOnlyList<string> paths = ImagePaths(target, siblings, out index);

                ImageViewerView window = new ImageViewerView(new ImagePreviewViewModel(paths, index, image, load));
                window.Owner = AppWindows.Owner;
                window.Show();
            }
            catch (Exception ex)
            {
                // 손상되었거나 지원하지 않는 형식의 그림. 디코더(WIC)가 던지는 예외는 종류가 여럿이라 가려 받지 않는다.
                AppLog.Warn(ex);
                _dialogs.ShowMessage("이미지를 열 수 없습니다.");
            }
        }

        /// <summary>
        /// 목록에서 그림만 골라 낸 경로들과, 그 안에서 <paramref name="target"/>의 자리.
        /// 목록에 <paramref name="target"/>이 없으면(그럴 일은 없지만) 그것 하나만 돌려준다.
        /// </summary>
        internal static IReadOnlyList<string> ImagePaths(FileSystemInfo target, IReadOnlyList<FileSystemInfo> siblings, out int index)
        {
            List<string> paths = new List<string>();
            index = -1;

            foreach (FileSystemInfo sibling in siblings)
            {
                if (sibling is DirectoryInfo || !ImageExtensions.Contains(sibling.Extension))
                    continue;

                if (index < 0 && PathNames.AreSame(sibling.FullName, target.FullName))
                    index = paths.Count;

                paths.Add(sibling.FullName);
            }

            if (index >= 0)
                return paths;

            index = 0;

            return new List<string> { target.FullName };
        }

        /// <summary>
        /// 글 읽기 창. 네트워크 폴더의 파일은 읽는 데 시간이 걸릴 수 있어 백그라운드에서 읽은 뒤 창을 띄운다.
        /// Space로 시작되어 기다릴 사람이 없으므로 <c>async void</c>이고, 본문 전체를 감싼다.
        /// </summary>
        private async void ShowText(string filePath)
        {
            try
            {
                TextPreview preview = await Task.Run(() => TextPreviewLoader.Load(filePath));

                TextPreviewView window = new TextPreviewView(Path.GetFileName(filePath), preview.Text, preview.IsTruncated);
                window.Owner = AppWindows.Owner;
                window.Show();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // 다른 프로그램이 혼자 쓰려고 잡고 있거나 권한이 없는 파일.
                AppLog.Warn(ex);
                _dialogs.ShowMessage("파일을 읽을 수 없습니다.");
            }
            catch (Exception ex)
            {
                AppLog.Error(ex);
                _dialogs.ShowMessage("미리보기를 표시할 수 없습니다.");
            }
        }

        /// <summary>
        /// 폴더 정보 창. 파일이 아주 많은 폴더는 세는 데 시간이 걸려 백그라운드에서 센 뒤 창을 띄운다.
        /// Space로 시작되어 기다릴 사람이 없으므로 <c>async void</c>이고, 본문 전체를 감싼다.
        /// </summary>
        private async void ShowFolderInfo(DirectoryInfo directory)
        {
            try
            {
                FolderSummary? summary = await Task.Run(() => Summarize(directory));

                if (summary == null)
                {
                    _dialogs.ShowMessage("폴더 정보를 읽을 수 없습니다. 접근 권한을 확인하여 주십시오.");

                    return;
                }

                FolderInfoView window = new FolderInfoView(directory.FullName, summary.FolderCount, summary.FileCount, summary.TotalBytes);
                window.Owner = AppWindows.Owner;
                window.Show();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex);
                _dialogs.ShowMessage("폴더 정보를 표시할 수 없습니다.");
            }
        }

        /// <summary>폴더 바로 아래의 폴더 수 · 파일 수 · 파일 크기 합. 폴더를 읽을 수 없으면 null.</summary>
        private static FolderSummary? Summarize(DirectoryInfo directory)
        {
            FileInfo[] files;
            int folderCount;

            try
            {
                files = directory.GetFiles();
                folderCount = directory.GetDirectories().Length;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppLog.Warn(ex);

                return null;
            }

            long totalBytes = 0;

            foreach (FileInfo file in files)
            {
                try
                {
                    totalBytes += file.Length;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // 열거한 뒤 사라진 파일. 나머지 집계는 이어간다.
                    AppLog.Trace(ex);
                }
            }

            return new FolderSummary(folderCount, files.Length, totalBytes);
        }

        public void ShowSystemInfo()
        {
            int driveCount;
            string systemDrive;
            long totalBytes;
            long freeBytes;

            try
            {
                driveCount = DriveInfo.GetDrives().Length;
                systemDrive = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";

                DriveInfo drive = new DriveInfo(systemDrive);
                totalBytes = drive.TotalSize;
                freeBytes = drive.TotalFreeSpace;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                AppLog.Warn(ex);
                _dialogs.ShowMessage("드라이브 정보를 읽을 수 없습니다.");

                return;
            }

            // 트레이에서 여는 창이라 본 창이 최소화돼 있어도 뜨도록 Owner를 두지 않는다.
            SystemInfoView window = new SystemInfoView(driveCount, systemDrive, totalBytes, freeBytes, NetworkInterface.GetIsNetworkAvailable(), _dialogs);
            window.Show();
        }

        private sealed class FolderSummary
        {
            public FolderSummary(int folderCount, int fileCount, long totalBytes)
            {
                FolderCount = folderCount;
                FileCount = fileCount;
                TotalBytes = totalBytes;
            }

            public int FolderCount { get; }

            public int FileCount { get; }

            public long TotalBytes { get; }
        }
    }
}
