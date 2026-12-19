using Microsoft.Extensions.DependencyInjection;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.FileSystem;
using Thirdiplorer.Services.Ftp;
using Thirdiplorer.Services.Navigation;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.Services.Shell;
using Thirdiplorer.ViewModels;
using Thirdiplorer.ViewModels.Explorer;
using Thirdiplorer.ViewModels.Manager;
using Thirdiplorer.ViewModels.Sharing;
using Thirdiplorer.Views.Shell;

namespace Thirdiplorer.Infrastructure
{
    /// <summary>
    /// 컴포지션 루트. 앱 전체에서 객체를 조립하는 유일한 자리다.
    /// 창이 하나뿐이라 모두 싱글턴이고, 앱이 끝날 때 컨테이너가 IDisposable(FTP 연결 · 트레이 아이콘)을 해제한다.
    /// </summary>
    public static class ServiceRegistration
    {
        public static ServiceProvider Build()
        {
            ServiceCollection services = new ServiceCollection();

            // 설정과 서비스
            services.AddSingleton<AppSettings>();
            services.AddSingleton<ISettingsStore>(_ => new JsonSettingsStore(JsonSettingsStore.DefaultPath));
            services.AddSingleton<IDialogService, DialogService>();
            services.AddSingleton<IClipboardService, ClipboardService>();
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<IDirectoryListingService, DirectoryListingService>();
            services.AddSingleton<IDirectoryTreeService, DirectoryTreeService>();
            services.AddSingleton<IDriveMonitor, DriveMonitor>();
            services.AddSingleton<IDirectoryWatcher, DirectoryWatcher>();
            services.AddSingleton<IFileSearchService, FileSearchService>();
            services.AddSingleton<IFileIconService, FileIconService>();
            services.AddSingleton<IFileOperationService, FileOperationService>();
            services.AddSingleton<IShortcutService, ShortcutService>();
            services.AddSingleton<IPreviewService, PreviewService>();
            services.AddSingleton<IFtpService, FtpService>();

            // ViewModel
            services.AddSingleton<StatusViewModel>();
            services.AddSingleton<WindowLayoutViewModel>();
            services.AddSingleton<FileListViewModel>();
            services.AddSingleton<FileCommandsViewModel>();
            services.AddSingleton<PathBarViewModel>();
            services.AddSingleton<DirectoryTreeViewModel>();
            services.AddSingleton<FavoriteTabsViewModel>();
            services.AddSingleton<SharingViewModel>();
            services.AddSingleton<ManagerToolsViewModel>();
            services.AddSingleton<ThemeToolViewModel>();
            services.AddSingleton<ExtensionFilterViewModel>();
            services.AddSingleton<MainViewModel>();

            // View
            services.AddSingleton<MainWindow>();
            services.AddSingleton<TrayIcon>();

            return services.BuildServiceProvider();
        }
    }
}
