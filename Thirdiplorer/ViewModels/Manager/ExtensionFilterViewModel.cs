using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.Settings;

namespace Thirdiplorer.ViewModels.Manager
{
    /// <summary>
    /// Manager 화면 왼쪽의 확장자 필터. 칩을 추가 · 삭제하고, 칩을 눌러 필터를 켜고 끈다.
    /// 필터가 바뀌면 곧바로 목록을 다시 읽고 <see cref="FilterChanged"/>로 알린다(Explorer 표시줄의 필터 표시가 받는다).
    /// </summary>
    public sealed partial class ExtensionFilterViewModel : ObservableObject, ISettingsParticipant
    {
        private static readonly char[] Separators = { ',', ';', ' ', '\t' };

        private readonly AppSettings _settings;
        private readonly IDialogService _dialogs;
        private readonly INavigationService _navigation;

        public ExtensionFilterViewModel(AppSettings settings, IDialogService dialogs, INavigationService navigation)
        {
            _settings = settings;
            _dialogs = dialogs;
            _navigation = navigation;

            Entries.CollectionChanged += (sender, e) => OnPropertyChanged(nameof(HasEntries));
        }

        /// <summary>켜진 칩이 바뀌어 목록에 남는 파일이 달라졌을 때.</summary>
        public event EventHandler? FilterChanged;

        public ObservableCollection<ExtensionEntry> Entries { get; } = new ObservableCollection<ExtensionEntry>();

        public bool HasEntries
        {
            get { return Entries.Count > 0; }
        }

        /// <summary>켜진 칩 수. 머리글("2/5")과 "모두 끄기" 버튼이 본다.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(DisableAllCommand))]
        private int _activeCount;

        /// <summary>추가 입력칸. ".txt"나 "txt" 모두 받고, "jpg, png gif"처럼 여러 개를 한 번에 받는다.</summary>
        [ObservableProperty]
        private string _newExtensionText = string.Empty;

        /// <summary>저장된 확장자 칩과 켜짐 상태를 되돌린다.</summary>
        public void Restore(SettingsData data)
        {
            foreach (ExtensionSetting saved in data.Extensions)
            {
                string? name = Normalize(saved.Name);

                if (name == null || Contains(name))
                    continue;

                Entries.Add(new ExtensionEntry(name) { IsActive = saved.IsActive });

                if (saved.IsActive)
                    _settings.ExtensionFilter.Add(name);
            }

            OnFilterChanged(false);
        }

        public void Capture(SettingsData data)
        {
            data.Extensions.Clear();

            foreach (ExtensionEntry entry in Entries)
            {
                data.Extensions.Add(new ExtensionSetting { Name = entry.Name, IsActive = entry.IsActive });
            }
        }

        /// <summary>
        /// 입력칸의 확장자를 칩으로 만든다. 올바른 것은 모두 추가하고,
        /// 확장자로 볼 수 없거나 이미 있는 것은 모아서 한 번에 알린다.
        /// </summary>
        [RelayCommand]
        private void Add()
        {
            string[] words = NewExtensionText.Split(Separators, StringSplitOptions.RemoveEmptyEntries);

            if (words.Length == 0)
            {
                _dialogs.ShowMessage("추가할 확장자를 입력하여 주십시오. 예: txt 또는 jpg, png");

                return;
            }

            List<string> invalid = new List<string>();
            List<string> duplicates = new List<string>();

            foreach (string word in words)
            {
                string? extension = Normalize(word);

                if (extension == null)
                {
                    invalid.Add(word);
                }
                else if (Contains(extension))
                {
                    duplicates.Add(extension);
                }
                else
                {
                    Entries.Add(new ExtensionEntry(extension));
                }
            }

            NewExtensionText = string.Empty;

            List<string> problems = new List<string>();

            if (invalid.Count > 0)
                problems.Add("확장자로 볼 수 없습니다: " + string.Join(", ", invalid) + "\n(\".txt\"처럼 점 하나와 글자로 입력하여 주십시오.)");

            if (duplicates.Count > 0)
                problems.Add("이미 추가되어 있습니다: " + string.Join(", ", duplicates));

            if (problems.Count > 0)
                _dialogs.ShowMessage(string.Join("\n\n", problems));
        }

        /// <summary>칩을 눌러 필터를 켜고 끈다.</summary>
        [RelayCommand]
        private void Toggle(ExtensionEntry? entry)
        {
            if (entry == null)
                return;

            entry.IsActive = !entry.IsActive;

            if (entry.IsActive)
            {
                _settings.ExtensionFilter.Add(entry.Name);
            }
            else
            {
                _settings.ExtensionFilter.Remove(entry.Name);
            }

            OnFilterChanged(true);
        }

        /// <summary>칩을 지운다. 켜져 있던 칩이면 필터에서도 뺀다.</summary>
        [RelayCommand]
        private void Remove(ExtensionEntry? entry)
        {
            if (entry == null || !Entries.Remove(entry))
                return;

            if (entry.IsActive)
            {
                _settings.ExtensionFilter.Remove(entry.Name);
                OnFilterChanged(true);
            }
        }

        /// <summary>켜진 칩을 모두 끈다. 칩은 남기고, 목록은 한 번만 다시 읽는다.</summary>
        [RelayCommand(CanExecute = nameof(CanDisableAll))]
        private void DisableAll()
        {
            foreach (ExtensionEntry entry in Entries.Where(entry => entry.IsActive))
            {
                entry.IsActive = false;
                _settings.ExtensionFilter.Remove(entry.Name);
            }

            OnFilterChanged(true);
        }

        private bool CanDisableAll()
        {
            return ActiveCount > 0;
        }

        private void OnFilterChanged(bool reload)
        {
            ActiveCount = Entries.Count(entry => entry.IsActive);

            if (reload)
                _navigation.Refresh();

            FilterChanged?.Invoke(this, EventArgs.Empty);
        }

        private bool Contains(string extension)
        {
            return ExtensionFilter.Contains(Entries.Select(entry => entry.Name), extension);
        }

        /// <summary>입력을 ".txt" 꼴로 맞춘다. 확장자로 볼 수 없으면 null.</summary>
        internal static string? Normalize(string text)
        {
            string trimmed = text.Trim();

            if (!trimmed.StartsWith(".", StringComparison.Ordinal))
                trimmed = "." + trimmed;

            bool valid = trimmed.Length > 1
                && trimmed.IndexOf('.', 1) < 0
                && trimmed.IndexOf(' ') < 0
                && trimmed.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) < 0;

            return valid ? trimmed : null;
        }
    }
}
