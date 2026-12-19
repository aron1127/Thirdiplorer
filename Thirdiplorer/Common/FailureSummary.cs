using System.Collections.Generic;
using System.Text;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 여러 항목을 처리하다 모은 실패를 안내창 하나에 담을 글로 만든다.
    /// 파일 복사 · 이동 · 삭제와 FTP 전송 · 삭제가 같은 모양을 쓴다 — 항목마다 창을 띄우면 백 개가 실패했을 때 창이 백 개다.
    /// </summary>
    internal static class FailureSummary
    {
        /// <summary>이름을 늘어놓는 최대 줄 수. 넘는 것은 "외 N개"로 줄인다.</summary>
        public const int MaxListed = 10;

        /// <summary>실패 한 줄. "이름 — 이유".</summary>
        public static string Line(string name, string reason)
        {
            return string.Format("{0} — {1}", name, reason);
        }

        /// <summary>안내창에 넣을 글. 실패가 없으면 null(알릴 것이 없다).</summary>
        /// <param name="title">첫 줄("복사하지 못한 항목이 있습니다.").</param>
        public static string? Compose(string title, IReadOnlyList<string> failures)
        {
            if (failures.Count == 0)
                return null;

            StringBuilder message = new StringBuilder(title);
            message.Append("\n");

            for (int i = 0; i < failures.Count && i < MaxListed; i++)
            {
                message.Append("\n").Append(failures[i]);
            }

            if (failures.Count > MaxListed)
                message.AppendFormat("\n외 {0}개", failures.Count - MaxListed);

            return message.ToString();
        }
    }
}
