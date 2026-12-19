using System;
using System.ComponentModel;
using System.Windows;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Views.Preview
{
    /// <summary>
    /// 트레이 아이콘을 두 번 눌렀을 때 뜨는 시스템 정보 창.
    /// 본 창이 최소화돼 있어도 떠야 하므로 Owner 없이 작업 영역 오른쪽 아래에 붙인다.
    /// </summary>
    public partial class SystemInfoView : PreviewWindowBase
    {
        private readonly string _systemDrive;
        private readonly IDialogService _dialogs;

        public SystemInfoView(int driveCount, string systemDrive, long totalBytes, long freeBytes, bool networkAvailable, IDialogService dialogs)
        {
            // Owner가 없으므로 CenterOwner 대신 위치를 직접 정한다.
            WindowStartupLocation = WindowStartupLocation.Manual;

            InitializeComponent();

            _systemDrive = systemDrive;
            _dialogs = dialogs;

            DriveCountText.Text = "Number of Drives : " + driveCount;
            SystemDriveSizeText.Text = "System Drive Size : " + FileSizeFormatter.Format(totalBytes);
            FreeSpaceText.Text = "Free Space : " + FileSizeFormatter.Format(freeBytes);
            NetworkText.Text = "Network Connected : " + (networkAvailable ? "Yes" : "No");

            // 작업 표시줄이 왼쪽·위에 있어도 맞도록 작업 영역의 오른쪽·아래 좌표를 쓴다.
            Rect workArea = SystemParameters.WorkArea;
            Left = workArea.Right - Width;
            Top = workArea.Bottom - Height;
        }

        private void OnOpenSystemDriveClick(object sender, RoutedEventArgs e)
        {
            try
            {
                ShellExecutor.Open(_systemDrive);
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException)
            {
                AppLog.Warn(ex);
                _dialogs.ShowMessage("드라이브를 열지 못했습니다.");
            }
        }
    }
}
