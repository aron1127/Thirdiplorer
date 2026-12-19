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

namespace Thirdiplorer.ViewModels.Sharing
{
    /// <summary>올리기 · 내려받기 — 전송 목록 만들기, 덮어쓰기 확인, 진행 표시, 취소, 창 닫기 때 멈추기.</summary>
    public sealed partial class SharingViewModel
    {
        /// <summary>돌고 있는 조작의 취소. 조작이 없으면 null.</summary>
        private CancellationTokenSource? _operationCts;

        /// <summary>창을 닫느라 멈추는 중인지. 그때는 끝난 뒤 목록을 다시 읽지 않는다.</summary>
        private bool _stoppingForExit;

        /// <summary>FTP 조작이 돌고 있는지. 창을 닫을 때 확인한다.</summary>
        [ObservableProperty]
        private bool _isBusy;

        /// <summary>올리기 · 내려받기 중인지. 표시줄의 "취소" 버튼이 이것을 따른다.</summary>
        [ObservableProperty]
        private bool _canCancel;

        // ================= 올리기 =================

        /// <summary>도구 버튼 "Upload". 파일 목록에서 고른 파일 · 폴더를 지금 서버 폴더로 올린다.</summary>
        [RelayCommand(CanExecute = nameof(IsConnected))]
        private void Upload()
        {
            List<string> paths = _fileList.SelectedEntries.Select(entry => entry.FullPath).ToList();

            if (paths.Count == 0)
            {
                _dialogs.ShowMessage("파일 목록에서 올릴 파일이나 폴더를 선택하여 주십시오.");

                return;
            }

            UploadPaths(paths);
        }

        /// <summary>로컬 파일 · 폴더를 지금 서버 폴더로 올린다(끌어다 놓기도 여기로 온다). 폴더는 안의 내용까지 올린다.</summary>
        public void UploadPaths(IEnumerable<string> localPaths)
        {
            if (IsSharingLocked() || !EnsureReady())
                return;

            List<string> paths = localPaths.ToList();
            string folder = _currentPath!;

            Run(async cancellationToken =>
            {
                // 큰 폴더를 훑는 데 시간이 걸리므로 UI 스레드에서 하지 않는다.
                await TransferAsync(
                    failures => Task.Run(() => FtpTransferPlan.ForUpload(paths, folder, failures), cancellationToken),
                    true, cancellationToken);

                if (!_stoppingForExit)
                    await LoadFolderAsync(folder, CancellationToken.None);
            }, true);
        }

        // ================= 내려받기 =================

        /// <summary>도구 버튼 "Download". FTP 목록에서 고른 파일 · 폴더를 탐색기가 열고 있는 폴더로 내려받는다.</summary>
        [RelayCommand(CanExecute = nameof(IsConnected))]
        private void Download()
        {
            if (_selection.Count == 0)
            {
                _dialogs.ShowMessage("내려받을 항목을 선택하여 주십시오.");

                return;
            }

            DownloadEntries(_selection);
        }

        /// <summary>서버 파일 · 폴더를 탐색기가 열고 있는 폴더로 내려받는다(끌어다 놓기도 여기로 온다).</summary>
        public void DownloadEntries(IEnumerable<FtpEntry> entries)
        {
            if (IsSharingLocked() || !EnsureReady())
                return;

            DirectoryInfo? target = _navigation.CurrentDirectory;

            if (target == null)
            {
                _dialogs.ShowMessage("내려받을 폴더가 없습니다. 탐색기에서 폴더를 먼저 열어 주십시오.");

                return;
            }

            List<FtpEntry> sources = entries.ToList();
            string localFolder = target.FullName;

            Run(async cancellationToken =>
            {
                await TransferAsync(
                    failures => FtpTransferPlan.ForDownloadAsync(_ftp, sources, localFolder, failures, cancellationToken),
                    false, cancellationToken);

                // 취소 · 실패해도 그때까지 받은 파일이 폴더에 있다.
                _navigation.Refresh();
            }, true);
        }

        // ================= 전송 =================

        /// <summary>
        /// 고른 항목을 펼쳐(<paramref name="makePlan"/>) 차례로 옮긴다. 덮어쓰기는 고른 항목 단위로 묻고("모두 예" 가능),
        /// 항목별 실패는 모아 끝에 한 번 알린다. 취소되면 남은 파일은 건드리지 않고(쓰던 파일은 서비스가 지운다)
        /// 취소했다고 알린 뒤 정상으로 돌아온다 — 부른 쪽이 목록을 다시 읽게 하기 위해서다.
        /// </summary>
        /// <param name="makePlan">실패 목록을 받아 전송 목록을 만든다. 펼치는 동안에도 취소할 수 있다.</param>
        private async Task TransferAsync(Func<List<string>, Task<List<FtpTransferItem>>> makePlan, bool upload, CancellationToken cancellationToken)
        {
            string noun = upload ? "업로드" : "다운로드";
            List<string> failures = new List<string>();
            int total = 0;
            int completed = 0;
            int done = 0;
            bool cancelled = false;
            OverwriteQuestion overwrite = new OverwriteQuestion(_dialogs);

            // 진행 보고는 UI 스레드에 줄 서서 오므로 끝난 뒤에 도착한 것이 표시줄을 덮지 않게 한다.
            bool finished = false;

            try
            {
                _status.ShowProgress(noun + " 준비 중...");

                List<FtpTransferItem> plan = await makePlan(failures);

                total = plan.Sum(item => item.Files.Count);

                for (int i = 0; i < plan.Count; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    FtpTransferItem item = plan[i];

                    if (!await PrepareTargetAsync(item, upload, plan.Count - i - 1, overwrite, failures, cancellationToken))
                    {
                        completed += item.Files.Count;

                        continue;
                    }

                    foreach (FtpTransferFile file in item.Files)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        TransferProgress progress = new TransferProgress
                        {
                            Completed = completed,
                            Total = total,
                            CurrentName = file.DisplayName,
                            BytesTotal = file.Size ?? 0
                        };

                        _status.ShowProgress(EntryDisplay.Progress(noun, progress));

                        Progress<long> onUiThread = new Progress<long>(bytes =>
                        {
                            if (finished || cancellationToken.IsCancellationRequested)
                                return;

                            progress.BytesCompleted = bytes;
                            _status.ShowProgress(EntryDisplay.Progress(noun, progress));
                        });

                        if (await SendFileAsync(file, upload, new ThrottledProgress(onUiThread), failures, cancellationToken))
                            done++;

                        completed++;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }
            finally
            {
                finished = true;
            }

            _status.ClearProgress();

            if (cancelled)
            {
                string message = noun + "를 취소했습니다";

                _status.ShowNotice(done > 0 ? string.Format("{0} — {1}개 파일은 처리되었습니다", message, done) : message);
            }
            else if (done > 0)
            {
                _status.ShowNotice(string.Format("{0}개 파일을 {1}", done, upload ? "올렸습니다" : "내려받았습니다"));
            }

            // 창을 닫느라 멈춘 것이면 안내창으로 붙잡지 않는다.
            if (!_stoppingForExit)
                ReportFailures(upload ? "올리지 못한 항목이 있습니다." : "내려받지 못한 항목이 있습니다.", failures);
        }

        /// <summary>
        /// 받는 쪽에 같은 이름이 있으면 덮어쓸지 묻고, 필요한 폴더를 만든다. 이 항목을 옮기지 않으면 false.
        /// 새로 만든 폴더 안은 겹칠 수 없으므로 안의 파일마다 묻지 않는다.
        /// </summary>
        private async Task<bool> PrepareTargetAsync(FtpTransferItem item, bool upload, int itemsLeft, OverwriteQuestion overwrite, List<string> failures, CancellationToken cancellationToken)
        {
            try
            {
                if (upload)
                {
                    if (await _ftp.ExistsAsync(item.TargetPath, cancellationToken) && !overwrite.Ask(item.Name, itemsLeft))
                        return false;

                    foreach (string directory in item.Directories)
                    {
                        await _ftp.CreateDirectoryAsync(directory, cancellationToken);
                    }

                    return true;
                }

                // 파일과 폴더는 서로 덮어쓸 수 없다. 묻고 나서 실패하지 않도록 먼저 거른다.
                if (item.IsDirectory ? File.Exists(item.TargetPath) : Directory.Exists(item.TargetPath))
                {
                    failures.Add(FailureSummary.Line(item.Name, item.IsDirectory ? "같은 이름의 파일이 있습니다" : "같은 이름의 폴더가 있습니다"));

                    return false;
                }

                if ((File.Exists(item.TargetPath) || Directory.Exists(item.TargetPath)) && !overwrite.Ask(item.Name, itemsLeft))
                    return false;

                foreach (string directory in item.Directories)
                {
                    Directory.CreateDirectory(directory);
                }

                return true;
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                AppLog.Warn(ex);
                failures.Add(FailureSummary.Line(item.Name, "폴더를 만들지 못했습니다 — " + DescribeError(ex)));

                return false;
            }
        }

        /// <summary>파일 하나를 옮긴다. 실패는 이유와 함께 모으고 false. 취소는 그대로 올린다.</summary>
        private async Task<bool> SendFileAsync(FtpTransferFile file, bool upload, IProgress<long> progress, List<string> failures, CancellationToken cancellationToken)
        {
            try
            {
                bool ok = upload
                    ? await _ftp.UploadFileAsync(file.SourcePath, file.TargetPath, progress, cancellationToken)
                    : await _ftp.DownloadFileAsync(file.SourcePath, file.TargetPath, progress, cancellationToken);

                if (!ok)
                    failures.Add(FailureSummary.Line(file.DisplayName, "서버가 전송을 끝내지 못했습니다"));

                return ok;
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                AppLog.Warn(ex);
                failures.Add(FailureSummary.Line(file.DisplayName, DescribeError(ex)));

                return false;
            }
        }

        // ================= 취소 · 종료 =================

        /// <summary>진행 중인 올리기 · 내려받기를 멈춘다. 쓰던 파일은 지워지고 이미 끝난 파일은 그대로 남는다.</summary>
        public void CancelOperation()
        {
            CancellationTokenSource? cts = _operationCts;

            if (!CanCancel || cts == null || cts.IsCancellationRequested)
                return;

            cts.Cancel();
            _status.ShowProgress("취소하는 중...");
        }

        /// <summary>창을 닫기로 했을 때. 어떤 조작이든(목록 읽기 · 삭제 포함) 멈추고, 끝난 뒤 안내창 · 다시 읽기를 하지 않는다.</summary>
        public void StopForExit()
        {
            _stoppingForExit = true;
            _operationCts?.Cancel();
        }

        /// <summary>
        /// 진행 보고를 솎아(<see cref="ReportThrottle"/>) 넘긴다. 전송 스레드에서 바로 불린다.
        /// 마지막 보고를 놓쳐도 다음 파일이 시작하거나 끝나면서 표시줄을 다시 쓴다.
        /// </summary>
        private sealed class ThrottledProgress : IProgress<long>
        {
            private readonly IProgress<long> _target;
            private readonly ReportThrottle _throttle = new ReportThrottle();

            public ThrottledProgress(IProgress<long> target)
            {
                _target = target;
            }

            public void Report(long value)
            {
                if (_throttle.TryPass(false))
                    _target.Report(value);
            }
        }
    }
}
