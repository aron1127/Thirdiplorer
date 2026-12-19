using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace Thirdiplorer.Services.Media
{
    /// <summary>미리보기용으로 읽은 그림과, 줄이기 전 원래 크기.</summary>
    public sealed class LoadedImage
    {
        public LoadedImage(BitmapSource bitmap, double width, double height)
        {
            Bitmap = bitmap;
            Width = width;
            Height = height;
        }

        /// <summary>얼려 둔(Freeze) 그림. 어느 스레드에서든 그릴 수 있다.</summary>
        public BitmapSource Bitmap { get; }

        /// <summary>그림의 원래 너비(장치 독립 픽셀). 화면에 맞춰 덜 디코딩했어도 원래 값이다.</summary>
        public double Width { get; }

        public double Height { get; }
    }

    /// <summary>
    /// 미리보기에 띄울 그림을 읽는다. 창을 모르므로 스레드 풀에서 부를 수 있다.
    ///
    /// <b>화면에 보일 만큼만 디코딩한다.</b> 8000×6000 사진을 그대로 풀면 190MB가 넘고 몇 초가 걸리는데,
    /// 화면에는 어차피 줄여서 그린다. 먼저 머리 정보만 읽어 크기를 알아낸 뒤, 보일 크기보다 크면
    /// 그 폭으로 디코딩한다. 작은 그림은 손대지 않는다(키우지 않는다).
    /// </summary>
    internal static class ImageLoader
    {
        /// <param name="maxWidth">그림을 그릴 수 있는 최대 너비(장치 독립 픽셀).</param>
        /// <param name="maxHeight">최대 높이(장치 독립 픽셀).</param>
        /// <param name="dpiScale">화면 배율(100%면 1.0, 150%면 1.5). 그만큼 픽셀이 더 필요하다.</param>
        /// <exception cref="Exception">손상되었거나 지원하지 않는 형식이면 WIC가 여러 종류의 예외를 던진다.</exception>
        public static LoadedImage Load(string filePath, double maxWidth, double maxHeight, double dpiScale)
        {
            double width;
            double height;
            int pixelWidth;

            // 쓰는 중이거나 곧 지워질 파일도 읽을 수 있게 공유를 넓게 연다.
            using (FileStream stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                // DelayCreation + None: 픽셀은 풀지 않고 머리 정보만 읽는다.
                BitmapFrame frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];

                width = frame.Width;
                height = frame.Height;
                pixelWidth = frame.PixelWidth;
            }

            BitmapImage bitmap = new BitmapImage();
            bitmap.BeginInit();

            // 기본값(OnDemand)은 파일을 열어 둔 채 유지해 창이 떠 있는 동안 그 파일을 지우거나
            // 이름을 바꿀 수 없게 한다. OnLoad는 전부 읽고 곧바로 닫는다. UriSource보다 먼저 정해야 한다.
            bitmap.CacheOption = BitmapCacheOption.OnLoad;

            // WPF는 같은 경로의 그림을 앱 안에서 기억해 두고 다시 준다. 그러면 그림을 고쳐 저장한 뒤 다시 미리보아도
            // 예전 그림이 보인다 — 늘 파일에서 새로 읽는다.
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;

            int decodeWidth = DecodeWidth(width, height, pixelWidth, maxWidth, maxHeight, dpiScale);

            if (decodeWidth > 0)
                bitmap.DecodePixelWidth = decodeWidth;

            bitmap.UriSource = new Uri(filePath, UriKind.Absolute);
            bitmap.EndInit();

            // 만든 스레드에 묶이지 않도록 얼린다.
            bitmap.Freeze();

            return new LoadedImage(bitmap, width, height);
        }

        /// <summary>
        /// 디코딩할 픽셀 너비. 원본 그대로 풀어도 되면 0.
        /// 화면에 그려질 너비(원래 크기와 최대 크기 중 작은 쪽)에 배율을 곱한 만큼만 있으면 된다.
        /// </summary>
        internal static int DecodeWidth(double width, double height, int pixelWidth, double maxWidth, double maxHeight, double dpiScale)
        {
            if (width <= 0 || height <= 0 || maxWidth <= 0 || maxHeight <= 0)
                return 0;

            double shown = width * Math.Min(1.0, Math.Min(maxWidth / width, maxHeight / height));
            int needed = (int)Math.Ceiling(shown * Math.Max(1.0, dpiScale));

            return needed < pixelWidth ? Math.Max(1, needed) : 0;
        }
    }
}
