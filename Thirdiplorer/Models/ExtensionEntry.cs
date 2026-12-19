using CommunityToolkit.Mvvm.ComponentModel;

namespace Thirdiplorer.Models
{
    /// <summary>확장자 필터 칩 하나. 켜져 있으면 목록에 이 확장자의 파일만 남는다.</summary>
    public sealed partial class ExtensionEntry : ObservableObject
    {
        public ExtensionEntry(string name)
        {
            Name = name;
        }

        /// <summary>점을 포함한 확장자(".txt").</summary>
        public string Name { get; }

        /// <summary>필터에 걸려 있는지. 칩의 테두리·광채가 이 값을 따른다.</summary>
        [ObservableProperty]
        private bool _isActive;
    }
}
