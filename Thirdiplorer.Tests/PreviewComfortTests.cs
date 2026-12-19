using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Media;
using Thirdiplorer.Services.Shell;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels.Explorer;
using Thirdiplorer.ViewModels.Preview;
using Xunit;

namespace Thirdiplorer.Tests
{
    /// <summary>검색 결과의 위치 열.</summary>
    public class SearchLocationTests
    {
        [Fact]
        public void LocationIsTheFolderThatHoldsTheEntry()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string file = temp.CreateFile(@"docs\plan.txt");
                string folder = temp.CreateDirectory(@"docs\archive");

                Assert.Equal(temp.Combine("docs"), FileListEntry.FromFile(new FileInfo(file)).Location);
                Assert.Equal(temp.Combine("docs"), FileListEntry.FromDirectory(new DirectoryInfo(folder)).Location);

                // 끝에 구분자가 붙은 경로로 만든 항목도 같은 폴더를 가리킨다.
                Assert.Equal(temp.Combine("docs"), FileListEntry.FromDirectory(new DirectoryInfo(folder + @"\")).Location);
            }
        }

        [Fact]
        public void DriveRootHasNoLocation()
        {
            string root = Path.GetPathRoot(Environment.SystemDirectory)!;

            Assert.Equal(string.Empty, FileListEntry.FromDirectory(new DirectoryInfo(root)).Location);
        }

        /// <summary>화면은 이 알림을 받아 위치 열을 보이고 감춘다.</summary>
        [Fact]
        public void ViewIsToldWhenSearchResultsAppearAndWhenTheyGoAway()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile(@"sub\plan.txt");
                    await shell.OpenAsync(shell.Temp.Path);

                    List<bool> seen = new List<bool>();
                    PropertyChangedEventHandler handler = (sender, e) =>
                    {
                        if (e.PropertyName == nameof(FileListViewModel.IsShowingSearch))
                            seen.Add(shell.FileList.IsShowingSearch);
                    };
                    shell.FileList.PropertyChanged += handler;

                    shell.Settings.IncludeSubfolders = true;
                    shell.PathBar.SearchKeyword = "plan";
                    shell.PathBar.SearchCommand.Execute(null);
                    await UiThread.WaitAsync(() => shell.FileList.IsShowingSearch, "검색 결과가 뜨기");

                    Assert.Equal(shell.Temp.Combine("sub"), shell.Entry("plan.txt").Location);

                    await shell.OpenAsync(shell.Temp.Combine("sub"));
                    shell.FileList.PropertyChanged -= handler;

                    Assert.Equal(new[] { true, false }, seen);
                }
            });
        }
    }

    /// <summary>그림 보기 창의 넘겨 보기. 창 없이 논리만 본다.</summary>
    public class ImagePreviewViewModelTests
    {
        private static readonly string[] Paths = { @"C:\photos\a.png", @"C:\photos\b.png", @"C:\photos\c.png" };

        [Fact]
        public async Task NextAndPreviousWrapAround()
        {
            PendingImages images = new PendingImages();
            ImagePreviewViewModel viewModel = new ImagePreviewViewModel(Paths, 2, images.Picture("c"), images.Load);

            Assert.Equal("c.png · 3/3", viewModel.Caption);

            Task moving = viewModel.ShowNextAsync();
            images.Complete(Paths[0]);
            await moving;

            Assert.Equal(Paths[0], viewModel.CurrentPath);
            Assert.Same(images.Loaded[Paths[0]], viewModel.Image);
            Assert.Equal("a.png · 1/3", viewModel.Caption);

            moving = viewModel.ShowPreviousAsync();
            images.Complete(Paths[2]);
            await moving;

            Assert.Equal(Paths[2], viewModel.CurrentPath);
            Assert.Equal("c.png · 3/3", viewModel.Caption);
        }

        [Fact]
        public async Task SingleImageShowsOnlyItsNameAndDoesNotMove()
        {
            PendingImages images = new PendingImages();
            LoadedImage first = images.Picture("only");
            ImagePreviewViewModel viewModel = new ImagePreviewViewModel(new[] { @"C:\photos\only.png" }, 0, first, images.Load);

            await viewModel.ShowNextAsync();
            await viewModel.ShowPreviousAsync();

            Assert.Equal("only.png", viewModel.Caption);
            Assert.Same(first, viewModel.Image);
            Assert.Empty(images.Requested);
        }

        /// <summary>빠르게 두 번 넘기면 앞의 그림이 뒤늦게 도착할 수 있다. 그것이 지금 그림을 덮으면 안 된다.</summary>
        [Fact]
        public async Task ImageThatArrivesLateIsDropped()
        {
            PendingImages images = new PendingImages();
            ImagePreviewViewModel viewModel = new ImagePreviewViewModel(Paths, 0, images.Picture("a"), images.Load);

            Task toSecond = viewModel.ShowNextAsync();
            Task toThird = viewModel.ShowNextAsync();

            // 눌린 것은 곧바로 설명에 보인다.
            Assert.Equal("c.png · 3/3", viewModel.Caption);

            images.Complete(Paths[2]);
            await toThird;
            images.Complete(Paths[1]);
            await toSecond;

            Assert.Same(images.Loaded[Paths[2]], viewModel.Image);
            Assert.Equal("c.png · 3/3", viewModel.Caption);
        }

        [Fact]
        public async Task BrokenImageIsReportedInTheCaptionAndBrowsingGoesOn()
        {
            PendingImages images = new PendingImages();
            ImagePreviewViewModel viewModel = new ImagePreviewViewModel(Paths, 0, images.Picture("a"), images.Load);

            Task moving = viewModel.ShowNextAsync();
            images.Fail(Paths[1]);
            await moving;

            Assert.Null(viewModel.Image);
            Assert.Equal("b.png · 2/3 — 열 수 없는 그림입니다", viewModel.Caption);

            moving = viewModel.ShowNextAsync();
            images.Complete(Paths[2]);
            await moving;

            Assert.NotNull(viewModel.Image);
            Assert.Equal("c.png · 3/3", viewModel.Caption);
        }

        [Fact]
        public void OnlyImagesOfTheListAreBrowsedInListOrder()
        {
            List<FileSystemInfo> siblings = new List<FileSystemInfo>
            {
                new DirectoryInfo(@"C:\photos\album.png"),
                new FileInfo(@"C:\photos\a.png"),
                new FileInfo(@"C:\photos\notes.txt"),
                new FileInfo(@"C:\photos\B.JPG"),
                new FileInfo(@"C:\photos\c.gif")
            };

            int index;
            IReadOnlyList<string> paths = PreviewService.ImagePaths(new FileInfo(@"C:\photos\b.jpg"), siblings, out index);

            Assert.Equal(new[] { @"C:\photos\a.png", @"C:\photos\B.JPG", @"C:\photos\c.gif" }, paths);
            Assert.Equal(1, index);
        }

        [Fact]
        public void ImageMissingFromTheListIsShownAlone()
        {
            int index;
            IReadOnlyList<string> paths = PreviewService.ImagePaths(
                new FileInfo(@"C:\photos\b.jpg"), new List<FileSystemInfo> { new FileInfo(@"C:\photos\a.png") }, out index);

            Assert.Equal(new[] { @"C:\photos\b.jpg" }, paths);
            Assert.Equal(0, index);
        }

        /// <summary>미리보기는 목록을 화면에 보이는 순서대로 받는다 — 그래야 →가 바로 아랫줄의 그림으로 간다.</summary>
        [Fact]
        public void PreviewReceivesTheListInViewOrder()
        {
            UiThread.Run(async () =>
            {
                using (TestShell shell = new TestShell())
                {
                    shell.Temp.CreateFile("b.png");
                    shell.Temp.CreateFile("a.png");
                    shell.Temp.CreateFile("c10.png");
                    shell.Temp.CreateFile("c2.png");
                    shell.Temp.CreateDirectory("album");
                    await shell.OpenAsync(shell.Temp.Path);

                    shell.Commands.Preview(shell.Entry("b.png"));

                    Assert.Equal(new[] { shell.Temp.Combine("b.png") }, shell.Preview.Previewed);
                    Assert.Equal(shell.Names, shell.Preview.Siblings);
                    Assert.Equal(new[] { "album", "a.png", "b.png", "c2.png", "c10.png" }, shell.Preview.Siblings);
                }
            });
        }

        /// <summary>테스트가 원하는 순서로 끝낼 수 있는 그림 읽기.</summary>
        private sealed class PendingImages
        {
            private readonly Dictionary<string, TaskCompletionSource<LoadedImage>> _pending = new Dictionary<string, TaskCompletionSource<LoadedImage>>();

            /// <summary>읽어 달라고 한 경로(순서대로).</summary>
            public List<string> Requested { get; } = new List<string>();

            /// <summary>읽기를 끝낸 그림.</summary>
            public Dictionary<string, LoadedImage> Loaded { get; } = new Dictionary<string, LoadedImage>();

            public Task<LoadedImage> Load(string path)
            {
                TaskCompletionSource<LoadedImage> source = new TaskCompletionSource<LoadedImage>();

                Requested.Add(path);
                _pending[path] = source;

                return source.Task;
            }

            public void Complete(string path)
            {
                LoadedImage image = Picture(path);

                Loaded[path] = image;
                _pending[path].SetResult(image);
            }

            public void Fail(string path)
            {
                _pending[path].SetException(new FileFormatException("broken"));
            }

            public LoadedImage Picture(string name)
            {
                BitmapSource bitmap = BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgr24, null, new byte[12], 6);
                bitmap.Freeze();

                return new LoadedImage(bitmap, 2, 2);
            }
        }
    }

    public class TextPreviewLoaderTests
    {
        [Fact]
        public void Utf8IsReadWithOrWithoutByteOrderMark()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string withMark = temp.Combine("bom.txt");
                string without = temp.Combine("plain.txt");
                File.WriteAllText(withMark, "한글 abc\r\n둘째 줄", new UTF8Encoding(true));
                File.WriteAllText(without, "한글 abc\r\n둘째 줄", new UTF8Encoding(false));

                TextPreview first = TextPreviewLoader.Load(withMark);
                TextPreview second = TextPreviewLoader.Load(without);

                // BOM은 글에 섞여 나오지 않는다.
                Assert.Equal("한글 abc\r\n둘째 줄", first.Text);
                Assert.Equal("한글 abc\r\n둘째 줄", second.Text);
                Assert.False(first.IsTruncated);
            }
        }

        [Fact]
        public void Utf16IsReadByItsByteOrderMark()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string little = temp.Combine("le.txt");
                string big = temp.Combine("be.txt");
                File.WriteAllText(little, "메모 memo", new UnicodeEncoding(false, true));
                File.WriteAllText(big, "메모 memo", new UnicodeEncoding(true, true));

                Assert.Equal("메모 memo", TextPreviewLoader.Load(little).Text);
                Assert.Equal("메모 memo", TextPreviewLoader.Load(big).Text);
            }
        }

        /// <summary>옛 프로그램이 만든 파일(한국어 Windows는 코드 페이지 949)은 UTF-8로 풀리지 않는다. 그때는 시스템 코드 페이지로 본다.</summary>
        [Fact]
        public void BytesThatAreNotUtf8AreReadWithTheSystemCodePage()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                // 코드 페이지 949의 "한글".
                byte[] bytes = { 0xC7, 0xD1, 0xB1, 0xDB };
                string path = temp.Combine("legacy.txt");
                File.WriteAllBytes(path, bytes);

                string text = TextPreviewLoader.Load(path).Text;

                Assert.Equal(TextPreviewLoader.FallbackEncoding.GetString(bytes), text);

                if (TextPreviewLoader.FallbackEncoding.CodePage == 949)
                    Assert.Equal("한글", text);
            }
        }

        /// <summary>앞부분만 읽으면 마지막 글자가 바이트 중간에서 잘릴 수 있다. 그것 때문에 UTF-8이 아니라고 판단하면 글 전체가 깨진다.</summary>
        [Fact]
        public void LongFileIsCutWithoutBreakingTheLastCharacter()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string path = temp.Combine("long.log");
                string head = "한" + new string('a', TextPreviewLoader.MaxBytes - 4);

                // "한"(3바이트) + a… 로 한도보다 1바이트 모자라게 채운 뒤 "글"(3바이트)을 두면 "글"의 첫 바이트에서 잘린다.
                File.WriteAllText(path, head + "글 이 뒤는 읽지 않는다", new UTF8Encoding(false));

                TextPreview preview = TextPreviewLoader.Load(path);

                Assert.True(preview.IsTruncated);
                Assert.Equal(head, preview.Text);
            }
        }

        [Fact]
        public void EmptyFileAndNulBytesAreHandled()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string empty = temp.Combine("empty.txt");
                string binary = temp.Combine("binary.txt");
                File.WriteAllBytes(empty, Array.Empty<byte>());
                File.WriteAllBytes(binary, new byte[] { (byte)'a', 0, (byte)'b' });

                Assert.Equal(string.Empty, TextPreviewLoader.Load(empty).Text);
                Assert.False(TextPreviewLoader.Load(empty).IsTruncated);

                // 글 상자는 NUL에서 글을 끊으므로 빈칸으로 바꿔 끝까지 보인다.
                Assert.Equal("a b", TextPreviewLoader.Load(binary).Text);
            }
        }

        /// <summary>다른 프로그램이 쓰고 있는 로그도 읽을 수 있어야 한다.</summary>
        [Fact]
        public void FileBeingWrittenCanBeRead()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string path = temp.Combine("live.log");

                using (FileStream writer = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    writer.Write(Encoding.UTF8.GetBytes("line 1\n"));
                    writer.Flush();

                    Assert.Equal("line 1\n", TextPreviewLoader.Load(path).Text);
                }
            }
        }

        [Fact]
        public void MissingFileThrowsAnIoError()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                Assert.ThrowsAny<IOException>(() => TextPreviewLoader.Load(temp.Combine("none.txt")));
            }
        }
    }
}
