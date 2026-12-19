using System.Collections.Generic;

namespace Thirdiplorer.Models
{
    /// <summary>복사 · 이동 한 번의 결과. 안내는 부른 쪽(ViewModel)이 한다.</summary>
    public sealed class TransferResult
    {
        public TransferResult(IReadOnlyList<TransferEntry> remaining, IReadOnlyList<string> failures)
        {
            Remaining = remaining;
            Failures = failures;
        }

        /// <summary>처리하지 못한 항목. 취소되면 지금 항목과 남은 항목이 모두 들어 있다.</summary>
        public IReadOnlyList<TransferEntry> Remaining { get; }

        /// <summary>
        /// 사용자에게 알릴 줄("이름 — 이유"). 줄 수는 <see cref="Remaining"/>의 항목 수와 다를 수 있다 —
        /// 폴더 하나에서 파일 여러 개가 실패하기도 하고, 옮기긴 했지만 알릴 것이 있는 줄(건너뛴 연결 등)도 있다.
        /// 취소는 실패가 아니라 여기에 넣지 않는다.
        /// </summary>
        public IReadOnlyList<string> Failures { get; }
    }

    /// <summary>삭제 한 번의 결과. 휴지통으로 보내기와 영구 삭제가 함께 쓴다.</summary>
    public sealed class DeleteResult
    {
        public DeleteResult(bool anyDeleted, IReadOnlyList<string> failures)
        {
            AnyDeleted = anyDeleted;
            Failures = failures;
        }

        /// <summary>하나라도 지웠는지. 참이면 목록을 다시 읽어야 한다.</summary>
        public bool AnyDeleted { get; }

        /// <summary>사용자에게 알릴 줄("이름 — 이유").</summary>
        public IReadOnlyList<string> Failures { get; }
    }
}
