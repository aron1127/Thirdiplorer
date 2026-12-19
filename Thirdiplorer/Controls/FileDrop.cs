using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using Thirdiplorer.Common;

namespace Thirdiplorer.Controls
{
    /// <summary>
    /// 파일 · 폴더를 끌어다 폴더에 놓을 때의 규칙. 파일 목록(빈 곳 · 폴더 줄)과 트리 노드가 함께 쓴다.
    ///
    /// Windows 탐색기와 같다: 같은 드라이브면 이동, 다른 드라이브면 복사가 기본이고, Ctrl은 복사 · Shift는 이동을 고른다.
    /// 원래 있던 폴더에 놓거나 폴더를 자기 안에 놓는 것은 받지 않는다.
    /// </summary>
    internal static class FileDrop
    {
        /// <summary>
        /// 놓을 수 있는지와, 놓으면 이동인지 복사인지. 창과 무관한 판정이라 따로 떼어 시험한다.
        /// </summary>
        /// <param name="sources">끌고 있는 파일 · 폴더의 경로.</param>
        /// <param name="targetDirectory">놓으려는 폴더.</param>
        /// <param name="copyAllowed">끄는 쪽이 복사를 허락했는지.</param>
        /// <param name="moveAllowed">끄는 쪽이 이동을 허락했는지.</param>
        /// <returns>이동이면 true, 복사면 false, 놓을 수 없으면 null.</returns>
        public static bool? Decide(IReadOnlyList<string> sources, string targetDirectory, bool control, bool shift, bool copyAllowed, bool moveAllowed)
        {
            if (sources.Count == 0)
                return null;

            foreach (string source in sources)
            {
                string? parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(source));

                // 원래 있던 폴더에 놓으면 할 일이 없다. 폴더를 자기 자신이나 자기 안에 넣으면 끝없이 돈다.
                if (PathNames.AreSame(parent, targetDirectory) || PathNames.IsSameOrUnder(source, targetDirectory))
                    return null;
            }

            bool wantMove = shift || (!control && PathNames.HaveSameRoot(sources[0], targetDirectory));

            if (wantMove && moveAllowed)
                return true;

            if (copyAllowed)
                return false;

            return moveAllowed ? true : (bool?)null;
        }

        /// <summary>끌고 있는 것을 그 폴더에 놓을 때의 효과. <c>DragOver</c>에서 커서 모양을 정하는 데 쓴다.</summary>
        /// <param name="targetDirectory">놓으려는 폴더. 놓을 곳이 없으면 null.</param>
        public static DragDropEffects EffectFor(DragEventArgs e, string? targetDirectory)
        {
            bool? move = Decide(e, targetDirectory, out string[] _);

            return move == null ? DragDropEffects.None : move.Value ? DragDropEffects.Move : DragDropEffects.Copy;
        }

        /// <summary>놓았다. 받을 수 있으면 경로들과 이동 여부를 돌려준다.</summary>
        public static bool TryGetDrop(DragEventArgs e, string? targetDirectory, out string[] paths, out bool move)
        {
            bool? decision = Decide(e, targetDirectory, out paths);

            move = decision == true;

            return decision != null;
        }

        private static bool? Decide(DragEventArgs e, string? targetDirectory, out string[] paths)
        {
            paths = Array.Empty<string>();

            if (targetDirectory == null || !(e.Data.GetData(DataFormats.FileDrop) is string[] dropped))
                return null;

            paths = dropped;

            return Decide(
                dropped,
                targetDirectory,
                (e.KeyStates & DragDropKeyStates.ControlKey) != 0,
                (e.KeyStates & DragDropKeyStates.ShiftKey) != 0,
                (e.AllowedEffects & DragDropEffects.Copy) != 0,
                (e.AllowedEffects & DragDropEffects.Move) != 0);
        }
    }
}
