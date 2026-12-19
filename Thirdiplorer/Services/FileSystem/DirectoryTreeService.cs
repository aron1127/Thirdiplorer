using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.Settings;

namespace Thirdiplorer.Services.FileSystem
{
    /// <summary>
    /// 트리의 하위 폴더 읽기.
    ///
    /// 펼침 화살표를 맞게 그리려면 자식마다 "보일 하위 폴더가 있는지"를 알아야 한다.
    /// 손자 폴더를 전부 읽어 두지 않고, 규칙에 맞는 첫 폴더를 찾는 즉시 멈춘다.
    /// </summary>
    public sealed class DirectoryTreeService : IDirectoryTreeService
    {
        private readonly AppSettings _settings;

        public DirectoryTreeService(AppSettings settings)
        {
            _settings = settings;
        }

        public Task<IReadOnlyList<DirectoryTreeEntry>> ListSubfoldersAsync(DirectoryInfo directory, CancellationToken cancellationToken)
        {
            // 설정은 UI 스레드가 바꾼다. 한 번의 읽기는 같은 규칙을 쓰도록 여기서 떠 간다.
            bool showHidden = _settings.ShowHiddenFiles;

            return Task.Run<IReadOnlyList<DirectoryTreeEntry>>(() => List(directory, showHidden, cancellationToken), cancellationToken);
        }

        private static IReadOnlyList<DirectoryTreeEntry> List(DirectoryInfo directory, bool showHidden, CancellationToken cancellationToken)
        {
            // 폴더 자체를 읽지 못하면 그대로 던진다. 부르는 쪽이 "아직 읽지 않음"으로 되돌려 다음에 다시 시도한다.
            DirectoryInfo[] children = directory.GetDirectories();
            List<DirectoryTreeEntry> entries = new List<DirectoryTreeEntry>(children.Length);

            foreach (DirectoryInfo child in children)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!IsVisible(child, showHidden))
                    continue;

                entries.Add(new DirectoryTreeEntry(child, HasVisibleSubfolder(child, showHidden)));
            }

            entries.Sort((a, b) => NaturalStringComparer.Instance.Compare(a.Directory.Name, b.Directory.Name));

            return entries;
        }

        private static bool HasVisibleSubfolder(DirectoryInfo directory, bool showHidden)
        {
            try
            {
                foreach (DirectoryInfo child in directory.EnumerateDirectories())
                {
                    if (IsVisible(child, showHidden))
                        return true;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // 들어갈 수 없는 폴더는 펼쳐도 보일 것이 없다.
                AppLog.Trace(ex);
            }

            return false;
        }

        private static bool IsVisible(DirectoryInfo directory, bool showHidden)
        {
            if (showHidden)
                return true;

            try
            {
                return !directory.Attributes.HasFlag(FileAttributes.Hidden);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // 열거 직후 사라졌거나 접근이 막힌 폴더는 보이지 않게 둔다.
                AppLog.Trace(ex);

                return false;
            }
        }
    }
}
