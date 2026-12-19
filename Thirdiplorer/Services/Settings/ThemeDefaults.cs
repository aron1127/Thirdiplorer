namespace Thirdiplorer.Services.Settings
{
    /// <summary>
    /// 창 배경의 기본값과 한계. 설정 파일 기본값(<see cref="SettingsData"/>), 파일 검사(<see cref="JsonSettingsStore"/>),
    /// 배경 도구가 같은 값을 봐야 하므로 한곳에 둔다. <c>Resources/Colors.xaml</c>의 DefaultBackground도 같은 색이다.
    /// </summary>
    public static class ThemeDefaults
    {
        public const byte BackgroundRed = 0x54;

        public const byte BackgroundGreen = 0x54;

        public const byte BackgroundBlue = 0x54;

        /// <summary>
        /// 가장 낮은 배경 투명도. 0이면 창 바탕이 사라져 클릭이 뒤 창으로 빠지고 글자가 뒤 화면과 겹친다.
        /// </summary>
        public const double MinimumOpacity = 0.2;
    }
}
