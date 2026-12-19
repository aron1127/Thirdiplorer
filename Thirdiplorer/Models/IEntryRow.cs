using System;

namespace Thirdiplorer.Models
{
    /// <summary>
    /// 목록의 한 줄이 정렬에 내놓는 값. 파일 목록의 줄(<see cref="FileListEntry"/>)과 FTP 목록의 줄(<see cref="FtpEntry"/>)이
    /// 함께 구현해, 두 목록이 같은 정렬 규칙(폴더 먼저 · 이름은 자연 정렬)을 쓴다.
    /// </summary>
    public interface IEntryRow
    {
        string Name { get; }

        FileEntryKind Kind { get; }

        /// <summary>앞의 점을 포함한 확장자(".txt"). 폴더면 null.</summary>
        string? Extension { get; }

        /// <summary>수정한 시각. 모르면 null(FTP 서버가 알려 주지 않은 경우).</summary>
        DateTime? Modified { get; }

        /// <summary>파일 크기(바이트). 폴더면 null.</summary>
        long? SizeBytes { get; }

        /// <summary>전체 경로. 이름까지 같은 줄의 순서를 가르는 데 쓴다.</summary>
        string FullPath { get; }
    }
}
