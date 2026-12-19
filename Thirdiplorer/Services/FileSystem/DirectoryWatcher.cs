using System;
using System.IO;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Services.FileSystem
{
    /// <summary>
    /// 지금 폴더의 수정 시각을 2초마다 다시 읽어, 바뀌면 알린다(<see cref="ChangePoll{T}"/>).
    ///
    /// <b>왜 <see cref="FileSystemWatcher"/>가 아닌가.</b> 그것은 지켜보는 폴더의 핸들을 열어 두는데, 그동안 그 폴더의
    /// <b>상위 폴더는 이름을 바꾸거나 지울 수 없고</b>(실측 — "액세스가 거부되었습니다") USB 드라이브도 꺼낼 수 없다.
    /// 폴더를 열어 두기만 했는데 다른 프로그램의 조작이 막히는 것은 파일 관리 앱으로서 큰 불편이다.
    ///
    /// 폴더의 수정 시각은 그 안에 항목이 생기거나 · 사라지거나 · 이름이 바뀔 때 바뀐다(NTFS, 실측).
    /// 이미 있는 파일의 내용만 바뀐 것은 잡지 못한다 — 그때는 새로 고침(F5)이 필요하다.
    /// 이 시각을 지키지 않는 파일 시스템(일부 네트워크 공유 · FAT 계열)에서는 알림이 오지 않을 수 있다.
    /// </summary>
    public sealed class DirectoryWatcher : IDirectoryWatcher, IDisposable
    {
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

        private readonly ChangePoll<Stamp> _poll;

        /// <summary>지켜보는 대상. <see cref="Watch"/>가 불릴 때마다 새 개체로 바뀌고, 읽는 스레드가 떠 간다.</summary>
        private volatile Target _target = new Target(null);

        public DirectoryWatcher()
            : this(Interval)
        {
        }

        /// <param name="interval">다시 읽는 주기. 테스트가 짧게 준다.</param>
        internal DirectoryWatcher(TimeSpan interval)
        {
            _poll = new ChangePoll<Stamp>(interval, new Stamp(_target, false, DateTime.MinValue), Read, Same, OnChanged);
        }

        public event EventHandler? Changed;

        public void Watch(string? directoryPath)
        {
            _target = new Target(directoryPath);

            // 처음 불릴 때 돌기 시작한다. 알림은 이 스레드(UI)로 돌아온다.
            _poll.Start();
        }

        public void Dispose()
        {
            _poll.Dispose();
        }

        private Stamp Read()
        {
            Target target = _target;

            if (target.Path == null)
                return new Stamp(target, false, DateTime.MinValue);

            try
            {
                DirectoryInfo directory = new DirectoryInfo(target.Path);

                return directory.Exists
                    ? new Stamp(target, true, directory.LastWriteTimeUtc)
                    : new Stamp(target, false, DateTime.MinValue);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                // 2초마다 도는 읽기다. 같은 실패가 되풀이될 수 있어 파일에는 남기지 않는다.
                AppLog.Trace(ex);

                return new Stamp(target, false, DateTime.MinValue);
            }
        }

        /// <summary>
        /// 직전에 읽은 것과 같은지. <see cref="Watch"/>가 다시 불린 뒤의 첫 읽기는 새 기준일 뿐이라 "같다"고 답한다 —
        /// 폴더를 옮기거나 목록을 방금 다시 읽은 것을 변경으로 알리지 않는다.
        /// </summary>
        private static bool Same(Stamp current, Stamp previous)
        {
            if (!ReferenceEquals(current.Target, previous.Target))
                return true;

            return current.Exists == previous.Exists && current.LastWriteUtc == previous.LastWriteUtc;
        }

        private void OnChanged(Stamp stamp)
        {
            // 읽는 사이에 다른 폴더로 옮겼으면 옛 폴더의 변경이다.
            if (ReferenceEquals(stamp.Target, _target))
                Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>지켜보는 대상. <see cref="Watch"/>가 불릴 때마다 새로 만들어, 같은 개체인지로 "그 뒤로 다시 불렸는지"를 가린다.</summary>
        private sealed class Target
        {
            public Target(string? path)
            {
                Path = path;
            }

            public string? Path { get; }
        }

        /// <summary>한 번 읽은 결과.</summary>
        private sealed class Stamp
        {
            public Stamp(Target target, bool exists, DateTime lastWriteUtc)
            {
                Target = target;
                Exists = exists;
                LastWriteUtc = lastWriteUtc;
            }

            public Target Target { get; }

            public bool Exists { get; }

            public DateTime LastWriteUtc { get; }
        }
    }
}
