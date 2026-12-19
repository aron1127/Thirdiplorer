using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Thirdiplorer.ViewModels.Explorer
{
    /// <summary>
    /// 폴더 트리의 노드 하나. <see cref="IsSelected"/>·<see cref="IsExpanded"/>는 TreeViewItem과 TwoWay로 묶여 있어
    /// 화면 조작은 이 프로퍼티로 들어오고, 바뀌면 소유 트리(<see cref="DirectoryTreeViewModel"/>)에 알린다.
    /// </summary>
    public sealed partial class DirectoryNodeViewModel : ObservableObject
    {
        private readonly DirectoryTreeViewModel _owner;

        internal DirectoryNodeViewModel(DirectoryTreeViewModel owner, DirectoryInfo directory, string header, TreeNodeKind kind, DirectoryNodeViewModel? parent, bool hasChildren)
        {
            _owner = owner;
            _directory = directory;
            _header = header;
            _hasChildren = hasChildren;
            Kind = kind;
            Parent = parent;
        }

        /// <summary>펼쳐져 있는지. 참이 되면 트리가 자식 폴더를 (아직 안 읽었으면) 읽는다.</summary>
        [ObservableProperty]
        private bool _isExpanded;

        /// <summary>선택되어 있는지. 사용자가 고르면 트리가 그 폴더로 이동한다.</summary>
        [ObservableProperty]
        private bool _isSelected;

        /// <summary>보일 하위 폴더가 있는지. 펼침 화살표가 이 값을 따른다(자식을 읽기 전에도 알 수 있도록 따로 둔다).</summary>
        [ObservableProperty]
        private bool _hasChildren;

        /// <summary>표시 이름. 대소문자만 바꾼 이름 변경도 반영되도록 바뀔 수 있다.</summary>
        [ObservableProperty]
        private string _header;

        /// <summary>이 노드가 가리키는 폴더.</summary>
        [ObservableProperty]
        private DirectoryInfo _directory;

        public TreeNodeKind Kind { get; }

        /// <summary>부모 노드. 루트면 null.</summary>
        public DirectoryNodeViewModel? Parent { get; }

        /// <summary>자식 노드. 컬렉션을 갈아 끼우면 TreeView의 바인딩이 끊기므로 내용만 바꾼다.</summary>
        public ObservableCollection<DirectoryNodeViewModel> Items { get; } = new ObservableCollection<DirectoryNodeViewModel>();

        /// <summary>자식 폴더를 읽었는지.</summary>
        internal bool IsLoaded { get; set; }

        /// <summary>진행 중인 첫 읽기. 펼치기와 따라 펼치기가 같은 읽기를 함께 기다리게 한다.</summary>
        internal Task? PendingLoad { get; set; }

        partial void OnIsExpandedChanged(bool value)
        {
            if (value)
                _owner.OnNodeExpanded(this);
        }

        partial void OnIsSelectedChanged(bool value)
        {
            if (value)
            {
                _owner.OnNodeSelected(this);
            }
            else
            {
                _owner.OnNodeDeselected(this);
            }
        }
    }
}
