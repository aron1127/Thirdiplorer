using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Media;
using Thirdiplorer.Tests.Support;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class ImageLoaderTests
    {
        [Theory]
        // 화면에 다 들어가는 그림은 그대로 푼다.
        [InlineData(800, 600, 800, 1000, 1000, 1.0, 0)]
        // 넓은 그림은 보일 폭만큼만.
        [InlineData(3000, 200, 3000, 1000, 1000, 1.0, 1000)]
        // 높이가 먼저 걸리면 그 비율로.
        [InlineData(2000, 4000, 2000, 1000, 1000, 1.0, 500)]
        // 화면 배율만큼 픽셀이 더 필요하다.
        [InlineData(3000, 200, 3000, 1000, 1000, 1.5, 1500)]
        // 인쇄용(300dpi) 사진: 화면 크기는 작지만 픽셀이 많다. 보일 크기만큼만 푼다.
        [InlineData(960, 640, 3000, 1000, 1000, 1.0, 960)]
        // 배율을 곱해도 원본보다 크게 풀지는 않는다.
        [InlineData(800, 600, 800, 1000, 1000, 2.0, 0)]
        public void DecodeWidthIsWhatTheScreenNeeds(double width, double height, int pixelWidth, double maxWidth, double maxHeight, double dpiScale, int expected)
        {
            Assert.Equal(expected, ImageLoader.DecodeWidth(width, height, pixelWidth, maxWidth, maxHeight, dpiScale));
        }

        [Fact]
        public void LargeImageIsDecodedSmallButReportsItsRealSize()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string path = temp.Combine("wide.png");
                WritePng(path, 3000, 200);

                LoadedImage image = ImageLoader.Load(path, 1000, 1000, 1.0);

                Assert.Equal(1000, image.Bitmap.PixelWidth);

                // PNG는 해상도를 미터당 픽셀로 적어 96dpi가 정확히 돌아오지 않는다(3000.4…).
                Assert.InRange(image.Width, 2999, 3001);
                Assert.InRange(image.Height, 199, 201);
                Assert.True(image.Bitmap.IsFrozen);
            }
        }

        [Fact]
        public void SmallImageIsLeftAsItIsAndTheFileIsReleased()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string path = temp.Combine("small.png");
                WritePng(path, 120, 80);

                LoadedImage image = ImageLoader.Load(path, 1000, 1000, 1.0);

                Assert.Equal(120, image.Bitmap.PixelWidth);

                // 창이 떠 있는 동안에도 파일을 옮기거나 지울 수 있어야 한다.
                File.Move(path, temp.Combine("moved.png"));
            }
        }

        [Fact]
        public void ImageEditedAfterItWasShownIsReadAgain()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string path = temp.Combine("edited.png");
                WritePng(path, 120, 80);

                // 먼저 본 그림이 아직 살아 있다(미리보기 창이 떠 있거나 아직 수거되지 않았다).
                LoadedImage before = ImageLoader.Load(path, 1000, 1000, 1.0);

                // 같은 이름으로 다른 그림을 저장했다(그림판에서 고쳐 저장한 것처럼).
                WritePng(path, 200, 50);

                LoadedImage after = ImageLoader.Load(path, 1000, 1000, 1.0);

                Assert.Equal(200, after.Bitmap.PixelWidth);
                Assert.Equal(50, after.Bitmap.PixelHeight);
                GC.KeepAlive(before);
            }
        }

        [Fact]
        public void BrokenImageThrows()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string path = temp.CreateFile("broken.png", "not an image");

                Assert.ThrowsAny<System.Exception>(() => ImageLoader.Load(path, 1000, 1000, 1.0));
            }
        }

        private static void WritePng(string path, int width, int height)
        {
            int stride = width * 3;
            BitmapSource source = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, new byte[stride * height], stride);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(source));

            using (FileStream stream = File.Create(path))
            {
                encoder.Save(stream);
            }
        }
    }

    public class ShellIconProviderTests
    {
        [Fact]
        public void FolderAndExtensionIconsAreReturnedFrozen()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                BitmapSource? folder = ShellIconProvider.GetDirectoryIcon(temp.Path);
                BitmapSource? text = ShellIconProvider.GetExtensionIcon(".txt");
                BitmapSource? none = ShellIconProvider.GetExtensionIcon(string.Empty);

                Assert.NotNull(folder);
                Assert.NotNull(text);
                Assert.NotNull(none);
                Assert.True(folder!.IsFrozen);
                Assert.True(text!.PixelWidth > 0);
            }
        }
    }
}
