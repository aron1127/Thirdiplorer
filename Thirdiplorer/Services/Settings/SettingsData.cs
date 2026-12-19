using System.Collections.Generic;
using Thirdiplorer.Models;

namespace Thirdiplorer.Services.Settings
{
    /// <summary>
    /// 파일에 저장하는 설정 한 벌. 앱을 끌 때 각 ViewModel이 값을 채우고, 켤 때 되돌려 받는다.
    /// 기본값은 설정 파일이 없을 때(처음 실행)의 화면과 같다.
    /// </summary>
    public sealed class SettingsData
    {
        // ---- 표시 · 열기 · 검색 ----

        public bool ShowHiddenFiles { get; set; }

        public ListVisibility ListVisibility { get; set; } = ListVisibility.All;

        public OpenPermission OpenPermission { get; set; } = OpenPermission.Both;

        public SearchMatchMode SearchMatch { get; set; } = SearchMatchMode.Prefix;

        public bool IncludeSubfolders { get; set; } = true;

        /// <summary>일반 폴더의 정렬. 처음에는 이름순이다.</summary>
        public SortField SortField { get; set; } = SortField.Name;

        public bool SortAscending { get; set; } = true;

        /// <summary>다운로드 폴더의 정렬. 처음에는 최신 날짜순이다.</summary>
        public SortField DownloadsSortField { get; set; } = SortField.Modified;

        public bool DownloadsSortAscending { get; set; }

        // ---- 마지막 상태 (다음에 켤 때 이어서 쓴다) ----

        /// <summary>마지막으로 보던 폴더. 없으면 빈 문자열이고, 그때는 바탕화면에서 시작한다.</summary>
        public string LastDirectory { get; set; } = string.Empty;

        /// <summary>창의 위치와 크기(최대화하지 않았을 때의 것). 저장한 적이 없으면 null이고, 그때는 화면 가운데 기본 크기로 뜬다.</summary>
        public double? WindowLeft { get; set; }

        public double? WindowTop { get; set; }

        public double? WindowWidth { get; set; }

        public double? WindowHeight { get; set; }

        public bool WindowMaximized { get; set; }

        /// <summary>왼쪽 트리 패널의 폭. 저장한 적이 없으면 null.</summary>
        public double? TreeWidth { get; set; }

        /// <summary>파일 목록 열의 너비(Name · Date Modified · Type · Size 순). 저장한 적이 없으면 비어 있다.</summary>
        public List<double> ColumnWidths { get; set; } = new List<double>();

        // ---- 잠금 ----

        public bool TabBarLocked { get; set; }

        public bool SharingLocked { get; set; }

        public bool FileTransferLocked { get; set; }

        public bool ContextMenuLocked { get; set; }

        // ---- 즐겨찾기 · 확장자 필터 ----

        /// <summary>TabBar에 올려둔 폴더의 전체 경로.</summary>
        public List<string> FavoriteFolders { get; set; } = new List<string>();

        public List<ExtensionSetting> Extensions { get; set; } = new List<ExtensionSetting>();

        // ---- 배경 ----

        public byte BackgroundRed { get; set; } = ThemeDefaults.BackgroundRed;

        public byte BackgroundGreen { get; set; } = ThemeDefaults.BackgroundGreen;

        public byte BackgroundBlue { get; set; } = ThemeDefaults.BackgroundBlue;

        /// <summary>배경 투명도. <see cref="ThemeDefaults.MinimumOpacity"/>~1.</summary>
        public double BackgroundOpacity { get; set; } = 1.0;

        // ---- FTP 접속 ----

        /// <summary>FTP의 기본 포트.</summary>
        public const int DefaultFtpPort = 21;

        /// <summary>마지막으로 접속에 성공한 서버 주소. 비밀번호는 저장하지 않는다.</summary>
        public string FtpHost { get; set; } = string.Empty;

        public int FtpPort { get; set; } = DefaultFtpPort;

        public string FtpUser { get; set; } = string.Empty;
    }

    /// <summary>확장자 칩 하나의 저장 형태.</summary>
    public sealed class ExtensionSetting
    {
        public string Name { get; set; } = string.Empty;

        public bool IsActive { get; set; }
    }
}
