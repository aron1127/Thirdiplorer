using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using Thirdiplorer.Models;
using Thirdiplorer.Services.FileSystem;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.Tests.Support;
using Thirdiplorer.ViewModels;
using Thirdiplorer.ViewModels.Explorer;
using Thirdiplorer.ViewModels.Manager;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class ManagerToolsViewModelTests
    {
        private readonly AppSettings _settings = new AppSettings();
        private readonly ManagerToolsViewModel _tools;

        public ManagerToolsViewModelTests()
        {
            FileListViewModel fileList = new FileListViewModel(
                new DirectoryListingService(_settings), new FileSearchService(_settings), new NullIconService(), _settings, new StatusViewModel());

            _tools = new ManagerToolsViewModel(_settings, fileList);
        }

        private SortOptionViewModel Sort(SortField field)
        {
            return _tools.SortOptions.Single(option => option.Field == field);
        }

        [Fact]
        public void SortingTheSameFieldTwiceFlipsTheDirectionAndTheLabelSaysSo()
        {
            _tools.SortByCommand.Execute(SortField.Size);

            Assert.True(Sort(SortField.Size).IsActive);
            Assert.Equal("크기 순  ▲ 오름차순", Sort(SortField.Size).Label);
            Assert.False(Sort(SortField.Name).IsActive);
            Assert.Equal("이름 순 (영어/한글)", Sort(SortField.Name).Label);

            _tools.SortByCommand.Execute(SortField.Size);

            Assert.False(_tools.SortAscending);
            Assert.Equal("크기 순  ▼ 내림차순", Sort(SortField.Size).Label);
        }

        [Fact]
        public void KindSortSaysWhichComesFirst()
        {
            _tools.SortByCommand.Execute(SortField.Kind);
            Assert.Equal("폴더 우선", Sort(SortField.Kind).Label);

            _tools.SortByCommand.Execute(SortField.Kind);
            Assert.Equal("파일 우선", Sort(SortField.Kind).Label);
        }

        [Fact]
        public void ChoiceButtonsSetTheSettingAndExactlyOneIsSelected()
        {
            _tools.VisibilityChoices[1].SelectCommand.Execute(null);

            Assert.Equal(ListVisibility.FoldersOnly, _settings.ListVisibility);
            Assert.Equal(new[] { false, true, false }, _tools.VisibilityChoices.Select(choice => choice.IsSelected));
        }

        [Fact]
        public void ChoiceButtonsFollowChangesMadeElsewhere()
        {
            List<string?> changed = new List<string?>();
            _tools.OpenChoices[2].PropertyChanged += (sender, e) => changed.Add(e.PropertyName);

            _settings.OpenPermission = OpenPermission.FilesOnly;

            Assert.Contains(nameof(ChoiceOptionViewModel<OpenPermission>.IsSelected), changed);
            Assert.True(_tools.OpenChoices[2].IsSelected);
        }

        [Fact]
        public void LockButtonsSayTheirState()
        {
            ToggleOptionViewModel transfer = _tools.Locks[2];
            Assert.Equal("복사 · 이동 — 허용", transfer.Label);

            transfer.ToggleCommand.Execute(null);

            Assert.True(_settings.FileTransferLocked);
            Assert.True(transfer.IsOn);
            Assert.Equal("복사 · 이동 — 잠김", transfer.Label);
        }
    }

    public class ThemeToolViewModelTests
    {
        private readonly ThemeToolViewModel _theme = new ThemeToolViewModel();

        private ColorSwatch Swatch(string name)
        {
            return _theme.Swatches.Single(swatch => swatch.Name == name);
        }

        [Fact]
        public void OpacityNeverGoesBelowTheFloor()
        {
            _theme.BackgroundOpacity = 0;
            Assert.Equal(ThemeDefaults.MinimumOpacity, _theme.BackgroundOpacity);

            _theme.OpacityPercent = 5;
            Assert.Equal(20, _theme.OpacityPercent);

            _theme.OpacityPercent = 57;
            Assert.Equal(0.57, _theme.BackgroundOpacity, 3);
        }

        [Fact]
        public void RestoredZeroOpacityIsRaisedToTheFloor()
        {
            _theme.Restore(new SettingsData { BackgroundOpacity = 0 });

            Assert.Equal(ThemeDefaults.MinimumOpacity, _theme.BackgroundOpacity);
        }

        [Fact]
        public void TheSwatchMatchingTheColorIsSelected()
        {
            Assert.True(Swatch("기본 회색").IsSelected);

            _theme.ApplySwatchCommand.Execute(Swatch("흰색"));

            Assert.Equal(new[] { "흰색" }, _theme.Swatches.Where(swatch => swatch.IsSelected).Select(swatch => swatch.Name));

            _theme.BackgroundRed = 200;

            Assert.DoesNotContain(_theme.Swatches, swatch => swatch.IsSelected);
        }

        [Fact]
        public void SwatchesShowTheColorTheyApply()
        {
            foreach (ColorSwatch swatch in _theme.Swatches)
            {
                _theme.ApplySwatchCommand.Execute(swatch);

                Assert.Equal(swatch.Color, _theme.BackgroundColor);
                Assert.Equal(swatch.Color, ((SolidColorBrush)swatch.Brush).Color);
            }
        }

        [Fact]
        public void ValidColorCodeIsAppliedAndNormalized()
        {
            _theme.ColorCode = " 0eabf5 ";

            Assert.Equal(Color.FromRgb(0x0E, 0xAB, 0xF5), _theme.BackgroundColor);
            Assert.Equal("#0EABF5", _theme.ColorCode);
            Assert.True(Swatch("하늘색").IsSelected);
        }

        [Fact]
        public void InvalidColorCodeFallsBackToTheCurrentColor()
        {
            _theme.ColorCode = "#123";

            Assert.Equal("#545454", _theme.ColorCode);
            Assert.Equal(Color.FromRgb(0x54, 0x54, 0x54), _theme.BackgroundColor);
        }

        [Fact]
        public void SlidersUpdateTheColorCode()
        {
            _theme.BackgroundBlue = 255;

            Assert.Equal("#5454FF", _theme.ColorCode);
        }

        [Fact]
        public void ChannelOutOfRangeIsClamped()
        {
            _theme.BackgroundRed = 300;

            Assert.Equal(255, _theme.BackgroundRed);
            Assert.Equal("#FF5454", _theme.ColorCode);
        }

        [Fact]
        public void ResetRestoresTheDefaultLook()
        {
            _theme.ApplySwatchCommand.Execute(Swatch("노랑"));
            _theme.OpacityPercent = 40;

            _theme.ResetThemeCommand.Execute(null);

            Assert.Equal(Color.FromRgb(0x54, 0x54, 0x54), _theme.BackgroundColor);
            Assert.Equal(1.0, _theme.BackgroundOpacity);
        }

        [Theory]
        [InlineData("#FFFFFF", true)]
        [InlineData("#FFFF00", true)]
        [InlineData("#0EABF5", true)]
        [InlineData("#545454", false)]
        [InlineData("#000000", false)]
        [InlineData("#FF4500", false)]
        public void TextOnTheBackgroundStaysReadable(string code, bool dark)
        {
            Assert.True(ThemeToolViewModel.TryParseColorCode(code, out Color color));

            Assert.Equal(dark, ThemeToolViewModel.PrefersDarkText(color));
        }

        [Fact]
        public void SeeThroughLightBackgroundKeepsLightText()
        {
            Color white = Color.FromRgb(0xFF, 0xFF, 0xFF);

            Assert.True(ThemeToolViewModel.PrefersDarkText(white, 1.0));
            Assert.False(ThemeToolViewModel.PrefersDarkText(white, 0.2));
        }

        [Fact]
        public void LightBackgroundSwitchesTheTextBrush()
        {
            Brush before = _theme.TextOnBackgroundBrush;

            _theme.ApplySwatchCommand.Execute(Swatch("흰색"));

            Assert.NotSame(before, _theme.TextOnBackgroundBrush);
        }
    }

    public class ExtensionFilterViewModelTests
    {
        private readonly AppSettings _settings = new AppSettings();
        private readonly FakeDialogService _dialogs = new FakeDialogService();
        private readonly FakeNavigationService _navigation = new FakeNavigationService();
        private readonly ExtensionFilterViewModel _filter;

        public ExtensionFilterViewModelTests()
        {
            _filter = new ExtensionFilterViewModel(_settings, _dialogs, _navigation);
        }

        private void Add(string text)
        {
            _filter.NewExtensionText = text;
            _filter.AddCommand.Execute(null);
        }

        [Fact]
        public void SeveralExtensionsCanBeAddedAtOnce()
        {
            Add("jpg, png  gif;.MD");

            Assert.Equal(new[] { ".jpg", ".png", ".gif", ".MD" }, _filter.Entries.Select(entry => entry.Name));
            Assert.Empty(_dialogs.Messages);
            Assert.Equal(string.Empty, _filter.NewExtensionText);
        }

        [Fact]
        public void BadAndDuplicateInputIsReportedOnceAndTheRestIsAdded()
        {
            Add("jpg");

            Add("JPG a* tar.gz md");

            Assert.Equal(new[] { ".jpg", ".md" }, _filter.Entries.Select(entry => entry.Name));
            string message = Assert.Single(_dialogs.Messages);
            Assert.Contains("a*", message);
            Assert.Contains("tar.gz", message);
            Assert.Contains(".JPG", message);
        }

        [Fact]
        public void EmptyInputAsksForAnExtension()
        {
            Add("  ");

            Assert.Empty(_filter.Entries);
            Assert.Single(_dialogs.Messages);
        }

        [Fact]
        public void DisableAllTurnsEveryChipOffWithOneRefresh()
        {
            Add("txt md");
            _filter.ToggleCommand.Execute(_filter.Entries[0]);
            _filter.ToggleCommand.Execute(_filter.Entries[1]);
            Assert.Equal(2, _filter.ActiveCount);
            int refreshes = _navigation.RefreshCount;

            _filter.DisableAllCommand.Execute(null);

            Assert.Equal(0, _filter.ActiveCount);
            Assert.False(_settings.ExtensionFilter.IsActive);
            Assert.Equal(2, _filter.Entries.Count);
            Assert.Equal(refreshes + 1, _navigation.RefreshCount);
            Assert.False(_filter.DisableAllCommand.CanExecute(null));
        }

        [Fact]
        public void FilterChangedIsRaisedWhenTheActiveSetChanges()
        {
            int raised = 0;
            _filter.FilterChanged += (sender, e) => raised++;
            Add("txt");

            _filter.ToggleCommand.Execute(_filter.Entries[0]);
            _filter.RemoveCommand.Execute(_filter.Entries[0]);

            Assert.Equal(2, raised);
            Assert.False(_settings.ExtensionFilter.IsActive);
            Assert.False(_filter.HasEntries);
        }
    }

    public class FilterSummaryTests
    {
        [Fact]
        public void NothingIsShownByDefault()
        {
            Assert.Equal(string.Empty, MainViewModel.DescribeFilters(new AppSettings()));
        }

        [Fact]
        public void ExtensionsAndVisibilityAreListed()
        {
            AppSettings settings = new AppSettings { ListVisibility = ListVisibility.FoldersOnly };
            settings.ExtensionFilter.Add(".txt");
            settings.ExtensionFilter.Add(".jpg");

            Assert.Equal("필터: .txt .jpg · 폴더만", MainViewModel.DescribeFilters(settings));
        }

        [Fact]
        public void HiddenItemsAreNotAFilter()
        {
            AppSettings settings = new AppSettings { ListVisibility = ListVisibility.FilesOnly, ShowHiddenFiles = true };

            Assert.Equal("필터: 파일만", MainViewModel.DescribeFilters(settings));
        }
    }
}
