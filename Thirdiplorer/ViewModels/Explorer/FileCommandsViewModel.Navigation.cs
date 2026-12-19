using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.ViewModels.Explorer
{
    /// <summary>이동 — 뒤로 · 앞으로 · 위로 · 새로 고침.</summary>
    public sealed partial class FileCommandsViewModel
    {
        /// <summary>뒤로 갈 곳이 있는지. 없으면 명령이 막혀 뒤로 버튼이 흐리게 그려진다.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(GoBackCommand))]
        private bool _canGoBack;

        /// <summary>앞으로 갈 곳이 있는지.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(GoForwardCommand))]
        private bool _canGoForward;

        /// <summary>상위 폴더가 있는지. 드라이브 루트이거나 아직 연 폴더가 없으면 없다.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(GoUpCommand))]
        private bool _canGoUp;

        private void OnNavigated(object? sender, NavigatedEventArgs e)
        {
            CanGoBack = _navigation.CanGoBack;
            CanGoForward = _navigation.CanGoForward;
            CanGoUp = e.Directory.Parent != null;
        }

        [RelayCommand]
        private void Refresh()
        {
            _navigation.Refresh();
        }

        [RelayCommand(CanExecute = nameof(CanGoBack))]
        private void GoBack()
        {
            _navigation.Back();
        }

        [RelayCommand(CanExecute = nameof(CanGoForward))]
        private void GoForward()
        {
            _navigation.Forward();
        }

        [RelayCommand(CanExecute = nameof(CanGoUp))]
        private void GoUp()
        {
            _navigation.GoUp();
        }
    }
}
