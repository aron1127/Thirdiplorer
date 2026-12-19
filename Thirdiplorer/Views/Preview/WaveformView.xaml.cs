using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Thirdiplorer.Views.Preview
{
    /// <summary>
    /// 채널 하나의 파형과 재생 위치선을 그린다. 파형을 누르면 그 위치를 <see cref="PositionChanged"/>로 알린다.
    ///
    /// <see cref="ChannelData"/>는 최대값 구간 뒤에 최소값 구간이 이어 붙은 배열이다
    /// (<c>WaveformData</c>가 만든다). 앞 절반으로 윗선을, 뒤 절반으로 아랫선을 그린다.
    /// </summary>
    public partial class WaveformView : UserControl
    {
        /// <summary>파형 값의 최대 크기. <c>WaveformData</c>가 값을 ±1.5로 자른다.</summary>
        private const double MaxValue = 1.5;

        public static readonly DependencyProperty ChannelDataProperty =
            DependencyProperty.Register(nameof(ChannelData), typeof(IReadOnlyList<float>), typeof(WaveformView),
                new PropertyMetadata(null, (d, e) => ((WaveformView)d).RedrawWaveform()));

        public static readonly DependencyProperty PositionProperty =
            DependencyProperty.Register(nameof(Position), typeof(double), typeof(WaveformView),
                new PropertyMetadata(0.0, (d, e) => ((WaveformView)d).UpdatePosition((double)e.NewValue)));

        private LineGeometry? _centerLine;
        private LineGeometry? _positionLine;

        public WaveformView()
        {
            InitializeComponent();
        }

        public event EventHandler<PositionChangedEventArgs>? PositionChanged;

        public IReadOnlyList<float>? ChannelData
        {
            get { return (IReadOnlyList<float>?)GetValue(ChannelDataProperty); }
            set { SetValue(ChannelDataProperty, value); }
        }

        /// <summary>재생 위치. 0~1.</summary>
        public double Position
        {
            get { return (double)GetValue(PositionProperty); }
            set { SetValue(PositionProperty, value); }
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);

            RedrawWaveform();
        }

        private void RedrawWaveform()
        {
            PART_Canvas.Children.Clear();
            _centerLine = null;
            _positionLine = null;

            IReadOnlyList<float>? data = ChannelData;
            int half = data != null ? data.Count / 2 : 0;
            double width = PART_Canvas.RenderSize.Width;

            // 데이터가 없거나 아직 배치 전이면 그릴 것이 없다.
            if (data == null || half == 0 || width <= 0)
                return;

            double centerY = PART_Canvas.RenderSize.Height / 2d;
            double step = width / half;
            double x = 0;

            List<Point> points = new List<Point>();
            points.Add(new Point(0, centerY));

            for (int i = 0; i < half * 2; i++)
            {
                // 뒤 절반(최소값)은 다시 왼쪽에서 시작한다.
                if (i == half)
                {
                    points.Add(new Point(x, centerY));
                    points.Add(new Point(0, centerY));
                }

                x = step * (i % half);
                points.Add(new Point(x, centerY + (data[i] / MaxValue) * centerY));
            }

            points.Add(new Point(x, centerY));
            points.Add(new Point(0, centerY));

            PathFigure figure = new PathFigure();
            figure.Segments.Add(new PolyLineSegment(points, false));

            PathGeometry geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            geometry.FillRule = FillRule.Nonzero;

            PART_Path.Data = geometry;
            PART_Path.StrokeThickness = step;

            _centerLine = new LineGeometry(new Point(0, centerY), new Point(x, centerY));
            _positionLine = new LineGeometry();

            PART_Canvas.CacheMode = new BitmapCache(1.0);
            PART_Canvas.Children.Add(PART_Path);
            PART_Canvas.Children.Add(new Path { Data = _centerLine, Stroke = Brushes.White, StrokeThickness = 1 });
            PART_Canvas.Children.Add(new Path { Data = _positionLine, Stroke = Brushes.Red, StrokeThickness = 1 });

            UpdatePosition(Position);
        }

        private void UpdatePosition(double percentage)
        {
            if (_centerLine == null || _positionLine == null)
                return;

            double x = _centerLine.StartPoint.X + percentage * (_centerLine.EndPoint.X - _centerLine.StartPoint.X);

            _positionLine.StartPoint = new Point(x, 0);
            _positionLine.EndPoint = new Point(x, PART_Canvas.RenderSize.Height);
        }

        private void OnCanvasMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            double width = PART_Canvas.RenderSize.Width;

            if (width <= 0)
                return;

            EventHandler<PositionChangedEventArgs>? handler = PositionChanged;

            if (handler != null)
                handler(this, new PositionChangedEventArgs(e.GetPosition(PART_Canvas).X / width));
        }
    }

    public sealed class PositionChangedEventArgs : EventArgs
    {
        public PositionChangedEventArgs(double percentage)
        {
            Percentage = percentage;
        }

        /// <summary>누른 위치. 0~1.</summary>
        public double Percentage { get; }
    }
}
