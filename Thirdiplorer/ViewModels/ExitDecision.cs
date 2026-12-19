namespace Thirdiplorer.ViewModels
{
    /// <summary>창을 닫으려 할 때의 답(<see cref="MainViewModel.ConfirmExit"/>).</summary>
    public enum ExitDecision
    {
        /// <summary>진행 중인 작업이 없다. 바로 닫는다.</summary>
        CloseNow,

        /// <summary>작업을 멈추기로 했다. 작업이 끝나면(취소가 반영되면) 닫는다.</summary>
        CloseWhenIdle,

        /// <summary>닫지 않는다.</summary>
        Stay
    }
}
