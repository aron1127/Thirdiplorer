using CommunityToolkit.Mvvm.ComponentModel;

namespace Thirdiplorer.Services.Settings
{
    /// <summary>목록에 무엇을 보여줄지.</summary>
    public enum ListVisibility
    {
        /// <summary>폴더와 파일 모두 표시.</summary>
        All = 0,
        /// <summary>폴더만 표시.</summary>
        FoldersOnly = 1,
        /// <summary>파일만 표시.</summary>
        FilesOnly = 2
    }

    /// <summary>목록에서 무엇을 열 수 있는지. 선택·복사·드래그는 막지 않고 여는 것만 막는다.</summary>
    public enum OpenPermission
    {
        /// <summary>폴더·파일 모두 열 수 있다.</summary>
        Both = 0,
        /// <summary>폴더만 열 수 있다(파일 실행 차단).</summary>
        FoldersOnly = 1,
        /// <summary>파일만 열 수 있다(폴더 진입 차단).</summary>
        FilesOnly = 2
    }

    /// <summary>검색어를 파일 이름과 어떻게 맞출지.</summary>
    public enum SearchMatchMode
    {
        /// <summary>검색어로 시작하는 이름.</summary>
        Prefix = 0,
        /// <summary>검색어를 포함하는 이름.</summary>
        Contains = 1
    }

    /// <summary>
    /// 앱 전역 설정. Manager 화면의 버튼 모양이 이 값들을 XAML <c>DataTrigger</c>로 직접 보고,
    /// 목록을 다시 읽어야 하는 변경은 <c>MainViewModel</c>이 <c>PropertyChanged</c>를 받아 처리한다.
    /// </summary>
    public sealed partial class AppSettings : ObservableObject
    {
        /// <summary>숨김 항목을 목록·트리에 포함할지.</summary>
        [ObservableProperty]
        private bool _showHiddenFiles;

        /// <summary>목록 표시 대상(폴더/파일).</summary>
        [ObservableProperty]
        private ListVisibility _listVisibility = ListVisibility.All;

        /// <summary>목록에서 열 수 있는 대상.</summary>
        [ObservableProperty]
        private OpenPermission _openPermission = OpenPermission.Both;

        /// <summary>검색어 일치 방식.</summary>
        [ObservableProperty]
        private SearchMatchMode _searchMatch = SearchMatchMode.Prefix;

        /// <summary>하위 폴더까지 검색할지.</summary>
        [ObservableProperty]
        private bool _includeSubfolders = true;

        /// <summary>TabBar 추가 잠금.</summary>
        [ObservableProperty]
        private bool _tabBarLocked;

        /// <summary>FTP 업로드·다운로드 잠금.</summary>
        [ObservableProperty]
        private bool _sharingLocked;

        /// <summary>복사·이동 잠금.</summary>
        [ObservableProperty]
        private bool _fileTransferLocked;

        /// <summary>목록 컨텍스트 메뉴 잠금.</summary>
        [ObservableProperty]
        private bool _contextMenuLocked;

        /// <summary>확장자 필터.</summary>
        public ExtensionFilter ExtensionFilter { get; } = new ExtensionFilter();
    }
}
