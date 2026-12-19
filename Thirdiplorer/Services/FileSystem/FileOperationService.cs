using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Services.FileSystem
{
    /// <summary>
    /// 복사·이동·삭제·이름 변경·폴더 만들기의 실제 수행부. 안내창을 띄우지 않는다 —
    /// 실패는 사유와 함께 돌려주고, 사용자에게 알리는 일은 부른 쪽(ViewModel)이 한다.
    ///
    /// 파일 하나를 옮기는 일은 <see cref="FileTransfer"/>가 한다. <c>File.Copy</c>·<c>File.Move</c>와
    /// 같은 Win32 함수에 진행률 콜백만 더한 것이라 만든 시각·특성·대체 데이터 스트림이 그대로 보존된다.
    /// </summary>
    public sealed class FileOperationService : IFileOperationService
    {
        /// <summary>
        /// 두 경로가 같은 드라이브에 있는지. 같으면 폴더 이동은 이름만 바꾸는 원자적 작업이고,
        /// 다르면 복사한 뒤 원본을 지운다. 테스트가 드라이브 간 이동을 한 드라이브에서 시험하려고 바꿔 끼운다.
        /// </summary>
        internal Func<string, string, bool> IsSameVolume { get; set; } = PathNames.HaveSameRoot;

        // ================= 대기 목록 =================

        public IReadOnlyList<TransferEntry> Stage(IEnumerable<FileListEntry> selection)
        {
            List<TransferEntry> staged = new List<TransferEntry>();

            foreach (FileListEntry entry in selection)
            {
                staged.Add(new TransferEntry
                {
                    Name = entry.Name,
                    Kind = entry.Kind,
                    Extension = entry.Extension,
                    FullPath = entry.FullPath
                });
            }

            return staged;
        }

        // ================= 복사 · 이동 =================

        public Task<TransferResult> CopyAsync(IReadOnlyList<TransferEntry> entries, string targetDirectory, Func<string, int, bool> confirmOverwrite, IProgress<TransferProgress>? progress, CancellationToken cancellationToken = default)
        {
            return Task.Run(() => Transfer(entries, targetDirectory, false, confirmOverwrite, progress, cancellationToken));
        }

        public Task<TransferResult> MoveAsync(IReadOnlyList<TransferEntry> entries, string targetDirectory, Func<string, int, bool> confirmOverwrite, IProgress<TransferProgress>? progress, CancellationToken cancellationToken = default)
        {
            return Task.Run(() => Transfer(entries, targetDirectory, true, confirmOverwrite, progress, cancellationToken));
        }

        /// <summary>
        /// 복사와 이동은 "끝난 뒤 원본을 남기는가"만 다르고 흐름이 같다.
        ///
        /// 항목별 실패는 모아서 돌려준다 — 부른 쪽이 끝에 한 번에 알린다(백 개가 실패해도 창은 하나).
        /// 덮어쓰기 확인은 답에 따라 흐름이 갈리므로 그때그때 묻는다.
        /// 취소되면 지금 항목과 남은 항목을 모두 처리하지 못한 것으로 돌려준다. 취소 자체는 실패로 치지 않는다.
        /// </summary>
        private TransferResult Transfer(IReadOnlyList<TransferEntry> entries, string targetDirectory, bool move, Func<string, int, bool> confirmOverwrite, IProgress<TransferProgress>? progress, CancellationToken cancellationToken)
        {
            List<TransferEntry> remaining = new List<TransferEntry>();
            List<string> failures = new List<string>();

            // 대기 목록을 담아 둔 사이 대상 폴더가 지워졌을 수 있다. 하나도 옮길 수 없다.
            if (string.IsNullOrWhiteSpace(targetDirectory) || !Directory.Exists(targetDirectory))
            {
                foreach (TransferEntry entry in entries)
                {
                    remaining.Add(entry);
                    failures.Add(FailureSummary.Line(entry.Name, "대상 폴더가 없습니다"));
                }

                return new TransferResult(remaining, failures);
            }

            long totalBytes;

            try
            {
                totalBytes = MeasureBytes(entries, targetDirectory, move, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // 크기를 재는 사이에 취소했다. 아직 아무것도 옮기지 않았다.
                return new TransferResult(new List<TransferEntry>(entries), failures);
            }

            TransferReporter reporter = new TransferReporter(progress, entries.Count, totalBytes);

            for (int i = 0; i < entries.Count; i++)
            {
                TransferEntry entry = entries[i];

                if (cancellationToken.IsCancellationRequested)
                {
                    AddFrom(remaining, entries, i);

                    break;
                }

                // 이름이 없는 것은 드라이브 루트다(끌어다 놓거나 클립보드로 들어올 수 있다). 대상 폴더 자신과 합쳐져 버린다.
                if (string.IsNullOrEmpty(entry.Name))
                {
                    failures.Add(FailureSummary.Line(entry.FullPath, "드라이브 전체는 옮길 수 없습니다"));
                    remaining.Add(entry);

                    continue;
                }

                string destination = Path.Combine(targetDirectory, entry.Name);
                int itemsLeft = entries.Count - i - 1;

                // 원래 있던 폴더에 다시 복사하면 Windows 탐색기처럼 "- 복사본" 이름을 붙인다.
                if (!move && PathNames.AreSame(entry.FullPath, destination))
                    destination = Path.Combine(targetDirectory, MakeCopyName(targetDirectory, entry.Name, entry.Kind == FileEntryKind.Directory));

                reporter.BeginItem(i, entry.Name);

                try
                {
                    bool ok = entry.Kind == FileEntryKind.Directory
                        ? TransferDirectory(entry, destination, move, itemsLeft, confirmOverwrite, reporter, failures, cancellationToken)
                        : TransferFile(entry, destination, move, itemsLeft, confirmOverwrite, reporter, failures, cancellationToken);

                    if (!ok)
                        remaining.Add(entry);
                }
                catch (OperationCanceledException)
                {
                    AddFrom(remaining, entries, i);

                    break;
                }
            }

            return new TransferResult(remaining, failures);
        }

        /// <summary>
        /// 옮길 전체 바이트를 잰다. 진행 막대가 "항목 수"가 아니라 실제 양을 따라가게 하려는 것이다.
        /// 같은 드라이브 안의 이동뿐이면 재지 않는다(0) — 이름만 바꾸는 일이라 폴더를 통째로 훑는 것이 오히려 더 오래 걸린다.
        /// 읽을 수 없는 곳은 0으로 치고 넘어간다(옮길 때 실패로 알려진다).
        /// </summary>
        private long MeasureBytes(IReadOnlyList<TransferEntry> entries, string targetDirectory, bool move, CancellationToken cancellationToken)
        {
            if (move && IsSameVolume(entries.Count > 0 ? entries[0].FullPath : targetDirectory, targetDirectory))
                return 0;

            long total = 0;

            foreach (TransferEntry entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // 드라이브 루트는 옮기지 않는다(아래에서 거른다). 재려고 들면 드라이브 전체를 훑게 된다.
                if (string.IsNullOrEmpty(entry.Name))
                    continue;

                total += entry.Kind == FileEntryKind.Directory
                    ? MeasureDirectory(entry.FullPath, cancellationToken)
                    : MeasureFile(entry.FullPath);
            }

            return total;
        }

        private static long MeasureFile(string path)
        {
            try
            {
                FileInfo file = new FileInfo(path);

                return file.Exists ? file.Length : 0;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                AppLog.Trace(ex);

                return 0;
            }
        }

        private static long MeasureDirectory(string path, CancellationToken cancellationToken)
        {
            long total = 0;
            string[] files;
            string[] directories;

            try
            {
                files = Directory.GetFiles(path);
                directories = Directory.GetDirectories(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                AppLog.Trace(ex);

                return 0;
            }

            foreach (string file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                total += MeasureFile(file);
            }

            foreach (string directory in directories)
            {
                // 복사가 따라가지 않는 연결은 크기에도 넣지 않는다.
                if (!DirectoryLinks.IsReparsePoint(directory))
                    total += MeasureDirectory(directory, cancellationToken);
            }

            return total;
        }

        private static void AddFrom(List<TransferEntry> target, IReadOnlyList<TransferEntry> source, int start)
        {
            for (int i = start; i < source.Count; i++)
            {
                target.Add(source[i]);
            }
        }

        private static bool TransferFile(TransferEntry entry, string destination, bool move, int itemsLeft, Func<string, int, bool> confirmOverwrite, TransferReporter reporter, List<string> failures, CancellationToken cancellationToken)
        {
            string source = entry.FullPath;

            if (!File.Exists(source))
            {
                failures.Add(FailureSummary.Line(entry.Name, "원본 파일이 없습니다"));

                return false;
            }

            if (PathNames.AreSame(source, destination))
            {
                failures.Add(FailureSummary.Line(entry.Name, "같은 위치입니다"));

                return false;
            }

            // 파일은 폴더를 덮어쓸 수 없다. 그대로 두면 Win32가 "접근 거부"로 답해 엉뚱한 안내가 나간다.
            if (Directory.Exists(destination))
            {
                failures.Add(FailureSummary.Line(entry.Name, "같은 이름의 폴더가 있습니다"));

                return false;
            }

            if (File.Exists(destination) && !confirmOverwrite(entry.Name, itemsLeft))
                return false;

            try
            {
                if (move)
                {
                    FileTransfer.Move(source, destination, reporter.ReportBytes, cancellationToken);
                }
                else
                {
                    FileTransfer.Copy(source, destination, reporter.ReportBytes, cancellationToken);
                }

                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                AppLog.Warn(ex);
                failures.Add(FailureSummary.Line(entry.Name, DescribeFailure(ex)));

                return false;
            }
        }

        private bool TransferDirectory(TransferEntry entry, string destination, bool move, int itemsLeft, Func<string, int, bool> confirmOverwrite, TransferReporter reporter, List<string> failures, CancellationToken cancellationToken)
        {
            string source = entry.FullPath;

            if (!Directory.Exists(source))
            {
                failures.Add(FailureSummary.Line(entry.Name, "원본 폴더가 없습니다"));

                return false;
            }

            // 자기 자신 또는 자기 하위로 넣으면 무한 복사가 된다.
            if (PathNames.IsSameOrUnder(source, destination))
            {
                failures.Add(FailureSummary.Line(entry.Name, "자기 자신 또는 하위 폴더로 옮길 수 없습니다"));

                return false;
            }

            // 폴더는 파일을 덮어쓸 수 없다.
            if (File.Exists(destination))
            {
                failures.Add(FailureSummary.Line(entry.Name, "같은 이름의 파일이 있습니다"));

                return false;
            }

            // 같은 이름의 폴더가 있으면 물어서 합친다(복사 · 이동 모두). 이동을 취소해 대상에 남은 반쪽 폴더도
            // 이렇게 이어서 옮긴다 — 거절하면 그 폴더는 손으로 지우기 전에는 다시 옮길 수 없다.
            bool merging = Directory.Exists(destination);

            if (merging && !confirmOverwrite(entry.Name, itemsLeft))
                return false;

            try
            {
                // 같은 드라이브의 새 자리로 옮기는 것은 이름만 바꾸는 원자적 작업이다.
                if (move && !merging && IsSameVolume(source, destination))
                {
                    Directory.Move(source, destination);

                    return true;
                }
            }
            catch (IOException ex) when (Win32Code(ex) == ErrorNotSameDevice)
            {
                // 드라이브 문자는 같아도 폴더에 다른 볼륨이 탑재돼 있으면 이름 바꾸기로는 옮길 수 없다. 아래에서 복사로 옮긴다.
                AppLog.Trace(ex);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                AppLog.Warn(ex);
                failures.Add(FailureSummary.Line(entry.Name, DescribeFailure(ex)));

                return false;
            }

            // 그 밖에는 하나씩 복사한다. 안에서 못 옮긴 파일은 그것만 실패로 모으고 나머지를 이어간다.
            int failuresBefore = failures.Count;
            int links = CopyDirectoryRecursive(source, destination, entry.Name, reporter, failures, cancellationToken);
            bool complete = failures.Count == failuresBefore;

            if (!move)
            {
                if (links > 0)
                    failures.Add(FailureSummary.Line(entry.Name, string.Format("연결(정션 · 심볼릭 링크) {0}개는 복사하지 않았습니다", links)));

                // 다 옮기지 못한 폴더는 대기 목록에 남겨 다시 시도할 수 있게 한다.
                return complete;
            }

            // 이동은 전부 복사한 뒤에만 원본을 지운다. 하나라도 빠졌으면 원본을 그대로 둔다.
            if (!complete)
                return false;

            // 여기부터는 대상에 모두 있다. 대기 목록에 남기면 다시 눌렀을 때 한 번 더 복사되므로 처리된 것으로 본다.
            if (links > 0)
            {
                // 원본을 지우면 복사하지 않은 연결이 함께 사라진다.
                failures.Add(FailureSummary.Line(entry.Name, string.Format("연결(정션 · 심볼릭 링크) {0}개가 들어 있어 원본을 지우지 않았습니다 — 나머지는 모두 복사되었습니다", links)));
            }
            else if (!TryDeleteDirectory(source))
            {
                failures.Add(FailureSummary.Line(entry.Name, "복사는 되었지만 원본 일부를 지우지 못했습니다"));
            }

            return true;
        }

        /// <summary>
        /// 폴더를 통째로 복사한다. 못 옮긴 파일 · 읽지 못한 하위 폴더는 <paramref name="failures"/>에 모으고 나머지를 이어간다 —
        /// 파일 하나가 잠겨 있다고 폴더 전체를 포기하지 않는다. 취소는 그대로 올린다.
        /// </summary>
        /// <param name="displayName">실패 안내에 쓰는 이름. 고른 폴더부터의 경로다("사진\여행").</param>
        /// <returns>건너뛴 연결(정션 · 심볼릭 링크)의 수. 따라가면 재귀가 끝나지 않을 수 있어 복사하지 않는다.</returns>
        private static int CopyDirectoryRecursive(string source, string destination, string displayName, TransferReporter reporter, List<string> failures, CancellationToken cancellationToken)
        {
            string[] files;
            string[] directories;

            try
            {
                Directory.CreateDirectory(destination);

                files = Directory.GetFiles(source);
                directories = Directory.GetDirectories(source);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                AppLog.Warn(ex);
                failures.Add(FailureSummary.Line(displayName, DescribeFailure(ex)));

                return 0;
            }

            foreach (string file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string name = Path.GetFileName(file);

                // 폴더 하나가 오래 걸릴 때 무엇을 하는 중인지 표시줄로 알린다.
                reporter.BeginFile(name);

                try
                {
                    FileTransfer.Copy(file, Path.Combine(destination, name), reporter.ReportBytes, cancellationToken);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
                {
                    AppLog.Warn(ex);
                    failures.Add(FailureSummary.Line(Path.Combine(displayName, name), DescribeFailure(ex)));
                }
            }

            int links = 0;

            foreach (string directory in directories)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string name = Path.GetFileName(directory);

                if (DirectoryLinks.IsReparsePoint(directory))
                {
                    links++;

                    continue;
                }

                links += CopyDirectoryRecursive(directory, Path.Combine(destination, name), Path.Combine(displayName, name), reporter, failures, cancellationToken);
            }

            return links;
        }

        /// <summary>이동을 마친 뒤 원본 폴더를 지운다. 끝내 못 지운 것이 있으면 false(무엇을 못 지웠는지는 로그에 남는다).</summary>
        private static bool TryDeleteDirectory(string path)
        {
            return DeleteTree(path, Path.GetFileName(path), null, CancellationToken.None);
        }

        /// <summary>
        /// 폴더를 안의 내용까지 지운다. 이동의 원본 지우기와 영구 삭제가 함께 쓴다.
        ///
        /// <see cref="Directory.Delete(string, bool)"/>에 맡기지 않는 이유가 둘 있다. 읽기 전용 파일을 만나면 거부하고
        /// (Windows 탐색기는 지운다), 폴더 안에 정션이 있으면 지우고 나서도 권한 예외를 던진다(실측).
        /// 그래서 직접 내려가며 지운다 — 읽기 전용은 풀고, <b>연결(정션 · 심볼릭 링크)은 따라 들어가지 않고 연결 자신만 지운다</b>
        /// (따라 들어가면 연결이 가리키는 다른 곳의 파일을 지우게 된다). 못 지운 것은 건너뛰고 나머지를 이어간다.
        /// </summary>
        /// <param name="failures">못 지운 것을 모을 목록. 필요 없으면 null.</param>
        /// <returns>남김없이 지웠으면 true.</returns>
        private static bool DeleteTree(string path, string displayName, List<string>? failures, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // 속성을 읽지 못한 것도 연결로 본다 — 안이 비어 있지 않으면 아래 지우기가 실패할 뿐, 엉뚱한 곳을 지우지는 않는다.
            if (DirectoryLinks.IsReparsePoint(path))
                return DeleteEntry(path, true, displayName, failures);

            string[] files;
            string[] directories;

            try
            {
                files = Directory.GetFiles(path);
                directories = Directory.GetDirectories(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppLog.Warn(ex);
                failures?.Add(FailureSummary.Line(displayName, DescribeFailure(ex)));

                return false;
            }

            bool complete = true;

            foreach (string file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                complete &= DeleteEntry(file, false, Path.Combine(displayName, Path.GetFileName(file)), failures);
            }

            foreach (string directory in directories)
            {
                complete &= DeleteTree(directory, Path.Combine(displayName, Path.GetFileName(directory)), failures, cancellationToken);
            }

            // 안에 남은 것이 있으면 폴더 자신은 지울 수 없다. 이미 그 이유를 적었으므로 여기서 또 실패로 치지 않는다.
            return complete && DeleteEntry(path, true, displayName, failures);
        }

        /// <summary>파일 하나 또는 (빈) 폴더 하나를 지운다. 읽기 전용이면 특성을 풀고 지운다.</summary>
        private static bool DeleteEntry(string path, bool isDirectory, string displayName, List<string>? failures)
        {
            try
            {
                FileAttributes attributes = File.GetAttributes(path);

                if (attributes.HasFlag(FileAttributes.ReadOnly))
                    File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);

                if (isDirectory)
                {
                    // 재귀하지 않는다. 연결이면 연결만 사라지고 가리키던 곳은 그대로다.
                    Directory.Delete(path, false);
                }
                else
                {
                    File.Delete(path);
                }

                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppLog.Warn(ex);
                failures?.Add(FailureSummary.Line(displayName, DescribeFailure(ex)));

                return false;
            }
        }

        /// <summary>
        /// 같은 폴더에 복사할 때 쓸 새 이름. "사진 - 복사본.jpg", 그것도 있으면 "사진 - 복사본 (2).jpg" …
        /// 폴더는 확장자를 나누지 않는다.
        /// </summary>
        internal static string MakeCopyName(string directory, string name, bool isDirectory)
        {
            string stem = isDirectory ? name : Path.GetFileNameWithoutExtension(name);
            string extension = isDirectory ? string.Empty : Path.GetExtension(name);
            string candidate = stem + " - 복사본" + extension;

            for (int n = 2; File.Exists(Path.Combine(directory, candidate)) || Directory.Exists(Path.Combine(directory, candidate)); n++)
            {
                candidate = string.Format("{0} - 복사본 ({1}){2}", stem, n, extension);
            }

            return candidate;
        }

        // ================= 삭제 =================

        public Task<DeleteResult> DeleteAsync(IReadOnlyList<FileSystemInfo> targets, CancellationToken cancellationToken = default)
        {
            return Task.Run(() => Delete(targets, cancellationToken));
        }

        /// <summary>휴지통을 거치지 않고 지운다. 취소되면 그때까지 지운 것은 그대로 두고 멈춘다.</summary>
        private static DeleteResult Delete(IReadOnlyList<FileSystemInfo> targets, CancellationToken cancellationToken)
        {
            bool any = false;
            List<string> failures = new List<string>();

            foreach (FileSystemInfo target in targets)
            {
                if (cancellationToken.IsCancellationRequested)
                    break;

                try
                {
                    if (target is DirectoryInfo)
                    {
                        if (!Directory.Exists(target.FullName))
                            continue;

                        // 폴더는 일부만 지워졌어도 목록을 다시 읽어야 한다.
                        any = true;
                        DeleteTree(target.FullName, target.Name, failures, cancellationToken);
                    }
                    else if (File.Exists(target.FullName))
                    {
                        any |= DeleteEntry(target.FullName, false, target.Name, failures);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            return new DeleteResult(any, failures);
        }

        public Task<DeleteResult> RecycleAsync(IReadOnlyList<FileSystemInfo> targets)
        {
            // 휴지통으로 보내는 일은 셸(SHFileOperation)이 하므로 STA 스레드에서 돌린다.
            return StaTask.Run(() => Recycle(targets));
        }

        private static DeleteResult Recycle(IReadOnlyList<FileSystemInfo> targets)
        {
            bool any = false;
            List<string> failures = new List<string>();

            foreach (FileSystemInfo target in targets)
            {
                bool isDirectory = target is DirectoryInfo;

                try
                {
                    if (isDirectory ? !Directory.Exists(target.FullName) : !File.Exists(target.FullName))
                        continue;

                    // 휴지통에 넣을 수 없는 항목(네트워크 공유 · 휴지통보다 큰 파일)이면 셸이 영구 삭제를 묻는다.
                    // 거기서 그만두면 남은 항목도 멈춘다 — 같은 위치의 다음 항목도 같은 질문을 받게 된다.
                    if (!ShellRecycleBin.Send(target.FullName))
                        break;

                    any = true;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    AppLog.Warn(ex);
                    failures.Add(FailureSummary.Line(target.Name, DescribeFailure(ex)));
                }
            }

            return new DeleteResult(any, failures);
        }

        // ================= 실패 사유 =================

        // 실패 이유를 가르는 Win32 오류 번호.
        private const int ErrorNotSameDevice = 17;
        private const int ErrorSharingViolation = 32;
        private const int ErrorLockViolation = 33;
        private const int ErrorHandleDiskFull = 39;
        private const int ErrorDiskFull = 112;
        private const int ErrorFilenameExcedRange = 206;

        /// <summary>
        /// 실패 이유를 사용자가 무엇을 하면 되는지 알 수 있는 말로 바꾼다. 가려 낼 수 없는 것은 뭉뚱그려 적고,
        /// 정확한 예외는 로그에 남는다.
        /// </summary>
        internal static string DescribeFailure(Exception ex)
        {
            if (ex is UnauthorizedAccessException)
                return "접근 권한이 없습니다";

            if (ex is PathTooLongException)
                return "경로가 너무 깁니다";

            switch (Win32Code(ex))
            {
                case ErrorSharingViolation:
                case ErrorLockViolation:
                    return "다른 프로그램이 사용 중입니다";

                case ErrorDiskFull:
                case ErrorHandleDiskFull:
                    return "디스크 공간이 부족합니다";

                case ErrorFilenameExcedRange:
                    return "경로가 너무 깁니다";

                default:
                    return "사용 중이거나 읽고 쓸 수 없습니다";
            }
        }

        /// <summary>
        /// 예외에 든 Win32 오류 번호. .NET은 <c>0x8007xxxx</c> 꼴의 HRESULT로, <see cref="FileTransfer"/>는 번호 그대로 넣으므로
        /// 아래 16비트만 본다.
        /// </summary>
        private static int Win32Code(Exception ex)
        {
            return ex.HResult & 0xFFFF;
        }

        // ================= 이름 변경 · 새 폴더 =================

        public string? Rename(FileSystemInfo target, string newName)
        {
            string? directory = Path.GetDirectoryName(target.FullName);

            // 드라이브 루트에는 부모가 없다.
            if (directory == null)
                return "이 항목은 이름을 변경하실 수 없습니다.";

            string source = target.FullName;
            string destination = Path.Combine(directory, newName);

            if (string.Equals(source, destination, StringComparison.Ordinal))
                return null;

            bool caseOnly = string.Equals(source, destination, StringComparison.OrdinalIgnoreCase);
            bool isFile = target is FileInfo;

            if (!caseOnly && (File.Exists(destination) || Directory.Exists(destination)))
                return string.Format("\"{0}\"이(가) 이미 있습니다.", newName);

            try
            {
                if (isFile)
                {
                    File.Move(source, destination);
                }
                else if (caseOnly)
                {
                    // 대소문자만 바꾸는 폴더 이름 변경은 임시 이름을 한 번 거친다.
                    string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N"));
                    Directory.Move(source, temporary);
                    Directory.Move(temporary, destination);
                }
                else
                {
                    Directory.Move(source, destination);
                }

                return null;
            }
            catch (UnauthorizedAccessException ex)
            {
                AppLog.Warn(ex);

                return "이름을 변경할 권한이 없습니다.";
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException)
            {
                AppLog.Warn(ex);

                return "이름을 변경하실 수 없습니다.";
            }
        }

        public string? CreateDirectory(string parentPath, string name)
        {
            string path = Path.Combine(parentPath, name);

            try
            {
                if (Directory.Exists(path) || File.Exists(path))
                    return "같은 이름의 항목이 이미 있습니다.";

                Directory.CreateDirectory(path);

                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                AppLog.Warn(ex);

                return "폴더를 만들 수 없습니다.";
            }
        }

        /// <summary>
        /// 진행 상황을 표시줄로 보낸다.
        ///
        /// <c>CopyFileEx</c>의 콜백은 초당 수백 번 올 수 있으므로 <see cref="ReportThrottle"/>로 솎아 보낸다.
        /// 항목·파일이 바뀌는 순간과 파일을 다 쓴 순간은 반드시 보낸다. 복사를 수행하는 스레드에서 불린다.
        /// </summary>
        private sealed class TransferReporter
        {
            private readonly IProgress<TransferProgress>? _progress;
            private readonly int _total;
            private readonly ReportThrottle _throttle = new ReportThrottle();

            private readonly long _totalBytes;

            private int _completed;
            private string _name = string.Empty;

            /// <summary>끝난 파일들에서 쓴 바이트.</summary>
            private long _bytesBefore;

            /// <summary>지금 파일에서 여기까지 쓴 바이트.</summary>
            private long _fileBytes;

            /// <param name="totalBytes">작업 전체의 바이트. 재지 않았으면 0.</param>
            public TransferReporter(IProgress<TransferProgress>? progress, int total, long totalBytes)
            {
                _progress = progress;
                _total = total;
                _totalBytes = totalBytes;
            }

            /// <summary>대기 목록의 다음 줄로 넘어갔다.</summary>
            public void BeginItem(int completed, string name)
            {
                _completed = completed;

                BeginFile(name);
            }

            /// <summary>다음 파일을 쓰기 시작했다. 앞 파일에서 쓴 양은 "끝난 양"으로 넘긴다.</summary>
            public void BeginFile(string name)
            {
                _name = name;
                _bytesBefore += _fileBytes;
                _fileBytes = 0;

                Send(0, 0, true);
            }

            /// <summary><see cref="FileTransfer"/>가 덩어리마다 부른다.</summary>
            public void ReportBytes(long completed, long total)
            {
                _fileBytes = completed;

                Send(completed, total, false);
            }

            private void Send(long completed, long total, bool force)
            {
                if (_progress == null)
                    return;

                // 파일을 다 쓴 순간(100%)은 간격과 상관없이 보낸다.
                if (!_throttle.TryPass(force || completed == total))
                    return;

                _progress.Report(new TransferProgress
                {
                    Completed = _completed,
                    Total = _total,
                    CurrentName = _name,
                    BytesCompleted = completed,
                    BytesTotal = total,
                    OverallBytesCompleted = _bytesBefore + _fileBytes,
                    OverallBytesTotal = _totalBytes
                });
            }
        }
    }
}
