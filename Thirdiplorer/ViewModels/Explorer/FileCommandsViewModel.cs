using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.Settings;

namespace Thirdiplorer.ViewModels.Explorer
{
    /// <summary>
    /// 파일 목록에 대한 조작 — 상단 단축 버튼 · 단축키 · 컨텍스트 메뉴 · 더블클릭이 모두 여기로 온다.
    /// 실제 파일시스템 일은 <see cref="IFileOperationService"/>가 하고, 여기서는 선택을 읽고
    /// 사용자에게 묻고 결과를 화면(목록 · 표시줄 · 대기 목록)에 반영한다.
    ///
    /// 관심사별로 파일을 나눴다: 여기(열기 · 미리보기 · 메뉴), <c>.Navigation.cs</c>(이동),
    /// <c>.Transfer.cs</c>(복사·이동 대기 목록과 실행 · 취소), <c>.Edit.cs</c>(삭제 · 이름 · 새 폴더 · 바로 가기 · 경로).
    /// </summary>
    public sealed partial class FileCommandsViewModel : ObservableObject
    {
        /// <summary>파일을 한꺼번에 열 때 이보다 많으면 먼저 확인한다(실수로 수백 개 창이 뜨지 않게).</summary>
        private const int ConfirmOpenCount = 10;

        /// <summary>관리자 권한으로 실행할 수 있는 형식.</summary>
        private static readonly HashSet<string> ElevatableExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".exe", ".bat", ".cmd", ".msi"
        };

        private readonly FileListViewModel _fileList;
        private readonly StatusViewModel _status;
        private readonly INavigationService _navigation;
        private readonly IDialogService _dialogs;
        private readonly IFileOperationService _fileOperations;
        private readonly IShortcutService _shortcuts;
        private readonly IPreviewService _preview;
        private readonly IClipboardService _clipboard;
        private readonly AppSettings _settings;

        /// <summary>복사·이동·삭제를 하나씩만 돌린다.</summary>
        private readonly SerialRunner _runner;

        public FileCommandsViewModel(
            FileListViewModel fileList,
            StatusViewModel status,
            INavigationService navigation,
            IDialogService dialogs,
            IFileOperationService fileOperations,
            IShortcutService shortcuts,
            IPreviewService preview,
            IClipboardService clipboard,
            AppSettings settings)
        {
            _fileList = fileList;
            _status = status;
            _navigation = navigation;
            _dialogs = dialogs;
            _fileOperations = fileOperations;
            _shortcuts = shortcuts;
            _preview = preview;
            _clipboard = clipboard;
            _settings = settings;

            _runner = new SerialRunner(OnUnexpectedFailure);

            // 둘 다 창과 수명이 같아 해제하지 않는다.
            _runner.BusyChanged += OnBusyChanged;
            _navigation.Navigated += OnNavigated;
        }

        /// <summary>예상 밖의 예외로 조작이 끝났을 때. 알리지 않으면 사용자는 아무 일도 없었던 것처럼 본다.</summary>
        private void OnUnexpectedFailure(Exception ex)
        {
            _status.ClearProgress();
            _dialogs.ShowMessage("작업 중 오류가 발생했습니다.\n" + ex.Message);
        }

        // ================= 열기 =================

        /// <summary>상단 "Open" 버튼. 선택한 항목 하나를 연다.</summary>
        [RelayCommand]
        private void Open()
        {
            FileListEntry? entry = _fileList.SingleSelectedEntry;

            if (entry == null)
            {
                _dialogs.ShowMessage("열 항목을 하나만 선택하여 주십시오.");

                return;
            }

            OpenEntry(entry);
        }

        /// <summary>
        /// 폴더면 들어가고 파일이면 연결된 프로그램으로 실행한다.
        /// Manager의 열기 제한 설정을 여기서 본다 — 더블클릭 · Enter · 컨텍스트 메뉴가 모두 여기를 지난다.
        /// </summary>
        [RelayCommand]
        private void OpenEntry(FileListEntry? entry)
        {
            if (entry == null)
                return;

            if (entry.Info is DirectoryInfo directory)
            {
                if (!CanOpenFolders())
                    return;

                // 목록을 읽은 뒤 바깥에서 지웠을 수 있다. 히스토리에 없는 곳을 남기지 않도록 먼저 확인한다.
                directory.Refresh();

                if (!directory.Exists)
                {
                    _dialogs.ShowMessage(string.Format("폴더를 찾을 수 없습니다.\n{0}", directory.FullName));
                    _navigation.Refresh();

                    return;
                }

                _navigation.OpenDirectory(directory);

                return;
            }

            if (CanOpenFiles() && !TryOpenFile(entry.FullPath))
                _dialogs.ShowMessage("파일을 열 수 없습니다.");
        }

        /// <summary>
        /// 여러 개를 고르고 Enter를 눌렀을 때. 폴더가 섞여 있으면 고른 폴더들의 내용을 이어 붙여 보이고,
        /// 파일만 골랐으면 각각 연다.
        /// </summary>
        public void OpenSelected()
        {
            List<DirectoryInfo> directories = new List<DirectoryInfo>();
            List<FileListEntry> files = new List<FileListEntry>();

            foreach (FileListEntry entry in _fileList.SelectedEntries)
            {
                if (entry.Info is DirectoryInfo directory)
                {
                    directories.Add(directory);
                }
                else
                {
                    files.Add(entry);
                }
            }

            if (directories.Count > 0)
            {
                if (CanOpenFolders())
                    _fileList.ShowDirectories(directories);

                return;
            }

            if (files.Count == 0 || !CanOpenFiles())
                return;

            if (files.Count > ConfirmOpenCount && !_dialogs.Confirm(string.Format("{0}개 파일을 한꺼번에 여시겠습니까?", files.Count)))
                return;

            List<string> failed = new List<string>();

            foreach (FileListEntry file in files)
            {
                if (!TryOpenFile(file.FullPath))
                    failed.Add(file.Name);
            }

            if (failed.Count > 0)
                _dialogs.ShowMessage(string.Format("{0}개 파일을 열 수 없습니다.\n{1}", failed.Count, string.Join("\n", failed)));
        }

        /// <summary>항목이 들어 있는 폴더를 열고 그 항목을 고른다. 검색 결과에서 쓴다.</summary>
        [RelayCommand]
        private void OpenFileLocation(FileListEntry? entry)
        {
            DirectoryInfo? parent = entry == null ? null : (entry.Info as FileInfo)?.Directory ?? (entry.Info as DirectoryInfo)?.Parent;

            if (entry == null || parent == null)
                return;

            _fileList.SelectAfterNextListing(entry.FullPath);
            _navigation.OpenDirectory(parent);
        }

        /// <summary>실행 파일을 관리자 권한으로 실행한다(UAC 확인이 뜬다).</summary>
        [RelayCommand]
        private void RunAsAdministrator(FileListEntry? entry)
        {
            if (entry == null || !(entry.Info is FileInfo file) || !CanOpenFiles())
                return;

            ProcessStartInfo info = new ProcessStartInfo(file.FullName)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = file.DirectoryName ?? string.Empty
            };

            try
            {
                // 돌려받는 Process는 지켜볼 일이 없으므로 핸들만 바로 놓는다(실행한 프로그램은 그대로 돈다).
                using (Process.Start(info))
                {
                }
            }
            catch (Win32Exception ex)
            {
                // UAC 창에서 취소하면 여기로 온다. 사용자가 고른 것이므로 알리지 않는다.
                AppLog.Trace(ex);
            }
        }

        /// <summary>관리자 권한 실행을 메뉴에 보일 항목인지.</summary>
        public static bool CanRunAsAdministrator(FileListEntry entry)
        {
            return entry.Kind == FileEntryKind.File && entry.Extension != null && ElevatableExtensions.Contains(entry.Extension);
        }

        /// <summary>셸 연결 프로그램으로 연다. 연결 프로그램이 없는 확장자 등으로 실패하면 false.</summary>
        private static bool TryOpenFile(string path)
        {
            return TryShell(() => ShellExecutor.Open(path));
        }

        /// <summary>셸에 맡기는 일(열기 · 연결 프로그램 · 탐색기에서 보기)을 하고, 실패하면 기록하고 false.</summary>
        private static bool TryShell(Action action)
        {
            try
            {
                action();

                return true;
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException)
            {
                AppLog.Warn(ex);

                return false;
            }
        }

        // ================= Windows에 맡기는 것 =================

        /// <summary>"연결 프로그램" 창을 띄워 그 파일을 어떤 프로그램으로 열지 고르게 한다.</summary>
        [RelayCommand]
        private void OpenWith(FileListEntry? entry)
        {
            if (entry == null || !(entry.Info is FileInfo) || !CanOpenFiles())
                return;

            if (!TryShell(() => ShellExecutor.OpenWith(entry.FullPath)))
                _dialogs.ShowMessage("연결 프로그램 창을 열 수 없습니다.");
        }

        /// <summary>Windows 탐색기를 열어 그 항목을 고른 상태로 보인다.</summary>
        [RelayCommand]
        private void RevealInExplorer(FileSystemInfo? target)
        {
            if (target != null && !TryShell(() => ShellExecutor.RevealInExplorer(target.FullName)))
                _dialogs.ShowMessage("Windows 탐색기를 열 수 없습니다.");
        }

        /// <summary>Windows의 속성 창을 띄운다(줄 메뉴 · 트리 메뉴).</summary>
        [RelayCommand]
        private void ShowPropertiesOf(FileSystemInfo? target)
        {
            if (target != null && !ShellExecutor.ShowProperties(target.FullName))
                _dialogs.ShowMessage("속성 창을 열 수 없습니다.");
        }

        /// <summary>
        /// Alt+Enter · 줄 메뉴의 "속성". 하나를 골랐으면 그 항목의, 아무것도 고르지 않았으면 지금 폴더의 속성을 보인다.
        /// </summary>
        [RelayCommand]
        private void ShowProperties()
        {
            FileSystemInfo? target = _fileList.SingleSelectedEntry?.Info;

            if (target == null && _fileList.SelectedEntries.Count == 0)
                target = _navigation.CurrentDirectory;

            if (target == null)
            {
                _dialogs.ShowMessage("속성을 볼 항목을 하나만 선택하여 주십시오.");

                return;
            }

            ShowPropertiesOf(target);
        }

        /// <summary>빈 곳 메뉴의 "속성". 선택과 상관없이 지금 열려 있는 폴더의 속성을 보인다.</summary>
        [RelayCommand]
        private void ShowFolderProperties()
        {
            ShowPropertiesOf(_navigation.CurrentDirectory);
        }

        /// <summary>빈 곳 메뉴의 "Windows 탐색기에서 열기". 지금 폴더를 탐색기 창으로 연다.</summary>
        [RelayCommand]
        private void OpenFolderInExplorer()
        {
            DirectoryInfo? current = _navigation.CurrentDirectory;

            if (current != null && !TryOpenFile(current.FullName))
                _dialogs.ShowMessage("Windows 탐색기를 열 수 없습니다.");
        }

        private bool CanOpenFolders()
        {
            if (_settings.OpenPermission != OpenPermission.FilesOnly)
                return true;

            _dialogs.ShowMessage("열기 제한 설정으로 폴더를 열 수 없습니다.\nManager 화면의 List View에서 바꿀 수 있습니다.");

            return false;
        }

        private bool CanOpenFiles()
        {
            if (_settings.OpenPermission != OpenPermission.FoldersOnly)
                return true;

            _dialogs.ShowMessage("열기 제한 설정으로 파일을 열 수 없습니다.\nManager 화면의 List View에서 바꿀 수 있습니다.");

            return false;
        }

        /// <summary>줄의 오른쪽 버튼 메뉴를 띄워도 되는지. Manager에서 잠겨 있으면 안내하고 false.</summary>
        public bool IsContextMenuAllowed()
        {
            if (!_settings.ContextMenuLocked)
                return true;

            _dialogs.ShowMessage("오른쪽 버튼 메뉴가 잠겨 있습니다.\nManager 화면의 Lock에서 풀 수 있습니다.");

            return false;
        }

        /// <summary>Space 미리보기. 미리보기가 없는 형식이면 표시줄로 알린다.</summary>
        public void Preview(FileListEntry entry)
        {
            // 그림 보기 창이 앞뒤 그림으로 넘어갈 수 있게, 목록의 항목을 화면에 보이는 순서대로 함께 넘긴다.
            List<FileSystemInfo> siblings = new List<FileSystemInfo>();

            foreach (FileListEntry visible in _fileList.VisibleEntries)
            {
                siblings.Add(visible.Info);
            }

            if (!_preview.ShowPreview(entry.Info, siblings))
                _status.ShowNotice("미리보기를 지원하지 않는 형식입니다");
        }
    }
}
