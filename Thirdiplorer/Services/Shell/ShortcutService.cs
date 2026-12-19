using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.CSharp.RuntimeBinder;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Services.Shell
{
    /// <summary>
    /// 바로가기(.lnk)를 만든다.
    /// COM 참조(IWshRuntimeLibrary)는 SDK 스타일 프로젝트에서 빌드할 수 없어(MSB4803)
    /// <c>WScript.Shell</c>을 후기 바인딩으로 부른다. 받은 COM 개체는 GC를 기다리지 않고 바로 놓는다.
    /// </summary>
    public sealed class ShortcutService : IShortcutService
    {
        private const string CannotCreate = "바로가기를 만들 수 없습니다.";

        public string? CreateShortcut(string targetPath, out string? problem)
        {
            problem = null;

            string shortcutPath;

            try
            {
                shortcutPath = MakeShortcutPath(targetPath);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException)
            {
                AppLog.Warn(ex);
                problem = CannotCreate;

                return null;
            }

            object? shell = null;
            object? shortcut = null;

            try
            {
                Type? shellType = Type.GetTypeFromProgID("WScript.Shell");

                if (shellType == null)
                {
                    problem = CannotCreate;

                    return null;
                }

                shell = Activator.CreateInstance(shellType)!;
                shortcut = ((dynamic)shell).CreateShortcut(shortcutPath);

                dynamic link = shortcut!;
                link.TargetPath = targetPath;
                link.Save();

                return shortcutPath;
            }
            catch (UnauthorizedAccessException ex)
            {
                AppLog.Warn(ex);
                problem = "바로가기를 만들 권한이 없습니다.";

                return null;
            }
            catch (Exception ex) when (ex is COMException || ex is MemberAccessException || ex is TargetInvocationException || ex is RuntimeBinderException)
            {
                // 저장 위치에 쓸 수 없거나(COMException) 후기 바인딩이 어긋난 경우.
                AppLog.Warn(ex);
                problem = CannotCreate;

                return null;
            }
            finally
            {
                Release(shortcut);
                Release(shell);
            }
        }

        /// <summary>
        /// 바로 가기 파일의 경로. "보고서.txt" → "보고서.txt - 바로 가기.lnk", 이미 있으면 "… - 바로 가기 (2).lnk" …
        /// 폴더도 같은 규칙이다. 대상과 같은 폴더에 둔다.
        /// </summary>
        internal static string MakeShortcutPath(string targetPath)
        {
            string trimmed = Path.TrimEndingDirectorySeparator(targetPath);
            string directory = Path.GetDirectoryName(trimmed) ?? throw new ArgumentException("드라이브 루트에는 바로 가기를 만들지 않는다.", nameof(targetPath));
            string name = Path.GetFileName(trimmed);

            string candidate = Path.Combine(directory, name + " - 바로 가기.lnk");

            for (int n = 2; File.Exists(candidate) || Directory.Exists(candidate); n++)
            {
                candidate = Path.Combine(directory, string.Format("{0} - 바로 가기 ({1}).lnk", name, n));
            }

            return candidate;
        }

        private static void Release(object? comObject)
        {
            if (comObject != null && Marshal.IsComObject(comObject))
                Marshal.FinalReleaseComObject(comObject);
        }
    }
}
