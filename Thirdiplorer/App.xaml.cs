using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Thirdiplorer.Common;
using Thirdiplorer.Infrastructure;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.ViewModels;
using Thirdiplorer.Views.Shell;

namespace Thirdiplorer
{
    /// <summary>
    /// 앱의 시작과 끝. 서비스를 조립하고 저장된 설정을 되돌린 뒤 본 창과 트레이 아이콘을 띄우며,
    /// 끝날 때 설정을 저장한다. 전역 예외 처리기도 여기서 건다.
    /// StartupUri를 쓰지 않는 이유는 그 경로로 만든 창에는 아무것도 주입할 수 없기 때문이다.
    /// </summary>
    public partial class App : Application
    {
        private ServiceProvider? _services;

        /// <summary>오류 안내창이 떠 있는지. 그동안 또 난 예외는 기록만 한다 — 같은 오류가 되풀이되면 창이 끝없이 쌓인다.</summary>
        private bool _reportingError;

        /// <summary>저장된 설정을 되돌렸는지. 되돌리기 전에 시작이 실패했으면 끝날 때 저장하지 않는다.</summary>
        private bool _settingsRestored;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 조립 중에 난 예외도 남도록 맨 먼저 켠다.
            AppLog.Start(AppLog.DefaultDirectory);

            DispatcherUnhandledException += OnDispatcherUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
            AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;

            // 여기서 난 예외를 전역 처리기에 맡기면 안 된다 — 처리기는 앱을 살려 두는데, 본 창이 없으니
            // OnMainWindowClose로도 끝나지 않아 보이지 않는 프로세스만 남는다. 알리고 끝낸다.
            try
            {
                _services = ServiceRegistration.Build();

                MainViewModel main = _services.GetRequiredService<MainViewModel>();
                main.RestoreSettings();
                _settingsRestored = true;

                MainWindow window = _services.GetRequiredService<MainWindow>();
                MainWindow = window;
                window.Show();

                // 마지막으로 보던 폴더를 연다. 폴더가 있는지 확인하는 동안 창이 멈추지 않도록 기다리지 않는다(예외는 안에서 잡는다).
                _ = main.OpenStartDirectoryAsync();

                _services.GetRequiredService<TrayIcon>().Show();
            }
            catch (Exception ex)
            {
                AppLog.Error(ex);

                // 서비스 조립 전에 실패했을 수 있으므로 DialogService 대신 기본 안내창을 쓴다.
                MessageBox.Show(DescribeStartupFailure(ex), "Thirdiplorer", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(1);
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_services != null)
            {
                // 설정을 되돌리기 전에 시작이 실패했으면 저장하지 않는다. 저장하면 기본값이 사용자의 설정 파일을 덮어쓴다.
                if (_settingsRestored)
                    _services.GetRequiredService<MainViewModel>().SaveSettings();

                // FTP 연결과 트레이 아이콘을 해제한다.
                _services.Dispose();
            }

            base.OnExit(e);
        }

        /// <summary>UI 스레드에서 처리되지 않은 예외. 알리고 앱은 살려 둔다 — 작업 중이던 내용을 잃지 않게 한다.</summary>
        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            AppLog.Error(e.Exception);
            e.Handled = true;

            IDialogService? dialogs = _services != null ? _services.GetService<IDialogService>() : null;

            if (dialogs == null || _reportingError)
                return;

            _reportingError = true;

            try
            {
                dialogs.ShowMessage(DescribeUnhandled(e.Exception));
            }
            catch (Exception ex)
            {
                // 안내창조차 띄우지 못했다. 여기서 다시 던지면 앱이 죽으므로 기록만 한다.
                AppLog.Error(ex);
            }
            finally
            {
                _reportingError = false;
            }
        }

        /// <summary>아무도 await하지 않은 Task의 예외. 기록만 한다(관측하지 않으면 GC 시점에 다시 올라온다).</summary>
        private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            AppLog.Error(e.Exception);
            e.SetObserved();
        }

        /// <summary>
        /// UI 스레드 밖에서 난 예외. 프로세스 종료를 막을 수 없으므로 기록만 한다 —
        /// 파일에 곧바로 쓰므로 앱이 꺼진 뒤에도 원인이 남는다.
        /// </summary>
        private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception exception)
            {
                AppLog.Error(exception);
            }
            else
            {
                AppLog.Error(Convert.ToString(e.ExceptionObject) ?? "알 수 없는 오류");
            }
        }

        /// <summary>안내창 문구. 로그를 남기고 있으면 어디서 볼 수 있는지 함께 적는다.</summary>
        private static string DescribeUnhandled(Exception exception)
        {
            return WithLogLocation("처리하지 못한 오류가 발생했습니다.\n" + exception.Message);
        }

        private static string DescribeStartupFailure(Exception exception)
        {
            return WithLogLocation("Thirdiplorer를 시작하지 못했습니다.\n" + exception.Message);
        }

        private static string WithLogLocation(string message)
        {
            string? logDirectory = AppLog.Directory;

            return logDirectory == null
                ? message
                : message + "\n\n자세한 내용은 아래 폴더의 로그에 남겼습니다.\n" + logDirectory;
        }
    }
}
