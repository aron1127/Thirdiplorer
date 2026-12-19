using System.Collections.Generic;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Tests.Support
{
    /// <summary>창 없이 서비스를 시험하기 위한 대화상자. 답은 미리 정해 두고, 받은 안내 문구는 기록한다.</summary>
    internal sealed class FakeDialogService : IDialogService
    {
        private readonly object _gate = new object();

        /// <summary><see cref="Confirm"/>이 돌려줄 답.</summary>
        public bool ConfirmAnswer { get; set; } = true;

        /// <summary><see cref="ConfirmBatch"/>가 돌려줄 답.</summary>
        public ConfirmChoice BatchAnswer { get; set; } = ConfirmChoice.Yes;

        /// <summary><see cref="Prompt"/>가 차례로 돌려줄 답. 비면 null(취소).</summary>
        public Queue<string?> PromptAnswers { get; } = new Queue<string?>();

        public List<string> Messages { get; } = new List<string>();

        public int ConfirmCount { get; private set; }

        public void ShowMessage(string message)
        {
            lock (_gate)
            {
                Messages.Add(message);
            }
        }

        public bool Confirm(string message)
        {
            lock (_gate)
            {
                ConfirmCount++;
            }

            return ConfirmAnswer;
        }

        /// <summary>되돌릴 수 없는 일을 확인한 문구들. 답은 <see cref="ConfirmAnswer"/>를 쓴다.</summary>
        public List<string> IrreversibleQuestions { get; } = new List<string>();

        public bool ConfirmIrreversible(string message)
        {
            lock (_gate)
            {
                ConfirmCount++;
                IrreversibleQuestions.Add(message);
            }

            return ConfirmAnswer;
        }

        public ConfirmChoice ConfirmBatch(string message)
        {
            lock (_gate)
            {
                ConfirmCount++;
            }

            return BatchAnswer;
        }

        public string? Prompt(string title, string initialText, int selectLength)
        {
            return PromptAnswers.Count > 0 ? PromptAnswers.Dequeue() : null;
        }
    }
}
