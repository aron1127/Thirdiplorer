using System;
using System.ComponentModel;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.ViewModels.Preview;

namespace Thirdiplorer.Views.Preview
{
    /// <summary>
    /// 소리 파일 재생 창. 재생과 파형은 <see cref="AudioPlayerViewModel"/>이 맡고,
    /// 이 창은 수명(닫힐 때 자원 해제 · 실패하면 안내하고 닫기)만 맡는다.
    /// </summary>
    public partial class AudioPlayerView : PreviewWindowBase
    {
        private readonly AudioPlayerViewModel _viewModel;
        private readonly IDialogService _dialogs;

        public AudioPlayerView(AudioPlayerViewModel viewModel, IDialogService dialogs)
        {
            InitializeComponent();

            _viewModel = viewModel;
            _dialogs = dialogs;
            DataContext = viewModel;

            _viewModel.Failed += OnFailed;
        }

        /// <summary>
        /// 재생하지 못했다고 알리고 창을 닫는다. 코덱을 열지 못하는 파일은 창을 보이기 전에 실패할 수 있어,
        /// 그 자리에서 닫으면 뒤이은 <c>Show()</c>가 예외를 던진다 — 지금 처리 중인 일이 끝난 뒤로 미룬다.
        /// </summary>
        private void OnFailed(object? sender, EventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                Close();
                _dialogs.ShowMessage("소리 파일을 재생할 수 없습니다.");
            });
        }

        private void OnWaveformPositionChanged(object sender, PositionChangedEventArgs e)
        {
            _viewModel.Seek(e.Percentage);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            _viewModel.Failed -= OnFailed;
            _viewModel.Dispose();

            base.OnClosing(e);
        }
    }
}
