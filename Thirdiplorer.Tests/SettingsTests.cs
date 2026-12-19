using System;
using System.IO;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Settings;
using Thirdiplorer.Tests.Support;
using Xunit;

namespace Thirdiplorer.Tests
{
    public class JsonSettingsStoreTests
    {
        [Fact]
        public void SavedSettingsComeBackUnchanged()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                JsonSettingsStore store = new JsonSettingsStore(temp.Combine("sub", "settings.json"));
                SettingsData saved = new SettingsData
                {
                    ShowHiddenFiles = true,
                    ListVisibility = ListVisibility.FilesOnly,
                    SortField = SortField.Size,
                    SortAscending = false,
                    SharingLocked = true,
                    BackgroundRed = 10,
                    BackgroundOpacity = 0.5
                };
                saved.FavoriteFolders.Add(@"C:\Work");
                saved.Extensions.Add(new ExtensionSetting { Name = ".txt", IsActive = true });

                store.Save(saved);
                SettingsData loaded = store.Load();

                Assert.True(loaded.ShowHiddenFiles);
                Assert.Equal(ListVisibility.FilesOnly, loaded.ListVisibility);
                Assert.Equal(SortField.Size, loaded.SortField);
                Assert.False(loaded.SortAscending);
                Assert.True(loaded.SharingLocked);
                Assert.Equal(10, loaded.BackgroundRed);
                Assert.Equal(0.5, loaded.BackgroundOpacity);
                Assert.Equal(new[] { @"C:\Work" }, loaded.FavoriteFolders);
                Assert.Equal(".txt", Assert.Single(loaded.Extensions).Name);
            }
        }

        [Fact]
        public void MissingFileGivesDefaults()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                SettingsData loaded = new JsonSettingsStore(temp.Combine("none.json")).Load();

                Assert.True(loaded.IncludeSubfolders);
                Assert.Equal(1.0, loaded.BackgroundOpacity);
                Assert.Empty(loaded.FavoriteFolders);
            }
        }

        [Fact]
        public void BrokenFileGivesDefaults()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string path = temp.CreateFile("settings.json", "{ this is not json");

                SettingsData loaded = new JsonSettingsStore(path).Load();

                Assert.Equal(ListVisibility.All, loaded.ListVisibility);
            }
        }

        [Fact]
        public void HandEditedOddValuesAreCorrected()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string path = temp.CreateFile("settings.json",
                    "{ \"BackgroundOpacity\": 7, \"FavoriteFolders\": null, \"Extensions\": [ { \"Name\": \"\" } ] }");

                SettingsData loaded = new JsonSettingsStore(path).Load();

                Assert.Equal(1.0, loaded.BackgroundOpacity);
                Assert.Empty(loaded.FavoriteFolders);
                Assert.Empty(loaded.Extensions);
            }
        }

        [Fact]
        public void SaveReplacesThePreviousFile()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                string path = temp.Combine("settings.json");
                JsonSettingsStore store = new JsonSettingsStore(path);

                store.Save(new SettingsData { TabBarLocked = true });
                store.Save(new SettingsData { TabBarLocked = false });

                Assert.False(store.Load().TabBarLocked);
                Assert.False(File.Exists(path + ".tmp"));
            }
        }
    }

    public sealed class OpacityFloorStoreTests : IDisposable
    {
        private readonly TempDirectory _temp = new TempDirectory();

        public void Dispose()
        {
            _temp.Dispose();
        }

        [Fact]
        public void SavedZeroOpacityIsRaisedToTheFloor()
        {
            string path = _temp.CreateFile("settings.json", "{ \"BackgroundOpacity\": 0 }");

            SettingsData loaded = new JsonSettingsStore(path).Load();

            Assert.Equal(ThemeDefaults.MinimumOpacity, loaded.BackgroundOpacity);
        }
    }

    public class FtpSettingsStoreTests
    {
        [Fact]
        public void FtpValuesRoundTripAndBadPortIsCorrected()
        {
            using (TempDirectory temp = new TempDirectory())
            {
                JsonSettingsStore store = new JsonSettingsStore(temp.Combine("settings.json"));
                store.Save(new SettingsData { FtpHost = "ftp.example.com", FtpPort = 2121, FtpUser = "me" });

                SettingsData loaded = store.Load();
                Assert.Equal("ftp.example.com", loaded.FtpHost);
                Assert.Equal(2121, loaded.FtpPort);
                Assert.Equal("me", loaded.FtpUser);

                string path = temp.CreateFile("odd.json", "{ \"FtpHost\": null, \"FtpPort\": 70000 }");
                SettingsData odd = new JsonSettingsStore(path).Load();
                Assert.Equal(string.Empty, odd.FtpHost);
                Assert.Equal(21, odd.FtpPort);
            }
        }
    }
}
