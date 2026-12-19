using System;
using System.IO;
using System.Text;

namespace Thirdiplorer.Services.Media
{
    /// <summary>미리보기용으로 읽은 글.</summary>
    internal sealed class TextPreview
    {
        public TextPreview(string text, bool isTruncated)
        {
            Text = text;
            IsTruncated = isTruncated;
        }

        public string Text { get; }

        /// <summary>파일이 길어 앞부분만 읽었는지.</summary>
        public bool IsTruncated { get; }
    }

    /// <summary>
    /// 미리보기에 띄울 글을 읽는다. 창을 모르므로 스레드 풀에서 부를 수 있다.
    ///
    /// <b>앞부분만 읽는다.</b> 몇 GB짜리 로그를 통째로 읽으면 메모리도 시간도 감당할 수 없고, 미리보기는 훑어보는 용도다.
    ///
    /// <b>인코딩 판별</b>은 BOM → UTF-8 → 시스템 코드 페이지 순이다. BOM이 없는 파일은 UTF-8로 엄격하게 풀어 보고,
    /// UTF-8이 아닌 바이트가 나오면 옛 프로그램이 쓰던 시스템 코드 페이지(한국어 Windows는 949)로 본다.
    /// </summary>
    internal static class TextPreviewLoader
    {
        /// <summary>읽는 최대 크기(256KB).</summary>
        internal const int MaxBytes = 262144;

        /// <summary>잘못된 바이트를 만나면 다른 글자로 바꾸지 않고 예외를 던지는 UTF-8.</summary>
        private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

        private static readonly Lazy<Encoding> SystemCodePage = new Lazy<Encoding>(FindSystemCodePage);

        /// <summary>UTF-8이 아닌 파일을 풀 때 쓰는 인코딩(시스템 코드 페이지).</summary>
        internal static Encoding FallbackEncoding
        {
            get { return SystemCodePage.Value; }
        }

        /// <exception cref="IOException">파일을 열거나 읽을 수 없다.</exception>
        /// <exception cref="UnauthorizedAccessException">읽을 권한이 없다.</exception>
        public static TextPreview Load(string filePath)
        {
            byte[] bytes;
            int count;
            bool truncated;

            // 쓰는 중인 로그도 읽을 수 있게 공유를 넓게 연다.
            using (FileStream stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                bytes = new byte[(int)Math.Min(stream.Length, MaxBytes)];
                count = stream.ReadAtLeast(bytes, bytes.Length, false);
                truncated = stream.Length > count;
            }

            // 글 상자는 NUL에서 글을 끊는다. 실수로 열린 이진 파일도 끝까지 보이게 빈칸으로 바꾼다.
            return new TextPreview(Decode(bytes, count, truncated).Replace('\0', ' '), truncated);
        }

        /// <summary>바이트를 글로 바꾼다. <paramref name="truncated"/>면 끝의 잘린 글자는 버린다.</summary>
        internal static string Decode(byte[] bytes, int count, bool truncated)
        {
            if (StartsWith(bytes, count, 0xEF, 0xBB, 0xBF))
                return Decode(Encoding.UTF8, bytes, 3, count - 3, truncated);

            if (StartsWith(bytes, count, 0xFF, 0xFE))
                return Decode(Encoding.Unicode, bytes, 2, count - 2, truncated);

            if (StartsWith(bytes, count, 0xFE, 0xFF))
                return Decode(Encoding.BigEndianUnicode, bytes, 2, count - 2, truncated);

            try
            {
                return Decode(StrictUtf8, bytes, 0, count, truncated);
            }
            catch (DecoderFallbackException)
            {
                return Decode(FallbackEncoding, bytes, 0, count, truncated);
            }
        }

        /// <summary>
        /// 앞부분만 읽었으면 마지막 글자가 바이트 중간에서 잘렸을 수 있다. 그때는 디코더를 비우지 않아(flush = false)
        /// 잘린 글자를 오류나 깨진 글자로 만들지 않고 버린다.
        /// </summary>
        private static string Decode(Encoding encoding, byte[] bytes, int offset, int count, bool truncated)
        {
            Decoder decoder = encoding.GetDecoder();
            char[] chars = new char[encoding.GetMaxCharCount(count)];
            int length = decoder.GetChars(bytes, offset, count, chars, 0, !truncated);

            return new string(chars, 0, length);
        }

        private static bool StartsWith(byte[] bytes, int count, params byte[] prefix)
        {
            if (count < prefix.Length)
                return false;

            for (int i = 0; i < prefix.Length; i++)
            {
                if (bytes[i] != prefix[i])
                    return false;
            }

            return true;
        }

        /// <summary>
        /// 시스템 코드 페이지의 인코딩. .NET은 기본으로 유니코드 계열만 알고 있어 코드 페이지 공급자를 먼저 등록한다.
        /// 등록한 뒤의 0번은 "시스템 코드 페이지"다. 시스템이 UTF-8을 쓰도록 설정돼 있으면 UTF-8이 돌아온다.
        /// </summary>
        private static Encoding FindSystemCodePage()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            return Encoding.GetEncoding(0);
        }
    }
}
