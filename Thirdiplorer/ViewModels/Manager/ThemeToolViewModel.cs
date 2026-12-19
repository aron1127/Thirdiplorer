using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Services.Settings;

namespace Thirdiplorer.ViewModels.Manager
{
    /// <summary>
    /// 창 배경색 · 투명도(견본 8개 + R · G · B · 투명도 슬라이더 + 색 코드 입력칸).
    /// 창의 배경 브러시 두 개(바깥 테두리 · 본문)가 <see cref="BackgroundColor"/>와 <see cref="BackgroundOpacity"/>에 묶여 있고,
    /// 창 바탕 위에 바로 놓인 글자(제목 · 표시줄)는 <see cref="TextOnBackgroundBrush"/>에 묶여 밝은 배경에서도 읽힌다.
    /// </summary>
    public sealed partial class ThemeToolViewModel : ObservableObject, ISettingsParticipant
    {
        private static readonly Color DefaultBackgroundColor =
            Color.FromRgb(ThemeDefaults.BackgroundRed, ThemeDefaults.BackgroundGreen, ThemeDefaults.BackgroundBlue);

        // Resources/Colors.xaml의 TextLight · TextDark와 같은 색이다.
        private static readonly Brush LightText = Frozen(Color.FromRgb(0xF0, 0xF0, 0xF0));
        private static readonly Brush DarkText = Frozen(Color.FromRgb(0x40, 0x40, 0x40));

        private double _backgroundOpacity = 1.0;

        /// <summary>
        /// 채널 셋을 한꺼번에 바꾸는 중(<see cref="SetColor"/>)이거나 파생 값을 맞추는 중(<see cref="UpdateDerived"/>)인지.
        /// 이때는 채널 하나가 바뀔 때마다 생기는 중간 색("#FF5454")이 색 코드를 거쳐 되먹임되지 않게 막는다.
        /// </summary>
        private bool _syncing;

        public ThemeToolViewModel()
        {
            Swatches = new[]
            {
                new ColorSwatch("검정", Color.FromRgb(0x00, 0x00, 0x00)),
                new ColorSwatch("기본 회색", DefaultBackgroundColor),
                new ColorSwatch("흰색", Color.FromRgb(0xFF, 0xFF, 0xFF)),
                new ColorSwatch("주황", Color.FromRgb(0xFF, 0x45, 0x00)),
                new ColorSwatch("노랑", Color.FromRgb(0xFF, 0xFF, 0x00)),
                new ColorSwatch("연두", Color.FromRgb(0xAD, 0xFF, 0x2F)),
                new ColorSwatch("하늘색", Color.FromRgb(0x0E, 0xAB, 0xF5)),
                new ColorSwatch("보라", Color.FromRgb(0xB2, 0x66, 0xFF))
            };

            UpdateDerived();
        }

        public IReadOnlyList<ColorSwatch> Swatches { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(BackgroundColor))]
        private double _backgroundRed = ThemeDefaults.BackgroundRed;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(BackgroundColor))]
        private double _backgroundGreen = ThemeDefaults.BackgroundGreen;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(BackgroundColor))]
        private double _backgroundBlue = ThemeDefaults.BackgroundBlue;

        /// <summary>슬라이더 셋이 만드는 배경색.</summary>
        public Color BackgroundColor
        {
            get { return Color.FromRgb(ToByte(BackgroundRed), ToByte(BackgroundGreen), ToByte(BackgroundBlue)); }
        }

        /// <summary>배경 투명도. <see cref="ThemeDefaults.MinimumOpacity"/>보다 낮은 값은 하한으로 올린다.</summary>
        public double BackgroundOpacity
        {
            get { return _backgroundOpacity; }
            set
            {
                double clamped = double.IsNaN(value) ? 1.0 : Math.Clamp(value, ThemeDefaults.MinimumOpacity, 1.0);

                if (SetProperty(ref _backgroundOpacity, clamped))
                {
                    OnPropertyChanged(nameof(OpacityPercent));
                    UpdateDerived();
                }
            }
        }

        /// <summary>화면에 보이는 투명도(20~100). 슬라이더와 입력칸이 여기에 묶인다.</summary>
        public double OpacityPercent
        {
            get { return Math.Round(BackgroundOpacity * 100); }
            set { BackgroundOpacity = Math.Round(value) / 100.0; }
        }

        /// <summary>투명도 슬라이더의 왼쪽 끝.</summary>
        public double MinimumOpacityPercent
        {
            get { return ThemeDefaults.MinimumOpacity * 100; }
        }

        /// <summary>창 바탕 위의 글자색. 배경과 대비가 더 큰 쪽(밝은 글자 / 어두운 글자)을 고른다.</summary>
        [ObservableProperty]
        private Brush _textOnBackgroundBrush = LightText;

        /// <summary>색 코드 입력칸("#545454"). 입력칸이 초점을 잃거나 Enter를 치면 적용된다.</summary>
        [ObservableProperty]
        private string _colorCode = string.Empty;

        /// <summary>저장된 배경색 · 투명도를 되돌린다.</summary>
        public void Restore(SettingsData data)
        {
            BackgroundRed = data.BackgroundRed;
            BackgroundGreen = data.BackgroundGreen;
            BackgroundBlue = data.BackgroundBlue;
            BackgroundOpacity = data.BackgroundOpacity;
        }

        public void Capture(SettingsData data)
        {
            Color color = BackgroundColor;

            data.BackgroundRed = color.R;
            data.BackgroundGreen = color.G;
            data.BackgroundBlue = color.B;
            data.BackgroundOpacity = BackgroundOpacity;
        }

        [RelayCommand]
        private void ApplySwatch(ColorSwatch? swatch)
        {
            if (swatch != null)
                SetColor(swatch.Color);
        }

        /// <summary>배경색과 투명도를 처음 상태로 되돌린다.</summary>
        [RelayCommand]
        private void ResetTheme()
        {
            SetColor(DefaultBackgroundColor);
            BackgroundOpacity = 1.0;
        }

        partial void OnBackgroundRedChanged(double value)
        {
            OnChannelChanged(value, clamped => BackgroundRed = clamped);
        }

        partial void OnBackgroundGreenChanged(double value)
        {
            OnChannelChanged(value, clamped => BackgroundGreen = clamped);
        }

        partial void OnBackgroundBlueChanged(double value)
        {
            OnChannelChanged(value, clamped => BackgroundBlue = clamped);
        }

        /// <summary>틀린 코드는 지금 색으로 되돌려 입력칸이 늘 실제 배경색을 말하게 한다.</summary>
        partial void OnColorCodeChanged(string value)
        {
            if (_syncing)
                return;

            if (TryParseColorCode(value, out Color color))
                SetColor(color);

            // 적용했으면 "#RRGGBB" 꼴로, 틀렸으면 지금 색으로 맞춘다.
            UpdateDerived();
        }

        /// <summary>입력칸에 255를 넘는 값을 쳐도 슬라이더 · 입력칸 · 색이 같은 값을 보도록 범위 안으로 되돌린다.</summary>
        private void OnChannelChanged(double value, Action<double> setClamped)
        {
            double clamped = double.IsNaN(value) ? 0 : Math.Clamp(Math.Round(value), 0, 255);

            if (clamped != value)
            {
                setClamped(clamped);

                return;
            }

            if (!_syncing)
                UpdateDerived();
        }

        private void SetColor(Color color)
        {
            _syncing = true;

            try
            {
                BackgroundRed = color.R;
                BackgroundGreen = color.G;
                BackgroundBlue = color.B;
            }
            finally
            {
                _syncing = false;
            }

            UpdateDerived();
        }

        /// <summary>색에 따라 달라지는 것(글자색 · 색 코드 · 견본 선택)을 맞춘다.</summary>
        private void UpdateDerived()
        {
            Color color = BackgroundColor;

            _syncing = true;

            try
            {
                TextOnBackgroundBrush = PrefersDarkText(color, BackgroundOpacity) ? DarkText : LightText;
                ColorCode = FormatColorCode(color);
            }
            finally
            {
                _syncing = false;
            }

            foreach (ColorSwatch swatch in Swatches)
            {
                swatch.IsSelected = swatch.Color == color;
            }
        }

        /// <summary>"#RRGGBB" 또는 "RRGGBB"(대소문자 무관, 앞뒤 공백 허용).</summary>
        internal static bool TryParseColorCode(string? text, out Color color)
        {
            color = default;

            if (text == null)
                return false;

            string hex = text.Trim();

            if (hex.StartsWith("#", StringComparison.Ordinal))
                hex = hex.Substring(1);

            if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb))
                return false;

            color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

            return true;
        }

        internal static string FormatColorCode(Color color)
        {
            return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
        }

        /// <summary>
        /// 어두운 글자가 이 배경에서 밝은 글자보다 대비가 큰지. WCAG의 상대 휘도 · 대비율로 비교한다 —
        /// 휘도가 반을 넘는지만 보면 하늘색처럼 중간 밝기의 색에서 흰 글자가 흐려진다.
        ///
        /// 반투명이면 뒤 화면이 비친다. 뒤는 알 수 없으므로 검정으로 보고 섞은 색으로 판단한다 —
        /// 흰 배경이라도 투명도 20%면 실제로는 어둡게 보여 어두운 글자가 묻힌다.
        /// </summary>
        internal static bool PrefersDarkText(Color background, double opacity = 1.0)
        {
            double luminance = RelativeLuminance(Blend(background, opacity));
            double withLight = (RelativeLuminance(Color.FromRgb(0xF0, 0xF0, 0xF0)) + 0.05) / (luminance + 0.05);
            double withDark = (luminance + 0.05) / (RelativeLuminance(Color.FromRgb(0x40, 0x40, 0x40)) + 0.05);

            return withDark > withLight;
        }

        private static Color Blend(Color color, double opacity)
        {
            return Color.FromRgb(ToByte(color.R * opacity), ToByte(color.G * opacity), ToByte(color.B * opacity));
        }

        private static double RelativeLuminance(Color color)
        {
            return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
        }

        private static double Linear(byte channel)
        {
            double c = channel / 255.0;

            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        private static byte ToByte(double value)
        {
            return (byte)Math.Clamp(Math.Round(value), 0, 255);
        }

        private static Brush Frozen(Color color)
        {
            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();

            return brush;
        }
    }
}
