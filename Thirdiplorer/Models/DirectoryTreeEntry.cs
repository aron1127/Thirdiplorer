using System.IO;

namespace Thirdiplorer.Models
{
    /// <summary>트리에 올릴 하위 폴더 하나. 노드를 만들기 전 읽기 결과다.</summary>
    public sealed class DirectoryTreeEntry
    {
        public DirectoryTreeEntry(DirectoryInfo directory, bool hasChildren)
        {
            Directory = directory;
            HasChildren = hasChildren;
        }

        public DirectoryInfo Directory { get; }

        /// <summary>보일 하위 폴더가 있는지. 펼침 화살표를 그릴지 정한다.</summary>
        public bool HasChildren { get; }
    }
}
