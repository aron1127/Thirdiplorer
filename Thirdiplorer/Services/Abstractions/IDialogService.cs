namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>여러 항목을 처리하는 도중의 확인 응답.</summary>
    public enum ConfirmChoice
    {
        /// <summary>이 항목만 진행.</summary>
        Yes,
        /// <summary>이 항목은 건너뜀.</summary>
        No,
        /// <summary>남은 항목까지 모두 진행.</summary>
        YesToAll,
        /// <summary>남은 항목까지 모두 건너뜀.</summary>
        NoToAll
    }

    /// <summary>
    /// 안내·확인·입력 창. ViewModel과 서비스는 창 타입을 모르고 이 창구로만 사용자와 대화한다.
    /// 구현은 UI 스레드가 아닌 곳에서 불려도 스스로 UI 스레드로 넘어간다.
    /// </summary>
    public interface IDialogService
    {
        /// <summary>안내 창을 띄우고 닫힐 때까지 기다린다.</summary>
        void ShowMessage(string message);

        /// <summary>예/아니오 확인 창을 띄운다. 예를 누르면 true.</summary>
        bool Confirm(string message);

        /// <summary>
        /// 되돌릴 수 없는 일(영구 삭제 · 서버에서 삭제)을 확인한다. 예를 누르면 true.
        /// 처음에 "아니오"가 골라져 있어 Enter를 쳐도 진행되지 않는다 — 습관처럼 Enter를 눌러 지우는 일을 막는다.
        /// </summary>
        bool ConfirmIrreversible(string message);

        /// <summary>예/아니오에 "모두"가 붙은 확인 창을 띄운다. 남은 항목이 여럿일 때 쓴다.</summary>
        ConfirmChoice ConfirmBatch(string message);

        /// <summary>
        /// 한 줄 입력 창을 띄운다. 확인하면 입력한 문자열, 취소하면 null.
        /// </summary>
        /// <param name="title">창 위쪽에 보일 문구.</param>
        /// <param name="initialText">입력칸에 미리 채울 값.</param>
        /// <param name="selectLength">
        /// 처음부터 선택해 둘 글자 수. 파일 이름에서 확장자를 뺀 부분만 고르게 할 때 쓴다.
        /// 음수면 전체를 선택한다.
        /// </param>
        string? Prompt(string title, string initialText, int selectLength);
    }
}
