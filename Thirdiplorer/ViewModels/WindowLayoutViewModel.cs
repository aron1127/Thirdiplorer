using System;
using System.Collections.Generic;
using System.Windows;
using Thirdiplorer.Services.Settings;

namespace Thirdiplorer.ViewModels
{
    /// <summary>
    /// 창의 배치(위치 · 크기 · 최대화 · 트리 폭 · 목록 열 너비). 화면에 묶이는 값이라 본 창과 파일 목록이 직접 읽고 쓰고,
    /// 여기서는 그것을 들고 있다가 설정 파일에 싣고 내리기만 한다. 다음에 켰을 때 쓰던 모습 그대로 뜨게 한다.
    /// </summary>
    public sealed class WindowLayoutViewModel : ISettingsParticipant
    {
        /// <summary>최대화하지 않았을 때의 창 위치와 크기. 저장한 적이 없으면 null(화면 가운데 기본 크기).</summary>
        public Rect? Bounds { get; set; }

        public bool IsMaximized { get; set; }

        /// <summary>왼쪽 트리 패널의 폭. 저장한 적이 없으면 null.</summary>
        public double? TreeWidth { get; set; }

        /// <summary>파일 목록 열의 너비(Name · Date Modified · Type · Size 순). 저장한 적이 없으면 비어 있다.</summary>
        public List<double> ColumnWidths { get; } = new List<double>();

        public void Restore(SettingsData data)
        {
            Bounds = data.WindowLeft.HasValue && data.WindowTop.HasValue && data.WindowWidth.HasValue && data.WindowHeight.HasValue
                ? new Rect(data.WindowLeft.Value, data.WindowTop.Value, data.WindowWidth.Value, data.WindowHeight.Value)
                : (Rect?)null;

            IsMaximized = data.WindowMaximized;
            TreeWidth = data.TreeWidth;

            ColumnWidths.Clear();
            ColumnWidths.AddRange(data.ColumnWidths);
        }

        public void Capture(SettingsData data)
        {
            data.WindowLeft = Bounds?.Left;
            data.WindowTop = Bounds?.Top;
            data.WindowWidth = Bounds?.Width;
            data.WindowHeight = Bounds?.Height;
            data.WindowMaximized = IsMaximized;
            data.TreeWidth = TreeWidth;

            data.ColumnWidths.Clear();
            data.ColumnWidths.AddRange(ColumnWidths);
        }

        /// <summary>
        /// 저장해 둔 창 자리를 지금 화면에 맞춘다. 모니터를 떼거나 해상도를 낮춘 뒤에 켜도 창이 화면 밖에 뜨지 않게 한다 —
        /// 크기는 화면과 최소 크기 사이로 줄이고, 위치는 창 전체가 화면 안에 들어오도록 옮긴다.
        /// </summary>
        /// <param name="bounds">저장해 둔 위치와 크기.</param>
        /// <param name="screen">창을 둘 수 있는 영역(모든 모니터를 아우르는 가상 화면).</param>
        /// <param name="minimum">창의 최소 크기. 화면이 그보다 작으면 화면 크기가 우선한다.</param>
        internal static Rect FitToScreen(Rect bounds, Rect screen, Size minimum)
        {
            double width = Math.Min(Math.Max(bounds.Width, minimum.Width), screen.Width);
            double height = Math.Min(Math.Max(bounds.Height, minimum.Height), screen.Height);
            double left = Math.Min(Math.Max(bounds.Left, screen.Left), screen.Right - width);
            double top = Math.Min(Math.Max(bounds.Top, screen.Top), screen.Bottom - height);

            return new Rect(left, top, width, height);
        }
    }
}
