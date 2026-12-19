using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.ViewModels.Explorer
{
    /// <summary>
    /// 복사·이동 — 대기 목록에 담기, 붙여넣기, 끌어다 놓기, 실행 중 취소하기.
    /// 어디서 시작했든(대기 목록 · Windows 클립보드 · 끌어다 놓기) 실제 전송은 <see cref="RunTransfer"/> 하나를 지난다.
    /// </summary>
    public sealed partial class FileCommandsViewModel
    {
        /// <summary>마지막으로 항목을 담은 대기 목록. Ctrl+V가 이것을 처리한다.</summary>
        private TransferQueue? _lastStaged;

        /// <summary>진행 중인 작업의 취소. 휴지통처럼 취소할 수 없는 작업 중에는 null.</summary>
        private CancellationTokenSource? _operationCts;

        /// <summary>복사 대기 목록(Copy State 패널). 붙여넣은 뒤에도 남아 여러 폴더에 되풀이해 붙여넣을 수 있다.</summary>
        public TransferQueue CopyQueue { get; } = new TransferQueue();

        /// <summary>이동 대기 목록(Move State 패널). 옮긴 항목은 목록에서 빠진다.</summary>
        public TransferQueue MoveQueue { get; } = new TransferQueue();

        /// <summary>복사·이동·삭제가 돌고 있는지. 창을 닫을 때 확인한다.</summary>
        [ObservableProperty]
        private bool _isBusy;

        /// <summary>지금 작업을 취소할 수 있는지(복사·이동 · 영구 삭제 중). 표시줄의 "취소" 버튼이 이것을 따른다.</summary>
        [ObservableProperty]
        private bool _canCancel;

        /// <summary>지금 열려 있는 폴더. 끌어다 놓기가 "빈 곳에 놓으면 어디로 가는가"를 정할 때 본다. 아직 없으면 null.</summary>
        public DirectoryInfo? CurrentDirectory
        {
            get { return _navigation.CurrentDirectory; }
        }

        private void OnBusyChanged(object? sender, EventArgs e)
        {
            IsBusy = _runner.IsBusy;
        }

        // ================= 담기 =================

        [RelayCommand]
        private void StageCopy()
        {
            Stage(CopyQueue, false);
        }

        [RelayCommand]
        private void StageMove()
        {
            Stage(MoveQueue, true);
        }

        private void Stage(TransferQueue queue, bool move)
        {
            if (IsTransferLocked())
                return;

            if (_fileList.SelectedEntries.Count == 0)
            {
                _dialogs.ShowMessage("대기 목록에 담을 항목을 선택하여 주십시오.");

                return;
            }

            queue.Set(_fileOperations.Stage(_fileList.SelectedEntries));
            _lastStaged = queue;

            // Windows 클립보드에도 올려 탐색기 등 다른 프로그램에 붙여넣을 수 있게 한다.
            // 올리지 못해도(다른 프로그램이 클립보드를 붙들고 있음) 이 앱 안의 붙여넣기는 대기 목록으로 된다.
            _clipboard.TrySetFiles(queue.Entries.Select(entry => entry.FullPath).ToList(), move);

            _status.ShowNotice(string.Format("{0}개 항목을 {1} 대기 목록에 담았습니다", queue.Entries.Count, Noun(move)));
        }

        // ================= 실행 =================

        [RelayCommand]
        private void ExecuteCopy()
        {
            Execute(CopyQueue, false);
        }

        [RelayCommand]
        private void ExecuteMove()
        {
            Execute(MoveQueue, true);
        }

        /// <summary>
        /// Ctrl+V. 다른 프로그램(Windows 탐색기 등)이 클립보드에 파일을 올려 두었으면 그것을 대기 목록에 담아 붙여넣는다.
        /// 아니면 마지막으로 담은 대기 목록을 처리하고, 그것이 비었으면 비지 않은 쪽을 처리한다.
        /// </summary>
        [RelayCommand]
        private void Paste()
        {
            if (IsTransferLocked() || !EnsureIdle())
                return;

            ClipboardFiles? foreign = _clipboard.TakeForeignFiles();

            if (foreign != null)
            {
                // 패널에 무엇을 붙여넣는지 보이도록 대기 목록으로 가져온다. 잘라내기였으면 이동 목록이다.
                TransferQueue incoming = foreign.IsMove ? MoveQueue : CopyQueue;

                incoming.Set(foreign.Paths.Select(TransferEntry.FromPath));
                _lastStaged = incoming;
            }

            TransferQueue? queue = _lastStaged != null && _lastStaged.Entries.Count > 0 ? _lastStaged
                : CopyQueue.Entries.Count > 0 ? CopyQueue
                : MoveQueue.Entries.Count > 0 ? MoveQueue
                : null;

            if (queue == null)
            {
                _status.ShowNotice("붙여넣을 항목이 없습니다 — Ctrl+C 또는 Ctrl+X로 먼저 담아 주십시오");

                return;
            }

            Execute(queue, ReferenceEquals(queue, MoveQueue));
        }

        /// <summary>
        /// 대기 목록을 지금 열려 있는 폴더로 처리한다.
        /// 대상은 사용자가 고칠 수 있는 경로란이 아니라 실제로 열려 있는 폴더다.
        ///
        /// 이동은 옮긴 항목을 목록에서 덜어낸다(원본이 이제 없다). 복사는 그대로 둔다 — 같은 것을 다른 폴더에 또 붙여넣을 수 있다.
        /// 도는 동안 대기 목록을 고쳐도(빼기 · 다시 담기) 그 내용은 지킨다 — 처리한 항목만 덜어낸다.
        /// </summary>
        private void Execute(TransferQueue queue, bool move)
        {
            if (IsTransferLocked() || !EnsureIdle())
                return;

            DirectoryInfo? target = _navigation.CurrentDirectory;

            if (target == null)
            {
                _dialogs.ShowMessage("대상 폴더가 없습니다. 폴더를 먼저 열어 주십시오.");

                return;
            }

            List<TransferEntry> pending = new List<TransferEntry>(queue.Entries);

            if (pending.Count == 0)
            {
                _status.ShowNotice(string.Format("{0} 대기 목록이 비어 있습니다", Noun(move)));

                return;
            }

            RunTransfer(pending, target, move, result =>
            {
                if (move)
                    queue.RemoveProcessed(pending, result.Remaining);
            });
        }

        /// <summary>
        /// 끌어다 놓은 파일 · 폴더를 그 폴더로 복사하거나 옮긴다(파일 목록의 빈 곳 · 폴더 줄 · 트리 노드에 놓았을 때).
        /// 대기 목록은 건드리지 않는다.
        /// </summary>
        public void DropFiles(IReadOnlyList<string> paths, DirectoryInfo target, bool move)
        {
            if (paths.Count == 0 || IsTransferLocked() || !EnsureIdle())
                return;

            RunTransfer(paths.Select(TransferEntry.FromPath).ToList(), target, move, null);
        }

        /// <summary>
        /// 항목들을 대상 폴더로 복사하거나 옮기고, 결과를 표시줄 · 안내창 · 목록에 반영한다.
        /// 부르기 전에 잠금과 "다른 작업 중"을 확인해야 한다.
        /// </summary>
        /// <param name="onFinished">전송이 끝난 직후(취소됐어도) 결과를 받아 할 일. 없으면 null.</param>
        private void RunTransfer(IReadOnlyList<TransferEntry> pending, DirectoryInfo target, bool move, Action<TransferResult>? onFinished)
        {
            // 폴더를 연 뒤 바깥에서 지웠을 수 있다. 시작하기 전에 알린다.
            if (!Directory.Exists(target.FullName))
            {
                _dialogs.ShowMessage(string.Format("대상 폴더를 찾을 수 없습니다.\n{0}", target.FullName));
                _navigation.Refresh();

                return;
            }

            string noun = Noun(move);

            RunCancellable(async cts =>
            {
                // 진행 보고는 UI 스레드에 줄 서서 오므로 끝난 뒤에 도착한 것이 표시줄을 덮지 않게 한다.
                bool finished = false;

                try
                {
                    // 큰 폴더는 크기를 재는 데 시간이 걸린다. 그동안 아무 표시가 없으면 멈춘 것처럼 보인다.
                    _status.ShowProgress(noun + " 준비 중...");

                    // Progress<T>는 만든 스레드(UI)로 콜백을 돌려보낸다.
                    Progress<TransferProgress> progress = new Progress<TransferProgress>(p =>
                    {
                        if (!finished && !cts.IsCancellationRequested)
                            _status.ShowProgress(EntryDisplay.Progress(noun, p), p.Fraction);
                    });

                    // 덮어쓰기 확인은 복사하는 스레드에서 불리고, 안내창 서비스가 스스로 UI 스레드로 넘어간다.
                    // "모두 예 / 모두 아니오"를 기억하도록 이번 실행에 하나를 만든다.
                    OverwriteQuestion overwrite = new OverwriteQuestion(_dialogs);

                    TransferResult result = move
                        ? await _fileOperations.MoveAsync(pending, target.FullName, overwrite.Ask, progress, cts.Token)
                        : await _fileOperations.CopyAsync(pending, target.FullName, overwrite.Ask, progress, cts.Token);

                    finished = true;
                    _status.ClearProgress();

                    // 항목별 실패는 모아서 안내창 하나로 알린다.
                    ReportFailures(noun + "하지 못한 항목이 있습니다.", result.Failures);

                    onFinished?.Invoke(result);

                    int done = pending.Count - result.Remaining.Count;

                    // 옮긴 파일은 이제 원래 자리에 없다. 클립보드에 그 목록이 남아 있으면 비운다.
                    if (move && done > 0)
                        _clipboard.ClearFiles();

                    if (cts.IsCancellationRequested)
                    {
                        string cancelled = move ? "이동을 취소했습니다" : "복사를 취소했습니다";

                        _status.ShowNotice(done > 0 ? string.Format("{0} — {1}개는 처리되었습니다", cancelled, done) : cancelled);
                    }
                    else if (done > 0)
                    {
                        _status.ShowNotice(string.Format("{0}개 항목을 {1}했습니다", done, noun));
                    }

                    // 끝난 항목이 없어도 늘 다시 읽는다 — 폴더를 복사하다 취소 · 실패하면 그때까지 복사된 파일이 대상에 남는다.
                    // 목록을 다시 읽으면 표시줄도 개수(또는 위 알림)로 돌아온다.
                    _navigation.Refresh();
                }
                finally
                {
                    finished = true;
                }
            });
        }

        private static string Noun(bool move)
        {
            return move ? "이동" : "복사";
        }

        // ================= 취소 =================

        /// <summary>
        /// 취소할 수 있는 작업 하나를 돌린다. 도는 동안 표시줄에 "취소" 버튼이 보이고 Esc로도 멈출 수 있다.
        /// 부르기 전에 <see cref="EnsureIdle"/>로 다른 작업이 없음을 확인해야 한다.
        /// </summary>
        private void RunCancellable(Func<CancellationTokenSource, Task> operation)
        {
            _runner.Run(async () =>
            {
                // 취소 상태는 작업이 실제로 시작될 때 정한다. 바빠서 Run이 받지 않은 작업이 취소 버튼을 차지하지 않게 한다.
                CancellationTokenSource cts = new CancellationTokenSource();

                _operationCts = cts;
                CanCancel = true;

                try
                {
                    await operation(cts);
                }
                finally
                {
                    if (ReferenceEquals(_operationCts, cts))
                        _operationCts = null;

                    CanCancel = false;
                    cts.Dispose();
                }
            });
        }

        /// <summary>진행 중인 복사·이동 · 영구 삭제를 멈춘다. 쓰던 파일은 지워지고 이미 끝난 항목은 그대로 남는다.</summary>
        [RelayCommand]
        private void CancelOperation()
        {
            CancellationTokenSource? cts = _operationCts;

            if (cts == null || cts.IsCancellationRequested)
                return;

            cts.Cancel();
            _status.ShowProgress("취소하는 중...");
        }

        // ================= 공통 =================

        /// <summary>
        /// 복사·이동·삭제가 돌고 있지 않은지. 돌고 있으면 안내하고 false —
        /// 확인창을 띄운 뒤에야 조용히 무시되는 일이 없도록 조작 맨 앞에서 부른다.
        /// </summary>
        private bool EnsureIdle()
        {
            if (!_runner.IsBusy)
                return true;

            _dialogs.ShowMessage("다른 작업이 진행 중입니다. 끝난 뒤 다시 시도하여 주십시오.");

            return false;
        }

        /// <summary>모은 실패를 안내창 하나로 알린다. 실패가 없으면 아무것도 하지 않는다.</summary>
        private void ReportFailures(string title, IReadOnlyList<string> failures)
        {
            string? message = FailureSummary.Compose(title, failures);

            if (message != null)
                _dialogs.ShowMessage(message);
        }

        private bool IsTransferLocked()
        {
            if (!_settings.FileTransferLocked)
                return false;

            _dialogs.ShowMessage("복사 · 이동이 잠겨 있습니다.\nManager 화면의 Lock에서 풀 수 있습니다.");

            return true;
        }
    }
}
