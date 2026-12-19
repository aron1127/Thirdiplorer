using System;
using System.Windows;
using System.Windows.Threading;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Views.Dialogs;

namespace Thirdiplorer.Services.Shell
{
    /// <summary>
    /// <see cref="IDialogService"/>를 실제 창으로 구현한다. 창은 모두 모달이라
    /// 부른 쪽은 사용자가 답할 때까지 기다린다.
    /// </summary>
    public sealed class DialogService : IDialogService
    {
        public void ShowMessage(string message)
        {
            OnUiThread(() =>
            {
                MessageDialogView window = new MessageDialogView(message);
                window.Owner = AppWindows.Owner;
                window.ShowDialog();

                return true;
            });
        }

        public bool Confirm(string message)
        {
            return Ask(message, false, false) == ConfirmChoice.Yes;
        }

        public bool ConfirmIrreversible(string message)
        {
            return Ask(message, false, true) == ConfirmChoice.Yes;
        }

        public ConfirmChoice ConfirmBatch(string message)
        {
            return Ask(message, true, false);
        }

        public string? Prompt(string title, string initialText, int selectLength)
        {
            return OnUiThread(() =>
            {
                InputDialogView window = new InputDialogView(title, initialText, selectLength);
                window.Owner = AppWindows.Owner;
                window.ShowDialog();

                return window.Result;
            });
        }

        private static ConfirmChoice Ask(string message, bool allowApplyToAll, bool defaultsToNo)
        {
            return OnUiThread(() =>
            {
                ConfirmDialogView window = new ConfirmDialogView(message, allowApplyToAll, defaultsToNo);
                window.Owner = AppWindows.Owner;
                window.ShowDialog();

                return window.Choice;
            });
        }

        /// <summary>
        /// 창은 UI 스레드에서만 만들 수 있다. 복사·이동은 백그라운드에서 돌면서 덮어쓰기를 묻고 실패를 알리므로
        /// 여기서 UI 스레드로 넘긴다. <c>Invoke</c>는 답이 올 때까지 부른 쪽을 기다리게 하므로
        /// "묻고 답을 받아 다음 파일로 넘어가는" 흐름이 그대로 유지된다.
        /// </summary>
        private static T OnUiThread<T>(Func<T> function)
        {
            Dispatcher? dispatcher = Application.Current != null ? Application.Current.Dispatcher : null;

            if (dispatcher == null || dispatcher.CheckAccess())
                return function();

            return dispatcher.Invoke(function);
        }
    }
}
