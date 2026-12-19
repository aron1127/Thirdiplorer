using System;
using System.IO;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 디렉터리 정션·심볼릭 링크 판정. 폴더를 재귀로 훑는 검색과 폴더 복사가 함께 쓴다.
    /// </summary>
    internal static class DirectoryLinks
    {
        /// <summary>
        /// 정션·심볼릭 링크인지.
        ///
        /// 이것을 따라 들어가면 자기 조상을 가리키는 링크에서 재귀가 끝나지 않고,
        /// <c>StackOverflowException</c>은 catch로 잡을 수 없어 프로세스가 그 자리에서 죽는다.
        /// 그래서 <b>속성을 읽지 못했을 때도 true</b>(따라 들어가지 않는다)로 답한다.
        /// </summary>
        public static bool IsReparsePoint(string path)
        {
            try
            {
                return File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
            }
            catch (Exception ex)
            {
                AppLog.Trace(ex);

                return true;
            }
        }
    }
}
