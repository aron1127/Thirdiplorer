using System;
using System.IO;
using System.Windows;
using System.Windows.Resources;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Views.Shell
{
    /// <summary>
    /// 알림 영역(트레이) 아이콘. 두 번 누르면 시스템 정보 창이 뜬다.
    /// 해제하지 않고 끝나면 트레이에 아이콘 껍데기가 남으므로 앱이 끝날 때 DI 컨테이너가 <see cref="Dispose"/>를 부른다.
    /// </summary>
    public sealed class TrayIcon : IDisposable
    {
        private readonly System.Windows.Forms.NotifyIcon _notifyIcon = new System.Windows.Forms.NotifyIcon();

        /// <summary>NotifyIcon은 대입된 Icon을 계속 참조하므로 끝날 때까지 붙잡아 두었다가 함께 해제한다.</summary>
        private System.Drawing.Icon? _image;

        private readonly IPreviewService _preview;
        private readonly IDialogService _dialogs;

        public TrayIcon(IPreviewService preview, IDialogService dialogs)
        {
            _preview = preview;
            _dialogs = dialogs;

            _notifyIcon.Text = "Thirdiplorer";
            _notifyIcon.MouseDoubleClick += OnMouseDoubleClick;
        }

        public void Show()
        {
            if (_image == null)
                _image = LoadImage();

            _notifyIcon.Icon = _image;
            _notifyIcon.Visible = true;
        }

        public void Dispose()
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();

            if (_image != null)
                _image.Dispose();
        }

        /// <summary>
        /// 시스템 정보 창을 띄운다. WinForms 이벤트라 여기서 빠져나간 예외는 WPF 전역 처리기가 아니라
        /// WinForms 기본 오류 창(세부 정보 · 계속/끝내기)으로 간다 — 그 전에 잡아 기록하고 알린다.
        /// </summary>
        private void OnMouseDoubleClick(object? sender, System.Windows.Forms.MouseEventArgs e)
        {
            try
            {
                _preview.ShowSystemInfo();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex);
                _dialogs.ShowMessage("시스템 정보를 열지 못했습니다.\n" + ex.Message);
            }
        }

        /// <summary>리소스에서 아이콘을 읽는다. 없으면 그림 없이 둔다(앱은 계속 뜬다).</summary>
        private static System.Drawing.Icon? LoadImage()
        {
            try
            {
                StreamResourceInfo? resource = Application.GetResourceStream(new Uri("Assets/TrayIcon.ico", UriKind.Relative));

                if (resource == null)
                    return null;

                using (Stream stream = resource.Stream)
                {
                    return new System.Drawing.Icon(stream);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException)
            {
                // 리소스를 찾지 못하면 IOException이 난다.
                AppLog.Warn(ex);

                return null;
            }
        }
    }
}
