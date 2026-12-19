using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Thirdiplorer.ViewModels
{
    /// <summary>
    /// 창 아래 표시줄의 왼쪽 문구. 세 가지가 한 자리를 나눠 쓴다.
    /// <list type="bullet">
    /// <item>평소 문구 — 목록의 항목 수("12 Items"). 파일 목록이 목록을 바꿀 때마다 정한다(<see cref="SetIdleText"/>).</item>
    /// <item>진행 문구 — 복사 · 이동 · 삭제 · FTP 전송이 도는 동안(<see cref="ShowProgress"/> → <see cref="ClearProgress"/>).</item>
    /// <item>알림 — 성공 · 안내를 잠깐 띄운다(<see cref="ShowNotice"/>). 모달 창으로 흐름을 끊지 않을 일에 쓴다.</item>
    /// </list>
    /// 파일 목록 · 파일 조작 · FTP가 함께 쓰므로 어느 한 ViewModel에 두지 않고 따로 둔다.
    /// </summary>
    public sealed partial class StatusViewModel : ObservableObject
    {
        /// <summary><see cref="ShowNotice"/> 문구가 표시줄에 머무는 시간.</summary>
        private static readonly TimeSpan NoticeDuration = TimeSpan.FromSeconds(3);

        /// <summary>진행 문구도 알림도 없을 때 보일 문구.</summary>
        private string _idleText = string.Empty;

        /// <summary>잠깐 띄운 알림. 그 사이 목록을 다시 읽어도 평소 문구 대신 이것을 보인다.</summary>
        private string? _notice;

        /// <summary>알림의 세대 번호. 알림이 겹치면 앞의 것의 지우기가 뒤의 것을 지우지 않게 한다.</summary>
        private int _noticeVersion;

        /// <summary>표시줄에 보이는 문구.</summary>
        [ObservableProperty]
        private string _text = string.Empty;

        /// <summary>
        /// 평소 문구를 바꾸고 표시줄을 그것(알림이 떠 있으면 알림)으로 되돌린다.
        /// 목록을 갈아 끼운 직후에 부른다 — 진행 문구가 떠 있었어도 걷힌다(다음 진행 보고가 다시 쓴다).
        /// </summary>
        public void SetIdleText(string text)
        {
            _idleText = text;

            ClearProgress();
        }

        /// <summary>
        /// 진행 막대를 보일지. 얼마나 됐는지 아는 작업(복사 · 이동 · FTP 전송)에서만 참이다 —
        /// "휴지통으로 보내는 중"처럼 양을 모르는 작업은 문구만 보인다.
        /// </summary>
        [ObservableProperty]
        private bool _hasProgressBar;

        /// <summary>진행률(0~1). <see cref="HasProgressBar"/>가 참일 때만 뜻이 있다.</summary>
        [ObservableProperty]
        private double _progressFraction;

        /// <summary>진행 문구를 띄운다("복사 중 3/10  photo.jpg  42%").</summary>
        /// <param name="fraction">작업 전체의 진행률(0~1). 알면 진행 막대도 함께 보인다. 모르면 null.</param>
        public void ShowProgress(string text, double? fraction = null)
        {
            Text = text;
            HasProgressBar = fraction.HasValue;

            if (fraction.HasValue)
                ProgressFraction = Math.Clamp(fraction.Value, 0.0, 1.0);
        }

        /// <summary>진행 문구와 막대를 걷는다. 알림이 떠 있으면 알림, 아니면 평소 문구가 보인다.</summary>
        public void ClearProgress()
        {
            Text = _notice ?? _idleText;
            HasProgressBar = false;
        }

        /// <summary>
        /// 성공 · 안내 문구를 잠깐 띄운다(실패와 확인은 여전히 안내창이다). 곧이어 목록을 다시 읽어도 사라지지 않는다.
        /// </summary>
        public void ShowNotice(string text)
        {
            int version = ++_noticeVersion;

            _notice = text;
            Text = text;

            _ = ClearNoticeLaterAsync(version, text);
        }

        private async Task ClearNoticeLaterAsync(int version, string text)
        {
            await Task.Delay(NoticeDuration);

            if (version != _noticeVersion)
                return;

            _notice = null;

            // 그 사이 진행 문구 등으로 바뀌었으면 그것을 지우지 않는다.
            if (Text == text)
                ClearProgress();
        }
    }
}
