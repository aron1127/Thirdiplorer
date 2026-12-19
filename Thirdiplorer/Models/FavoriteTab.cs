using System.IO;

namespace Thirdiplorer.Models
{
    /// <summary>TabBar에 올려둔 즐겨찾기 폴더 하나.</summary>
    public sealed class FavoriteTab
    {
        public FavoriteTab(DirectoryInfo directory)
        {
            Directory = directory;

            // 드라이브 루트는 이름이 경로 그 자체다("C:\").
            Name = directory.Name;
        }

        /// <summary>칩에 보일 이름.</summary>
        public string Name { get; }

        public DirectoryInfo Directory { get; }
    }
}
