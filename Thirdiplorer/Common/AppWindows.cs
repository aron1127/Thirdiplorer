using System.Windows;

namespace Thirdiplorer.Common
{
    /// <summary>안내창·미리보기창의 Owner로 쓸 본 창을 찾는다. 상태를 들지 않는 도우미다.</summary>
    internal static class AppWindows
    {
        /// <summary>
        /// 본 창. 앱이 아직 없거나 창을 만들기 전이면 null이다
        /// (<c>Window.Owner</c>에 null을 넣는 것은 "소유자 없음"이라 그대로 넘겨도 된다).
        /// </summary>
        public static Window? Owner
        {
            get
            {
                Window? main = Application.Current != null ? Application.Current.MainWindow : null;

                // 본 창이 아직 보인 적이 없으면 Owner로 삼을 수 없다(InvalidOperationException).
                return main != null && main.IsLoaded ? main : null;
            }
        }
    }
}
