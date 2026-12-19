using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.ViewModels.Sharing
{
    /// <summary>
    /// 올리기 · 내려받기에서 사용자가 고른 항목(파일 또는 폴더) 하나. 폴더면 안의 파일을 모두 펼쳐 둔다.
    /// 덮어쓰기 확인은 이 단위로 한 번만 한다 — 파일 목록의 복사처럼, 있는 폴더에 합치기로 했으면 안의 파일은 묻지 않는다.
    /// </summary>
    internal sealed class FtpTransferItem
    {
        public FtpTransferItem(string name, bool isDirectory, string targetPath)
        {
            Name = name;
            IsDirectory = isDirectory;
            TargetPath = targetPath;
        }

        public string Name { get; }

        public bool IsDirectory { get; }

        /// <summary>받는 쪽에 생길 이 항목의 경로.</summary>
        public string TargetPath { get; }

        /// <summary>받는 쪽에 만들 폴더. 상위 폴더가 먼저 온다. 파일 항목이면 비어 있다.</summary>
        public List<string> Directories { get; } = new List<string>();

        public List<FtpTransferFile> Files { get; } = new List<FtpTransferFile>();
    }

    /// <summary>옮길 파일 하나.</summary>
    internal sealed class FtpTransferFile
    {
        public FtpTransferFile(string sourcePath, string targetPath, string displayName, long? size)
        {
            SourcePath = sourcePath;
            TargetPath = targetPath;
            DisplayName = displayName;
            Size = size;
        }

        public string SourcePath { get; }

        public string TargetPath { get; }

        /// <summary>표시줄 · 실패 안내에 쓰는 이름. 폴더 안의 파일이면 "사진/a.jpg"처럼 고른 항목부터의 경로다.</summary>
        public string DisplayName { get; }

        /// <summary>파일 크기(바이트). 모르면 null이고, 그때 진행 백분율을 보이지 않는다.</summary>
        public long? Size { get; }
    }

    /// <summary>고른 항목을 옮길 파일 목록으로 펼친다. 옮길 수 없는 것은 목록에 넣지 않고 이유를 모은다.</summary>
    internal static class FtpTransferPlan
    {
        /// <summary>
        /// 로컬 파일 · 폴더를 서버 폴더로 올릴 목록. 폴더는 숨김 · 시스템 파일까지 모두 담는다(파일 목록의 복사와 같다).
        /// 연결 지점(정션 · 심볼릭 링크)은 따라가지 않는다 — 자기 조상을 가리키면 끝없이 돈다.
        /// </summary>
        public static List<FtpTransferItem> ForUpload(IEnumerable<string> localPaths, string remoteFolder, List<string> failures)
        {
            List<FtpTransferItem> items = new List<FtpTransferItem>();

            foreach (string path in localPaths)
            {
                string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));

                if (name.Length == 0)
                {
                    failures.Add(FailureSummary.Line(path, "드라이브 전체는 올릴 수 없습니다"));

                    continue;
                }

                string target = SharingViewModel.CombineRemote(remoteFolder, name);

                if (File.Exists(path))
                {
                    FtpTransferItem item = new FtpTransferItem(name, false, target);
                    item.Files.Add(new FtpTransferFile(path, target, name, new FileInfo(path).Length));
                    items.Add(item);
                }
                else if (Directory.Exists(path))
                {
                    FtpTransferItem item = new FtpTransferItem(name, true, target);

                    try
                    {
                        AddLocalTree(item, new DirectoryInfo(path), target, name);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        failures.Add(FailureSummary.Line(name, "폴더를 읽을 수 없습니다"));

                        continue;
                    }

                    items.Add(item);
                }
                else
                {
                    failures.Add(FailureSummary.Line(name, "원본이 없습니다"));
                }
            }

            return items;
        }

        /// <summary>
        /// 서버 파일 · 폴더를 로컬 폴더로 내려받을 목록. 폴더는 서버에서 목록을 읽어 가며 펼친다.
        /// 서버는 Windows가 쓰지 못하는 이름(<c>a:b</c>, <c>CON</c> …)을 허용하므로 그런 항목은 건너뛰고 이유를 모은다.
        /// </summary>
        public static async Task<List<FtpTransferItem>> ForDownloadAsync(IFtpService ftp, IEnumerable<FtpEntry> entries, string localFolder, List<string> failures, CancellationToken cancellationToken)
        {
            List<FtpTransferItem> items = new List<FtpTransferItem>();

            foreach (FtpEntry entry in entries)
            {
                string? problem = WindowsNames.Problem(entry.Name);

                if (problem != null)
                {
                    failures.Add(FailureSummary.Line(entry.Name, problem));

                    continue;
                }

                string target = Path.Combine(localFolder, entry.Name);
                bool isDirectory = entry.Kind == FileEntryKind.Directory;
                FtpTransferItem item = new FtpTransferItem(entry.Name, isDirectory, target);

                if (isDirectory)
                {
                    await AddRemoteTreeAsync(ftp, item, entry.FullPath, target, entry.Name, failures, cancellationToken);
                }
                else
                {
                    item.Files.Add(new FtpTransferFile(entry.FullPath, target, entry.Name, entry.SizeBytes));
                }

                items.Add(item);
            }

            return items;
        }

        private static void AddLocalTree(FtpTransferItem item, DirectoryInfo directory, string remoteDirectory, string displayName)
        {
            // 기본값(AttributesToSkip = Hidden | System)은 숨긴 파일을 빼므로 연결 지점만 건너뛰게 명시한다.
            EnumerationOptions options = new EnumerationOptions
            {
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = true
            };

            item.Directories.Add(remoteDirectory);

            foreach (FileInfo file in directory.EnumerateFiles("*", options))
            {
                item.Files.Add(new FtpTransferFile(file.FullName, SharingViewModel.CombineRemote(remoteDirectory, file.Name), displayName + "/" + file.Name, file.Length));
            }

            foreach (DirectoryInfo child in directory.EnumerateDirectories("*", options))
            {
                AddLocalTree(item, child, SharingViewModel.CombineRemote(remoteDirectory, child.Name), displayName + "/" + child.Name);
            }
        }

        private static async Task AddRemoteTreeAsync(IFtpService ftp, FtpTransferItem item, string remoteDirectory, string localDirectory, string displayName, List<string> failures, CancellationToken cancellationToken)
        {
            item.Directories.Add(localDirectory);

            IReadOnlyList<FtpEntry> children;

            try
            {
                children = await ftp.ListAsync(remoteDirectory, cancellationToken);
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                failures.Add(FailureSummary.Line(displayName, "폴더를 읽지 못했습니다 — " + SharingViewModel.DescribeError(ex)));

                return;
            }

            foreach (FtpEntry child in children)
            {
                string childDisplay = displayName + "/" + child.Name;
                string? problem = WindowsNames.Problem(child.Name);

                if (problem != null)
                {
                    failures.Add(FailureSummary.Line(childDisplay, problem));

                    continue;
                }

                string target = Path.Combine(localDirectory, child.Name);

                if (child.Kind == FileEntryKind.Directory)
                {
                    await AddRemoteTreeAsync(ftp, item, child.FullPath, target, childDisplay, failures, cancellationToken);
                }
                else
                {
                    item.Files.Add(new FtpTransferFile(child.FullPath, target, childDisplay, child.SizeBytes));
                }
            }
        }
    }
}
