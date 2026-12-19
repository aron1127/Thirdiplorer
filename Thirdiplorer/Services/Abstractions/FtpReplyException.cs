using System;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>
    /// FTP 서버가 명령을 거절했다(응답 코드 4xx · 5xx). <see cref="IFtpService"/>의 구현이 라이브러리의 예외를 이것으로 바꿔 올린다 —
    /// 부르는 쪽이 라이브러리 타입이나 예외 문구의 모양에 기대지 않고 코드와 서버 문구를 얻게 하기 위해서다.
    /// </summary>
    public sealed class FtpReplyException : Exception
    {
        public FtpReplyException(string code, string text, Exception? innerException = null)
            : base(string.Format("{0} ({1})", text, code), innerException)
        {
            Code = code;
            Text = text;
        }

        /// <summary>세 자리 응답 코드("550"). 로그인 실패는 "530"이다.</summary>
        public string Code { get; }

        /// <summary>서버가 보낸 문구("No such file").</summary>
        public string Text { get; }
    }
}
