using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 여러 항목을 옮기는 동안 "이미 있습니다. 덮어쓰시겠습니까?"를 묻는다. 작업 하나에 하나씩 만든다.
    /// "모두 예" / "모두 아니오"를 고르면 그 작업의 남은 항목은 더 묻지 않고 같은 답을 쓴다.
    /// </summary>
    internal sealed class OverwriteQuestion
    {
        private readonly IDialogService _dialogs;

        /// <summary>남은 항목 전체에 쓸 답. 아직 정하지 않았으면 null.</summary>
        private bool? _answerForAll;

        public OverwriteQuestion(IDialogService dialogs)
        {
            _dialogs = dialogs;
        }

        /// <param name="name">이미 있는 항목의 이름.</param>
        /// <param name="itemsLeft">이 항목 뒤에 남은 항목 수. 0이면 "모두" 단추를 보이지 않는다.</param>
        /// <returns>덮어쓰면 true.</returns>
        public bool Ask(string name, int itemsLeft)
        {
            if (_answerForAll.HasValue)
                return _answerForAll.Value;

            string message = string.Format("\"{0}\" 이(가) 이미 있습니다. 덮어쓰시겠습니까?", name);

            if (itemsLeft <= 0)
                return _dialogs.Confirm(message);

            switch (_dialogs.ConfirmBatch(message))
            {
                case ConfirmChoice.YesToAll:
                    _answerForAll = true;
                    return true;

                case ConfirmChoice.NoToAll:
                    _answerForAll = false;
                    return false;

                case ConfirmChoice.Yes:
                    return true;

                default:
                    return false;
            }
        }
    }
}
