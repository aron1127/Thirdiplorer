using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using Thirdiplorer.Services.Media;
using Thirdiplorer.ViewModels.Preview;

namespace Thirdiplorer.Views.Preview
{
    /// <summary>
    /// 그림을 보여준다. 작업 영역보다 크면 비율을 지켜 줄이고, ←/→로 같은 목록의 앞뒤 그림으로 넘어간다.
    /// 무엇을 보일지는 <see cref="ImagePreviewViewModel"/>이 정하고, 창은 그림 크기에 맞춰 자기 크기만 바꾼다.
    /// </summary>
    public partial class ImageViewerView : PreviewWindowBase
    {
        /// <summary>그림 둘레 여백(닫기 버튼 · 테두리). XAML의 Image Margin과 같은 값이다.</summary>
        private const double HorizontalChrome = 75;
        private const double VerticalChrome = 50;

        /// <summary>아주 작은 그림(아이콘 등)에서도 아래의 설명이 읽히도록 두는 최소 너비.</summary>
        private const double MinimumWidth = 240;

        /// <summary>창이 작업 영역에서 차지할 수 있는 최대 비율.</summary>
        private const double WorkAreaShare = 0.9;

        private readonly ImagePreviewViewModel _viewModel;

        public ImageViewerView(ImagePreviewViewModel viewModel)
        {
            InitializeComponent();

            _viewModel = viewModel;
            DataContext = viewModel;
            viewModel.PropertyChanged += OnViewModelPropertyChanged;

            FitToImage();
        }

        /// <summary>
        /// 그림을 그릴 수 있는 최대 크기(장치 독립 픽셀). 그림을 읽는 쪽이 이보다 크게 디코딩하지 않도록 미리 묻는다.
        /// </summary>
        public static Size MaxImageSize
        {
            get
            {
                Rect workArea = SystemParameters.WorkArea;

                return new Size(
                    Math.Max(1, workArea.Width * WorkAreaShare - HorizontalChrome),
                    Math.Max(1, workArea.Height * WorkAreaShare - VerticalChrome));
            }
        }

        /// <summary>←/→로 앞뒤 그림. Space · Esc(닫기)는 기반 창이 받는다.</summary>
        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);

            if (e.Handled)
                return;

            if (e.Key == Key.Right)
            {
                e.Handled = true;
                _ = _viewModel.ShowNextAsync();
            }
            else if (e.Key == Key.Left)
            {
                e.Handled = true;
                _ = _viewModel.ShowPreviousAsync();
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            // 읽는 중이던 그림이 창이 닫힌 뒤에 도착할 수 있다.
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

            base.OnClosed(e);
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ImagePreviewViewModel.Image))
                FitToImage();
        }

        /// <summary>
        /// 창을 지금 그림의 크기에 맞춘다. 그림을 읽지 못했으면(null) 크기를 그대로 둔다.
        /// 그림은 창에 맞춰 늘어나므로(Stretch=Uniform) 덜 디코딩한 그림도 원래 크기대로 보인다.
        /// </summary>
        private void FitToImage()
        {
            LoadedImage? image = _viewModel.Image;

            if (image == null || image.Width <= 0 || image.Height <= 0)
                return;

            Size max = MaxImageSize;
            double scale = Math.Min(1.0, Math.Min(max.Width / image.Width, max.Height / image.Height));

            // 너비만 아래로 막는다. 높이까지 막으면 작은 그림이 두 방향으로 늘어나 흐려진다.
            double width = Math.Max(MinimumWidth, image.Width * scale + HorizontalChrome);
            double height = image.Height * scale + VerticalChrome;

            // 넘겨 보는 중이면 창의 가운데를 지킨다. 처음 뜨기 전에는 위치가 아직 없어(가운데 맞춤은 Show가 한다) 건드리지 않는다.
            if (IsLoaded)
            {
                Left += (ActualWidth - width) / 2;
                Top += (ActualHeight - height) / 2;
            }

            Width = width;
            Height = height;
        }
    }
}
