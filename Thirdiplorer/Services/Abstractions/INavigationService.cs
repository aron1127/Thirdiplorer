using System;
using System.IO;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>
    /// 폴더 이동과 이동 히스토리.
    /// 화면은 <see cref="Navigated"/>를 받아 목록·트리·경로란을 맞춘다 — 이 서비스는 화면을 모른다.
    /// </summary>
    public interface INavigationService
    {
        /// <summary>지금 보고 있는 폴더. 아직 아무 데도 가지 않았으면 null.</summary>
        DirectoryInfo? CurrentDirectory { get; }

        /// <summary>뒤로 갈 곳이 있는지. 바뀌면 <see cref="Navigated"/>가 난다.</summary>
        bool CanGoBack { get; }

        /// <summary>앞으로 갈 곳이 있는지. 바뀌면 <see cref="Navigated"/>가 난다.</summary>
        bool CanGoForward { get; }

        /// <summary>보여줄 폴더가 정해졌다(이동 · 뒤로 · 앞으로 · 새로 고침).</summary>
        event EventHandler<NavigatedEventArgs>? Navigated;

        /// <summary>
        /// 폴더를 열고 히스토리에 기록한다. 지금 폴더를 다시 열면 기록하지 않는다(같은 곳이 뒤로 가기에 두 번 쌓이지 않게).
        /// 새로 고침과 달리 검색 결과 등을 보고 있었어도 폴더 목록으로 돌아간다.
        /// </summary>
        void OpenDirectory(DirectoryInfo directory);

        /// <summary>현재 폴더를 다시 읽는다. 아직 연 폴더가 없으면 아무것도 하지 않는다.</summary>
        void Refresh();

        void Back();

        void Forward();

        /// <summary>현재 폴더의 상위 폴더를 연다. 드라이브 루트처럼 상위가 없으면 아무것도 하지 않는다.</summary>
        void GoUp();
    }
}
