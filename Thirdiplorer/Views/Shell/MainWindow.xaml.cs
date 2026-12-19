using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Thirdiplorer.Common;
using Thirdiplorer.Controls;
using Thirdiplorer.ViewModels;

namespace Thirdiplorer.Views.Shell
{
    /// <summary>
    /// 본 창. 일은 모두 <see cref="MainViewModel"/>이 하고, 여기에는 바인딩으로 표현할 수 없는 것만 남는다 —
    /// 커스텀 창 크롬(이동·리사이즈·최소/최대/닫기), 입력칸 초점을 옮기는 단축키, 작업 중 닫기 확인,
    /// TabBar 놓기(<c>MainWindow.DragDrop.cs</c>). 트리와 파일 목록의 화면 조작은 각자의 View(<c>Views/Explorer/</c>)가 맡는다.
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private readonly WindowResizer _resizer;

        /// <summary>작업을 멈추기로 하고 닫기를 미뤄 둔 상태인지. 작업이 끝나면 다시 닫는다.</summary>
        private bool _closeWhenIdle;

        public MainWindow(MainViewModel viewModel)
        {
            InitializeComponent();

            _viewModel = viewModel;
            DataContext = viewModel;

            ApplyLayout();

            _resizer = new WindowResizer(this) { Margin = 12 };
            _ = new WorkAreaMaximizer(this);
        }

        // ================= 창 배치 기억 =================

        /// <summary>
        /// 지난번에 쓰던 자리 · 크기 · 최대화 상태 · 트리 폭으로 띄운다. 저장한 적이 없으면 화면 가운데 기본 크기다.
        ///
        /// 작업 영역이 창의 최소 크기보다 작으면 최소 크기를 거기에 맞춘다. 화면 배율이 높은 노트북(FHD · 150%면
        /// 작업 영역이 1280×680쯤이다)에서 XAML의 최소 크기 그대로면 창 아래쪽이 작업 표시줄 뒤로 넘어간다.
        /// </summary>
        private void ApplyLayout()
        {
            WindowLayoutViewModel layout = _viewModel.Layout;
            Rect workArea = SystemParameters.WorkArea;

            // 최소 크기를 먼저 낮춰야 그보다 작은 크기를 줄 수 있다.
            MinWidth = Math.Min(MinWidth, workArea.Width);
            MinHeight = Math.Min(MinHeight, workArea.Height);

            if (layout.Bounds == null)
            {
                Width = Math.Min(Width, workArea.Width);
                Height = Math.Min(Height, workArea.Height);
            }
            else
            {
                // 모니터를 떼거나 해상도를 낮춘 뒤에도 화면 안에 뜨도록 모든 모니터를 아우르는 영역에 맞춘다.
                Rect screen = new Rect(
                    SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);

                Rect bounds = WindowLayoutViewModel.FitToScreen(layout.Bounds.Value, screen, new Size(MinWidth, MinHeight));

                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = bounds.Left;
                Top = bounds.Top;
                Width = bounds.Width;
                Height = bounds.Height;
            }

            if (layout.IsMaximized)
                WindowState = WindowState.Maximized;

            if (layout.TreeWidth.HasValue)
                SidePanelColumn.Width = new GridLength(Math.Clamp(layout.TreeWidth.Value, SidePanelColumn.MinWidth, SidePanelColumn.MaxWidth));
        }

        /// <summary>닫히기 직전의 배치를 적어 둔다. 설정 파일에는 앱이 끝날 때 함께 저장된다.</summary>
        private void CaptureLayout()
        {
            WindowLayoutViewModel layout = _viewModel.Layout;

            // 최대화 · 최소화돼 있으면 Left · Width는 그 상태의 값이다. "보통 크기일 때의 자리"는 RestoreBounds에 있다.
            Rect bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;

            if (!bounds.IsEmpty && double.IsFinite(bounds.Left) && double.IsFinite(bounds.Top))
                layout.Bounds = bounds;

            // 최소화한 채 닫았으면 그 전의 최대화 여부를 알 수 없으므로 그대로 둔다.
            if (WindowState != WindowState.Minimized)
                layout.IsMaximized = WindowState == WindowState.Maximized;

            layout.TreeWidth = SidePanelColumn.ActualWidth;
        }

        // ================= 단축키 · 닫기 =================

        /// <summary>마우스 옆 버튼(뒤로 · 앞으로). 웹 브라우저 · Windows 탐색기와 같다. 목록이 보이는 화면에서만 받는다.</summary>
        private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_viewModel.IsFileScreen)
                return;

            ICommand? command = e.ChangedButton == MouseButton.XButton1 ? _viewModel.Commands.GoBackCommand
                : e.ChangedButton == MouseButton.XButton2 ? _viewModel.Commands.GoForwardCommand
                : null;

            if (command == null)
                return;

            e.Handled = true;

            if (command.CanExecute(null))
                command.Execute(null);
        }

        /// <summary>
        /// Manager 화면에서는 F5 · Alt+←/→/↑를 먹는다. 뒤로/앞으로 버튼은 흐리게 막혀 있는데 키로는
        /// 보이지 않는 목록이 움직이기 때문이다. 창의 KeyBinding은 버블링 KeyDown에서 돌므로 터널링인 여기서 먼저 막는다.
        /// </summary>
        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_viewModel.IsFileScreen)
                return;

            bool alt = Keyboard.Modifiers == ModifierKeys.Alt;
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;

            if (key == Key.F5 || (alt && (key == Key.Left || key == Key.Right || key == Key.Up)))
                e.Handled = true;
        }

        /// <summary>
        /// Ctrl+F(검색란) · Ctrl+L(경로란) · Ctrl+V(대기 목록 붙여넣기).
        /// 입력칸에 초점이 있으면 건드리지 않는다 — 특히 Ctrl+V는 클립보드에 글자가 없을 때 입력칸이 처리하지 않고
        /// 창까지 올라오므로, KeyBinding으로 두면 경로를 붙여넣으려다 파일이 복사된다.
        /// Ctrl+V는 목록이 보이는 화면에서만 받는다(Manager 화면에서는 어디에 붙는지 보이지 않는다).
        /// </summary>
        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.Control)
                return;

            if (e.Key == Key.F || e.Key == Key.L)
            {
                e.Handled = true;

                // Manager 화면에서는 검색칸 · 경로란이 막혀 있어 초점을 받지 못한다. 목록이 보이는 화면으로 먼저 옮긴다.
                if (!_viewModel.IsFileScreen)
                    _viewModel.ShowExplorerCommand.Execute(null);

                FocusAndSelectAll(e.Key == Key.F ? SearchBox : PathBox);
            }
            else if (e.Key == Key.V && _viewModel.IsFileScreen && !(Keyboard.FocusedElement is TextBoxBase))
            {
                e.Handled = true;
                _viewModel.Commands.PasteCommand.Execute(null);
            }
        }

        private static void FocusAndSelectAll(TextBoxBase box)
        {
            box.Focus();
            box.SelectAll();
        }

        /// <summary>
        /// 복사·이동 · FTP 조작 중에 닫으려 하면 묻는다. 멈추기로 하면 취소를 걸고 닫기를 미뤘다가 작업이 끝나면 닫는다 —
        /// 그대로 닫으면 쓰던 파일(로컬 · 서버)이 중간에서 끊긴다.
        /// </summary>
        private void OnWindowClosing(object? sender, CancelEventArgs e)
        {
            e.Cancel = !CanCloseNow();

            if (!e.Cancel)
                CaptureLayout();
        }

        /// <summary>지금 닫아도 되는지. 작업 중이면 묻고, 멈추기로 했으면 끝난 뒤에 다시 닫도록 걸어 둔다.</summary>
        private bool CanCloseNow()
        {
            if (_closeWhenIdle)
                return !_viewModel.IsBusy;

            switch (_viewModel.ConfirmExit())
            {
                case ExitDecision.Stay:
                    return false;

                case ExitDecision.CloseWhenIdle:
                    _closeWhenIdle = true;

                    // 확인창을 보는 사이에 작업이 끝났으면 기다릴 알림이 다시 오지 않는다. 그때는 바로 닫는다.
                    if (_viewModel.IsBusy)
                    {
                        _viewModel.PropertyChanged += OnViewModelChangedWhileClosing;
                    }
                    else
                    {
                        CloseLater();
                    }

                    return false;

                default:
                    return true;
            }
        }

        private void OnViewModelChangedWhileClosing(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(MainViewModel.IsBusy) || _viewModel.IsBusy)
                return;

            _viewModel.PropertyChanged -= OnViewModelChangedWhileClosing;
            CloseLater();
        }

        /// <summary>Closing 처리 도중에는 다시 Close할 수 없으므로 한 박자 뒤에 닫는다.</summary>
        private void CloseLater()
        {
            Dispatcher.BeginInvoke(new Action(Close));
        }

        // ================= 창 크롬 =================

        private void OnWindowPreviewMouseMove(object sender, MouseEventArgs e)
        {
            _resizer.MouseMove(e.GetPosition(this), ActualWidth, ActualHeight);
        }

        private void OnWindowPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _resizer.BeginResize();
        }

        private void OnTitleBarMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount > 1)
            {
                ToggleMaximized();

                return;
            }

            try
            {
                DragMove();
            }
            catch (InvalidOperationException ex)
            {
                // 누른 직후 버튼을 떼면 DragMove가 거부된다. 창을 못 옮긴 것뿐이다.
                AppLog.Trace(ex);
            }
        }

        private void OnMinimizeClick(object sender, MouseButtonEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void OnMaximizeClick(object sender, MouseButtonEventArgs e)
        {
            ToggleMaximized();
        }

        private void OnCloseClick(object sender, MouseButtonEventArgs e)
        {
            Close();
        }

        private void ToggleMaximized()
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        /// <summary>스플리터로 트리 폭을 바꾸면 위쪽 머리(로고 · 화면 전환 버튼) 칸의 폭도 따라간다.</summary>
        private void OnTreeSizeChanged(object sender, SizeChangedEventArgs e)
        {
            // 트리 패널의 오른쪽 테두리 1px를 포함한 폭이 들어온다.
            if (e.WidthChanged)
                TreePanelColumn.Width = new GridLength(Math.Max(TreePanelColumn.MinWidth, e.NewSize.Width - 25));
        }
    }
}
