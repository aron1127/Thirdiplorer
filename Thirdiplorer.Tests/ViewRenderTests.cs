using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Thirdiplorer.Services.Media;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels.Preview;
using Thirdiplorer.Views.Dialogs;
using Thirdiplorer.Views.Preview;
using Thirdiplorer.Views.Shell;
using Xunit;

namespace Thirdiplorer.Tests
{
    /// <summary>
    /// 창을 실제로 만들어 그려 본다. XAML이 깨졌거나(없는 리소스 · 잘못된 속성) 바인딩이 끊겼으면 여기서 걸린다 —
    /// ViewModel 테스트는 화면을 만들지 않으므로 이런 오류를 잡지 못한다.
    ///
    /// 창은 화면 밖 좌표에 초점을 받지 않게 띄우므로 눈에 보이지 않고 작업을 방해하지 않는다.
    /// 그린 그림은 <see cref="OutputDirectory"/>에 PNG로 남아, 겉모습을 사람이 확인할 수 있다.
    ///
    /// <b>테스트 메서드는 하나뿐이다.</b> <see cref="Application"/>은 프로세스에 하나만 만들 수 있고 그것을 만든 스레드에 묶이므로,
    /// 리소스를 쓰는 창은 모두 같은 스레드(한 번의 <see cref="UiThread.Run"/>)에서 만들어야 한다.
    /// </summary>
    public class ViewRenderTests
    {
        /// <summary>그림을 남기는 폴더. 돌릴 때마다 덮어쓴다.</summary>
        internal static string OutputDirectory
        {
            get { return Path.Combine(Path.GetTempPath(), "Thirdiplorer.Tests", "render"); }
        }

        [Fact]
        public void EveryWindowRendersWithoutBindingErrors()
        {
            UiThread.Run(async () =>
            {
                Directory.CreateDirectory(OutputDirectory);

                UseAppResources();

                // 앱의 리소스 사전(색 · 붓 · 스타일)을 올린다. Run을 부르지 않으므로 OnStartup은 돌지 않는다.
                App app = new App();
                app.InitializeComponent();

                BindingErrorListener errors = BindingErrorListener.Attach();

                try
                {
                    using (TestShell shell = new TestShell())
                    {
                        shell.Temp.CreateFile(@"docs\report.txt", "hello");
                        shell.Temp.CreateFile(@"docs\photo.jpg");
                        shell.Temp.CreateDirectory(@"docs\archive");
                        shell.Ftp.Directories.Add("/pub");
                        shell.Ftp.Files["/readme.txt"] = 1234;

                        await shell.OpenAsync(shell.Temp.Combine("docs"));

                        MainWindow window = new MainWindow(shell.Main);
                        await ShowOffScreenAsync(window);

                        Save(window, "main-explorer");

                        // 검색 결과: 위치 열이 나타난다. 폴더로 돌아가면 다시 감춰진다(다음 그림에서 확인).
                        shell.PathBar.SearchKeyword = "report";
                        shell.PathBar.SearchCommand.Execute(null);
                        await UiThread.WaitAsync(() => shell.FileList.IsShowingSearch, "검색 결과가 뜨기");
                        await SettleAsync(window);
                        Save(window, "main-search");
                        await shell.OpenAsync(shell.Temp.Combine("docs"));
                        await SettleAsync(window);

                        // 복사 중: 표시줄에 진행 문구와 막대가 보인다.
                        shell.Status.ShowProgress("복사 중 3/10  photo.jpg  42%", 0.42);
                        await SettleAsync(window);
                        Save(window, "main-progress");
                        shell.Status.ClearProgress();

                        shell.Main.ShowManagerCommand.Execute(null);
                        await SettleAsync(window);
                        Save(window, "main-manager");

                        shell.Main.ShowSharingCommand.Execute(null);
                        shell.Main.Sharing.Host = "ftp.example.com";
                        shell.Main.Sharing.ConnectCommand.Execute("secret");
                        await shell.WaitIdleAsync();
                        await SettleAsync(window);
                        Save(window, "main-sharing");

                        shell.Main.ShowExplorerCommand.Execute(null);
                        window.Close();

                        await RenderAsync(new MessageDialogView("복사하지 못한 항목이 있습니다.\n\nreport.txt — 다른 프로그램이 사용 중입니다"), "dialog-message");
                        await RenderAsync(new ConfirmDialogView("\"report.txt\" 이(가) 이미 있습니다. 덮어쓰시겠습니까?", true), "dialog-confirm");
                        await RenderAsync(new ConfirmDialogView("\"report.txt\"을(를) 완전히 삭제하시겠습니까?\n휴지통으로 가지 않으며 되돌릴 수 없습니다.", false, true), "dialog-confirm-irreversible");
                        await RenderAsync(new InputDialogView("새 이름을 입력하여 주십시오.", "report.txt", 6), "dialog-input");

                        await RenderAsync(new FolderInfoView(shell.Temp.Path, 3, 12, 123456789), "preview-folder");
                        await RenderAsync(new SystemInfoView(3, @"C:\", 512L * 1024 * 1024 * 1024, 100L * 1024 * 1024 * 1024, true, shell.Dialogs), "preview-system");

                        LoadedImage picture = new LoadedImage(CreateImage(400, 240), 400, 240);
                        ImagePreviewViewModel images = new ImagePreviewViewModel(
                            new List<string> { @"C:\photos\a.png", @"C:\photos\holiday.jpg", @"C:\photos\c.png" }, 1, picture, path => Task.FromResult(picture));
                        await RenderAsync(new ImageViewerView(images), "preview-image");

                        await RenderAsync(new TextPreviewView("report.log", "2026-11-16 09:00:01 시작\n2026-11-16 09:00:02 설정을 읽었습니다\n\tindented line\n" + new string('가', 200), true), "preview-text");

                        // 재생은 시작하지 않는다(소리 장치가 필요하다). 창의 XAML만 확인한다.
                        AudioPlayerViewModel audio = new AudioPlayerViewModel(shell.Temp.Combine("none.wav"));
                        audio.TimeText = AudioPlayerViewModel.FormatTime(TimeSpan.FromSeconds(83), TimeSpan.FromSeconds(296));
                        await RenderAsync(new AudioPlayerView(audio, shell.Dialogs), "preview-audio");
                    }
                }
                finally
                {
                    errors.Detach();
                }

                Assert.True(errors.Messages.Count == 0, "바인딩 오류:\n" + string.Join("\n", errors.Messages));
            });
        }

        /// <summary>
        /// XAML의 "/Resources/Colors.xaml" · "/Assets/AppIcon.png" 같은 경로가 앱 어셈블리를 가리키게 한다.
        ///
        /// WPF는 이런 경로를 "실행 파일의 어셈블리"에서 찾는데, 테스트에서는 그것이 테스트 실행기라 리소스를 찾지 못한다.
        /// <see cref="Application.ResourceAssembly"/>의 공개 설정자는 관리 코드로 시작한 프로세스에서 쓸 수 없으므로
        /// (실행 파일의 어셈블리로 고정돼 있다) 그 뒤의 필드를 직접 바꾼다. 테스트에서만 하는 일이다.
        /// </summary>
        private static void UseAppResources()
        {
            FieldInfo? field = typeof(Application).GetField("_resourceAssembly", BindingFlags.NonPublic | BindingFlags.Static);

            Assert.True(field != null, "WPF 내부 구조가 바뀌어 리소스 어셈블리를 지정할 수 없습니다. 이 테스트의 준비 방법을 고쳐야 합니다.");

            field!.SetValue(null, typeof(App).Assembly);
        }

        /// <summary>창을 화면 밖에 띄워 그리고 닫는다.</summary>
        private static async Task RenderAsync(Window window, string name)
        {
            await ShowOffScreenAsync(window);
            Save(window, name);
            window.Close();
        }

        private static async Task ShowOffScreenAsync(Window window)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -30000;
            window.Top = -30000;
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.Show();

            await SettleAsync(window);
        }

        /// <summary>바인딩 · 배치 · 그리기가 끝날 때까지 기다린다.</summary>
        private static async Task SettleAsync(Window window)
        {
            await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
        }

        private static void Save(Window window, string name)
        {
            int width = (int)Math.Ceiling(window.ActualWidth);
            int height = (int)Math.Ceiling(window.ActualHeight);

            Assert.True(width > 0 && height > 0, name + " 창의 크기가 없습니다.");

            RenderTargetBitmap bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));

            using (FileStream stream = File.Create(Path.Combine(OutputDirectory, name + ".png")))
            {
                encoder.Save(stream);
            }
        }

        private static BitmapSource CreateImage(int width, int height)
        {
            int stride = width * 3;
            byte[] pixels = new byte[stride * height];

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = (byte)(i % 251);
            }

            BitmapSource image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, pixels, stride);
            image.Freeze();

            return image;
        }

        /// <summary>WPF가 내는 바인딩 오류(없는 속성 이름 등)를 모은다. 평소에는 디버그 출력에만 나와 지나치기 쉽다.</summary>
        private sealed class BindingErrorListener : TraceListener
        {
            private SourceLevels _previousLevel;

            public List<string> Messages { get; } = new List<string>();

            public static BindingErrorListener Attach()
            {
                BindingErrorListener listener = new BindingErrorListener();

                PresentationTraceSources.Refresh();
                listener._previousLevel = PresentationTraceSources.DataBindingSource.Switch.Level;
                PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;
                PresentationTraceSources.DataBindingSource.Listeners.Add(listener);

                return listener;
            }

            public void Detach()
            {
                PresentationTraceSources.DataBindingSource.Listeners.Remove(this);
                PresentationTraceSources.DataBindingSource.Switch.Level = _previousLevel;
            }

            public override void Write(string? message)
            {
            }

            public override void WriteLine(string? message)
            {
                if (!string.IsNullOrWhiteSpace(message))
                    Messages.Add(message);
            }
        }
    }
}
