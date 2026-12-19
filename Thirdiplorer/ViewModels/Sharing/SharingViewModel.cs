using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.ViewModels.Explorer;

namespace Thirdiplorer.ViewModels.Sharing
{
    /// <summary>
    /// Sharing 화면 — FTP 접속칸 · 서버 목록 · 도구 버튼 · 끌어다 놓기.
    /// 파일이 여럿이라 partial로 나눈다: 본체(접속 · 이동 · 선택 · 설정) · .Transfer(올리기 · 내려받기 · 취소) · .Edit(삭제 · 이름 바꾸기).
    ///
    /// 서버 쪽 상태(지금 보고 있는 폴더, 목록)는 여기 있고, <see cref="IFtpService"/>는 네트워크 일만 한다.
    /// 조작은 <see cref="SerialRunner"/>로 하나씩만 돈다 — FTP 연결 하나를 공유하므로 겹치면 안 되고,
    /// 겹치면 목록을 그리는 도중에 폴더가 바뀌어 엉뚱한 목록이 보인다.
    /// </summary>
    public sealed partial class SharingViewModel : ObservableObject, ISettingsParticipant
    {
        private const string NotConnectedText = "Not Connected";

        private readonly IFtpService _ftp;
        private readonly IDialogService _dialogs;
        private readonly AppSettings _settings;
        private readonly INavigationService _navigation;
        private readonly FileListViewModel _fileList;
        private readonly StatusViewModel _status;
        private readonly SerialRunner _runner;

        /// <summary>지금 보고 있는 서버 폴더. 접속 전이면 null.</summary>
        private string? _currentPath;

        /// <summary>머리글에 쓰는 접속 대상("user@host", 포트가 21이 아니면 ":포트"까지). 접속 전이면 빈 문자열.</summary>
        private string _connectionLabel = string.Empty;

        /// <summary>
        /// 설정 파일에 남길 접속 정보. 마지막으로 접속에 성공한 값이다 — 입력칸의 값을 그대로 남기면 오타 난 주소가 기억된다.
        /// </summary>
        private string _savedHost = string.Empty;
        private int _savedPort = SettingsData.DefaultFtpPort;
        private string _savedUser = string.Empty;

        /// <summary>FTP 목록에서 고른 항목. View가 <see cref="UpdateSelection"/>으로 알려 준다.</summary>
        private IReadOnlyList<FtpEntry> _selection = Array.Empty<FtpEntry>();

        /// <param name="fileList">올릴 항목을 고르는 파일 목록. 선택만 읽는다.</param>
        /// <param name="status">전송 진행과 결과를 적는 표시줄.</param>
        public SharingViewModel(IFtpService ftp, IDialogService dialogs, AppSettings settings, INavigationService navigation, FileListViewModel fileList, StatusViewModel status)
        {
            _ftp = ftp;
            _dialogs = dialogs;
            _settings = settings;
            _navigation = navigation;
            _fileList = fileList;
            _status = status;

            _runner = new SerialRunner(OnUnexpectedFailure);
            _runner.BusyChanged += (sender, e) => IsBusy = _runner.IsBusy;
        }

        /// <summary>선택을 바꿔 달라는 부탁(모두 선택 · 해제). FTP 목록 View가 따른다.</summary>
        public event EventHandler<FileListSelectionRequest>? SelectionRequested;

        // ================= 화면 상태 =================

        [ObservableProperty]
        private string _host = string.Empty;

        [ObservableProperty]
        private string _port = SettingsData.DefaultFtpPort.ToString();

        [ObservableProperty]
        private string _user = string.Empty;

        /// <summary>서버에 접속해 있는지. 아니면 도구 버튼이 흐려지고 막힌다.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(DisconnectCommand))]
        [NotifyCanExecuteChangedFor(nameof(ParentFolderCommand))]
        [NotifyCanExecuteChangedFor(nameof(AddressCheckCommand))]
        [NotifyCanExecuteChangedFor(nameof(UploadCommand))]
        [NotifyCanExecuteChangedFor(nameof(DownloadCommand))]
        [NotifyCanExecuteChangedFor(nameof(SelectAllCommand))]
        [NotifyCanExecuteChangedFor(nameof(ClearSelectionCommand))]
        [NotifyCanExecuteChangedFor(nameof(OpenFolderCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
        [NotifyCanExecuteChangedFor(nameof(RenameCommand))]
        [NotifyCanExecuteChangedFor(nameof(CreateFolderCommand))]
        [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
        private bool _isConnected;

        /// <summary>FTP 목록 머리글. 접속 전이면 "Not Connected", 접속 뒤에는 "user@host  /지금/폴더".</summary>
        [ObservableProperty]
        private string _headerText = NotConnectedText;

        public RangeObservableCollection<FtpEntry> Entries { get; } = new RangeObservableCollection<FtpEntry>();

        internal IReadOnlyList<FtpEntry> SelectedEntries
        {
            get { return _selection; }
        }

        /// <summary>
        /// FTP 목록의 정렬. 서버가 주는 순서는 제각각이라, 파일 목록처럼 폴더 먼저 · 이름순으로 시작한다.
        /// 열 머리글의 ▲▼가 이것을 따른다.
        /// </summary>
        public SortState Sort { get; } = new SortState(SortField.Name, true);

        /// <summary>
        /// 열 머리글을 눌렀을 때. 같은 열이면 방향을 뒤집고 다른 열이면 오름차순부터다(<see cref="SortState.Toggle"/>).
        /// 지금 목록을 새 순서로 다시 올린다 — 서버에 다시 묻지 않는다.
        /// </summary>
        [RelayCommand]
        private void SortBy(SortField field)
        {
            Sort.Toggle(field);
            Entries.ReplaceAll(Sorted(Entries));
        }

        /// <summary>지금 정렬 기준으로 줄을 세운다. 파일 목록과 같은 비교기를 쓴다.</summary>
        private List<FtpEntry> Sorted(IEnumerable<FtpEntry> entries)
        {
            List<FtpEntry> sorted = new List<FtpEntry>(entries);
            sorted.Sort(new EntryRowComparer(Sort.Field, Sort.Ascending));

            return sorted;
        }

        // ================= 접속 · 이동 =================

        /// <summary>접속칸의 값으로 접속한다. 비밀번호는 PasswordBox에서 바로 넘어오고 어디에도 남지 않는다.</summary>
        [RelayCommand]
        private void Connect(string? password)
        {
            if (!EnsureIdle())
                return;

            string host = Host.Trim();

            if (host.Length == 0)
            {
                _dialogs.ShowMessage("서버 주소를 입력하여 주십시오.");

                return;
            }

            if (!int.TryParse(Port.Trim(), out int port) || port < 1 || port > 65535)
            {
                _dialogs.ShowMessage("포트 번호는 1~65535 사이의 숫자여야 합니다.");

                return;
            }

            string user = User.Trim();
            string secret = password ?? string.Empty;

            Run(async cancellationToken =>
            {
                string startPath;

                // 응답 없는 주소는 제한 시간(15초)까지 기다린다. 그동안 아무 표시가 없으면 눌리지 않은 것처럼 보인다.
                // 표시줄의 "취소" · Esc로 멈출 수 있다.
                HeaderText = string.Format("Connecting...  {0}", DescribeConnection(host, port, user));
                _status.ShowProgress("FTP 서버에 접속하는 중...");

                try
                {
                    startPath = await _ftp.ConnectAsync(host, port, user, secret, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    // 접속을 시작하면서 전의 연결은 이미 닫혔다. 접속 안 됨으로 돌아간다.
                    Clear();

                    if (!_stoppingForExit)
                        _status.ShowNotice("접속을 취소했습니다");

                    return;
                }
                catch (Exception ex)
                {
                    AppLog.Warn(ex);
                    Clear();
                    _dialogs.ShowMessage(string.Format("FTP 서버에 접속하지 못했습니다.\n{0}:{1}\n\n{2}", host, port, DescribeError(ex)));

                    return;
                }

                _savedHost = host;
                _savedPort = port;
                _savedUser = user;
                _connectionLabel = DescribeConnection(host, port, user);

                // 시작 폴더를 읽지 못해도 접속은 된 것이다. 그 폴더에 머물러 새로 고침 · 상위 폴더로 다시 해 볼 수 있게 둔다.
                _currentPath = startPath;
                Entries.Clear();
                IsConnected = true;
                UpdateHeader();

                await LoadFolderAsync(startPath, cancellationToken);
            }, true);
        }

        /// <summary>연결을 끊고 목록을 비운다. 입력칸 값과 기억한 접속 정보는 그대로 둔다.</summary>
        [RelayCommand(CanExecute = nameof(IsConnected))]
        private void Disconnect()
        {
            if (!EnsureIdle())
                return;

            _ftp.Disconnect();
            Clear();
        }

        [RelayCommand(CanExecute = nameof(IsConnected))]
        private void ParentFolder()
        {
            if (!EnsureReady())
                return;

            string? parent = ParentOf(_currentPath!);

            if (parent == null)
            {
                _dialogs.ShowMessage("상위 폴더가 없습니다.");

                return;
            }

            Run(cancellationToken => LoadFolderAsync(parent, cancellationToken));
        }

        /// <summary>도구 버튼 "Open". 고른 폴더로 들어간다.</summary>
        [RelayCommand(CanExecute = nameof(IsConnected))]
        private void OpenFolder()
        {
            FtpEntry? entry = SingleSelection("폴더를 하나만 선택하여 주십시오.");

            if (entry == null)
                return;

            if (entry.Kind == FileEntryKind.File)
            {
                _dialogs.ShowMessage("파일은 열 수 없습니다. 폴더를 선택하여 주십시오.");

                return;
            }

            OpenEntry(entry);
        }

        /// <summary>줄을 두 번 눌렀을 때. 폴더면 들어간다.</summary>
        public void OpenEntry(FtpEntry entry)
        {
            if (entry.Kind == FileEntryKind.Directory && EnsureIdle())
                Run(cancellationToken => LoadFolderAsync(entry.FullPath, cancellationToken));
        }

        [RelayCommand(CanExecute = nameof(IsConnected))]
        private void Refresh()
        {
            if (!EnsureReady())
                return;

            string path = _currentPath!;

            Run(cancellationToken => LoadFolderAsync(path, cancellationToken));
        }

        /// <summary>
        /// 목록을 그 폴더로 바꾼다. 읽기에 성공했을 때만 지금 폴더를 바꾼다.
        /// 조작을 마친 뒤 목록을 다시 읽을 때도 부르므로 <see cref="Run"/>을 거치지 않는다.
        /// 취소는 그대로 올린다(창 닫기로 멈춘 것이라 알릴 것이 없다).
        /// </summary>
        private async Task LoadFolderAsync(string path, CancellationToken cancellationToken)
        {
            IReadOnlyList<FtpEntry> entries;

            try
            {
                entries = await _ftp.ListAsync(path, cancellationToken);
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                AppLog.Warn(ex);
                _dialogs.ShowMessage(string.Format("폴더를 읽지 못했습니다.\n{0}\n\n{1}", path, DescribeError(ex)));

                return;
            }

            _currentPath = path;
            UpdateHeader();
            Entries.ReplaceAll(Sorted(entries));
        }

        private void Clear()
        {
            _currentPath = null;
            _connectionLabel = string.Empty;
            IsConnected = false;
            UpdateHeader();
            Entries.Clear();
            _selection = Array.Empty<FtpEntry>();
        }

        private void UpdateHeader()
        {
            HeaderText = IsConnected ? string.Format("{0}  {1}", _connectionLabel, _currentPath) : NotConnectedText;
        }

        // ================= 선택 · 경로 =================

        /// <summary>FTP 목록의 선택이 바뀌었을 때 View가 부른다.</summary>
        public void UpdateSelection(IEnumerable selected)
        {
            _selection = selected.OfType<FtpEntry>().ToList();
        }

        [RelayCommand(CanExecute = nameof(IsConnected))]
        private void SelectAll()
        {
            SelectionRequested?.Invoke(this, FileListSelectionRequest.SelectAll);
        }

        [RelayCommand(CanExecute = nameof(IsConnected))]
        private void ClearSelection()
        {
            SelectionRequested?.Invoke(this, FileListSelectionRequest.Clear);
        }

        /// <summary>도구 버튼 "Address Check". 고른 항목의 서버 경로를 보여준다(선택해 복사할 수 있다).</summary>
        [RelayCommand(CanExecute = nameof(IsConnected))]
        private void AddressCheck()
        {
            FtpEntry? entry = SingleSelection("경로를 볼 항목을 하나만 선택하여 주십시오.");

            if (entry != null)
                _dialogs.ShowMessage(entry.FullPath);
        }

        // ================= 설정 =================

        /// <summary>기억해 둔 접속 정보(주소 · 포트 · 아이디)를 입력칸에 채운다. 비밀번호는 저장하지 않는다.</summary>
        public void Restore(SettingsData data)
        {
            _savedHost = data.FtpHost;
            _savedPort = data.FtpPort;
            _savedUser = data.FtpUser;

            Host = data.FtpHost;
            Port = data.FtpPort.ToString();
            User = data.FtpUser;
        }

        public void Capture(SettingsData data)
        {
            data.FtpHost = _savedHost;
            data.FtpPort = _savedPort;
            data.FtpUser = _savedUser;
        }

        // ================= 도우미 =================

        /// <summary>
        /// 조작 하나를 <see cref="SerialRunner"/>로 돌린다. 모든 조작이 취소 토큰을 받는다 —
        /// 창을 닫을 때 <see cref="StopForExit"/>가 목록 읽기 · 삭제까지 멈출 수 있게 하기 위해서다.
        /// </summary>
        /// <param name="showsCancel">표시줄에 "취소" 버튼을 보일지(올리기 · 내려받기).</param>
        private void Run(Func<CancellationToken, Task> operation, bool showsCancel = false)
        {
            _runner.Run(async () =>
            {
                CancellationTokenSource cts = new CancellationTokenSource();

                _operationCts = cts;
                CanCancel = showsCancel;

                try
                {
                    await operation(cts.Token);
                }
                catch (OperationCanceledException)
                {
                    // 취소는 각 조작이 알린다. 여기까지 온 것은 창을 닫느라 멈춘 조작이라 알릴 것이 없다.
                }
                finally
                {
                    if (ReferenceEquals(_operationCts, cts))
                        _operationCts = null;

                    // 표시줄의 진행 문구를 걷는다. 조작이 남긴 알림이 있으면 그것이 보인다.
                    if (showsCancel)
                        _status.ClearProgress();

                    CanCancel = false;
                    cts.Dispose();
                }
            });
        }

        /// <summary>안전망에 걸린 예상 밖의 예외. 알리지 않으면 사용자는 아무 일도 없었던 것으로 본다.</summary>
        private void OnUnexpectedFailure(Exception ex)
        {
            _status.ClearProgress();
            _dialogs.ShowMessage("FTP 작업 중 예상하지 못한 오류가 발생했습니다.\n" + ex.Message);
        }

        /// <summary>
        /// 다른 FTP 조작이 돌고 있지 않은지. 돌고 있으면 안내하고 false —
        /// 확인창을 띄운 뒤에야 조용히 무시되는 일이 없도록 조작 맨 앞에서 부른다.
        /// </summary>
        private bool EnsureIdle()
        {
            if (!_runner.IsBusy)
                return true;

            _dialogs.ShowMessage("다른 FTP 작업이 진행 중입니다. 끝난 뒤 다시 시도하여 주십시오.");

            return false;
        }

        /// <summary>접속해 있고 다른 조작이 돌고 있지 않은지. 아니면 안내하고 false.</summary>
        private bool EnsureReady()
        {
            if (!EnsureIdle())
                return false;

            if (_currentPath != null)
                return true;

            _dialogs.ShowMessage("먼저 FTP 서버에 접속하여 주십시오.");

            return false;
        }

        private bool IsSharingLocked()
        {
            if (!_settings.SharingLocked)
                return false;

            _dialogs.ShowMessage("Sharing 파일 전송이 잠겨 있습니다.\nManager 화면의 Lock에서 풀 수 있습니다.");

            return true;
        }

        /// <summary>고른 항목이 정확히 하나면 그것. 아니면 안내하고 null.</summary>
        private FtpEntry? SingleSelection(string message)
        {
            if (_selection.Count == 1)
                return _selection[0];

            _dialogs.ShowMessage(message);

            return null;
        }

        /// <summary>
        /// 실패를 안내창 하나로 알린다. 많으면 앞의 몇 개만 적는다. 실패가 없으면 아무것도 하지 않는다.
        /// </summary>
        private void ReportFailures(string title, List<string> failures)
        {
            string? message = FailureSummary.Compose(title, failures);

            if (message != null)
                _dialogs.ShowMessage(message);
        }

        /// <summary>
        /// 실패 이유를 한 줄로. 서버가 거절한 것(<see cref="FtpReplyException"/>)은 "No such file (550)"처럼 쓰고,
        /// 로그인 실패(530)는 무엇을 고치면 되는지 알 수 있게 바꿔 쓴다.
        /// 그 밖에는 가장 안쪽 예외의 문구를 쓴다 — 바깥 예외는 "안쪽 예외를 보라"는 말뿐일 때가 많다.
        /// </summary>
        internal static string DescribeError(Exception ex)
        {
            if (ex is FtpReplyException reply)
            {
                return reply.Code == "530"
                    ? string.Format("아이디 또는 비밀번호가 맞지 않습니다 ({0} {1})", reply.Code, reply.Text)
                    : string.Format("{0} ({1})", reply.Text, reply.Code);
            }

            for (Exception? current = ex; current != null; current = current.InnerException)
            {
                if (current is SocketException || current is TimeoutException)
                    return "서버에 연결할 수 없습니다 — " + current.Message;
            }

            return ex.GetBaseException().Message;
        }

        /// <summary>머리글에 쓰는 접속 대상. 기본 포트(21)는 적지 않는다.</summary>
        internal static string DescribeConnection(string host, int port, string user)
        {
            string target = port == SettingsData.DefaultFtpPort ? host : string.Format("{0}:{1}", host, port);

            return user.Length == 0 ? target : user + "@" + target;
        }

        /// <summary>서버 폴더 경로와 이름을 슬래시가 겹치지 않게 잇는다.</summary>
        internal static string CombineRemote(string folder, string name)
        {
            return folder.TrimEnd('/') + "/" + name;
        }

        /// <summary>서버 경로의 상위 폴더. 루트면 null.</summary>
        internal static string? ParentOf(string path)
        {
            string trimmed = path.TrimEnd('/');

            if (trimmed.Length == 0)
                return null;

            int slash = trimmed.LastIndexOf('/');

            if (slash < 0)
                return null;

            return slash == 0 ? "/" : trimmed.Substring(0, slash);
        }
    }
}
