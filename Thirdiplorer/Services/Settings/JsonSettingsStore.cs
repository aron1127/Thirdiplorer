using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Services.Settings
{
    /// <summary>
    /// 설정을 JSON 파일 하나에 저장한다. 기본 위치는 <c>%AppData%\Thirdiplorer\settings.json</c>이다.
    /// 사람이 열어 보고 고칠 수 있도록 들여쓰고, 열거형은 이름으로 쓴다.
    /// </summary>
    public sealed class JsonSettingsStore : ISettingsStore
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        private readonly string _path;

        public JsonSettingsStore(string path)
        {
            _path = path;
        }

        /// <summary><c>%AppData%\Thirdiplorer\settings.json</c>.</summary>
        public static string DefaultPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Thirdiplorer",
                    "settings.json");
            }
        }

        public SettingsData Load()
        {
            if (!File.Exists(_path))
                return new SettingsData();

            SettingsData? data;

            try
            {
                data = JsonSerializer.Deserialize<SettingsData>(File.ReadAllText(_path), Options);
            }
            catch (Exception ex) when (ex is JsonException || ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                // 손으로 고치다 깨졌거나 읽을 수 없는 파일. 기본값으로 시작한다.
                AppLog.Warn(ex);

                return new SettingsData();
            }

            return Sanitize(data ?? new SettingsData());
        }

        public void Save(SettingsData data)
        {
            try
            {
                string? directory = Path.GetDirectoryName(_path);

                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                // 쓰는 도중에 꺼져도 이전 설정이 깨지지 않도록 임시 파일에 쓴 뒤 바꿔 끼운다.
                string temporary = _path + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(data, Options));
                File.Move(temporary, _path, true);
            }
            // ArgumentException · JsonException: JSON으로 쓸 수 없는 값(NaN · 무한대 등). 끝내는 중에 터지지 않게 하고 이전 설정을 둔다.
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException
                || ex is ArgumentException || ex is JsonException)
            {
                AppLog.Warn(ex);
            }
        }

        /// <summary>손으로 고친 파일에 들어올 수 있는 이상한 값(null 목록 · 문자열, 없는 열거값, 범위 밖 투명도 · 포트)을 바로잡는다.</summary>
        private static SettingsData Sanitize(SettingsData data)
        {
            SettingsData defaults = new SettingsData();

            if (data.FavoriteFolders == null)
                data.FavoriteFolders = new List<string>();

            if (data.Extensions == null)
                data.Extensions = new List<ExtensionSetting>();

            data.FavoriteFolders.RemoveAll(string.IsNullOrWhiteSpace);
            data.Extensions.RemoveAll(extension => extension == null || string.IsNullOrWhiteSpace(extension.Name));

            data.FtpHost ??= string.Empty;
            data.FtpUser ??= string.Empty;

            if (data.FtpPort < 1 || data.FtpPort > 65535)
                data.FtpPort = SettingsData.DefaultFtpPort;

            if (!Enum.IsDefined(data.ListVisibility))
                data.ListVisibility = defaults.ListVisibility;

            if (!Enum.IsDefined(data.OpenPermission))
                data.OpenPermission = defaults.OpenPermission;

            if (!Enum.IsDefined(data.SearchMatch))
                data.SearchMatch = defaults.SearchMatch;

            // None은 "한 번도 고르지 않음"이던 옛 설정이다. 되돌릴 때 기본 정렬을 그대로 두게 한다(SortState.Restore).
            if (!Enum.IsDefined(data.SortField))
                data.SortField = SortField.None;

            if (!Enum.IsDefined(data.DownloadsSortField))
                data.DownloadsSortField = SortField.None;

            data.LastDirectory ??= string.Empty;

            data.WindowLeft = FiniteOrNull(data.WindowLeft);
            data.WindowTop = FiniteOrNull(data.WindowTop);
            data.WindowWidth = PositiveOrNull(data.WindowWidth);
            data.WindowHeight = PositiveOrNull(data.WindowHeight);
            data.TreeWidth = PositiveOrNull(data.TreeWidth);

            // 열 너비는 한 벌로만 뜻이 있다. 하나라도 이상하면 통째로 버리고 기본 너비를 쓴다.
            if (data.ColumnWidths == null || data.ColumnWidths.Exists(width => PositiveOrNull(width) == null))
                data.ColumnWidths = new List<double>();

            if (double.IsNaN(data.BackgroundOpacity))
                data.BackgroundOpacity = defaults.BackgroundOpacity;

            data.BackgroundOpacity = Math.Clamp(data.BackgroundOpacity, ThemeDefaults.MinimumOpacity, 1.0);

            return data;
        }

        /// <summary>NaN · 무한대는 값이 없는 것으로 본다(JSON에 손으로 적을 수 있다).</summary>
        private static double? FiniteOrNull(double? value)
        {
            return value.HasValue && double.IsFinite(value.Value) ? value : null;
        }

        /// <summary>길이로 쓸 수 있는 값(0보다 큰 유한한 수)만 남긴다.</summary>
        private static double? PositiveOrNull(double? value)
        {
            return value.HasValue && double.IsFinite(value.Value) && value.Value > 0 ? value : null;
        }
    }
}
