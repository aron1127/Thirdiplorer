using System;

namespace Thirdiplorer.Common
{
    /// <summary>
    /// 진행 보고를 솎아낸다. 파일 복사(<c>CopyFileEx</c>)와 FTP 전송의 콜백은 버퍼마다 — 초당 수백 번 — 오는데,
    /// 그대로 넘기면 <see cref="Progress{T}"/>가 보고마다 UI 스레드에 Post해 UI 큐가 넘친다.
    /// 정한 간격에 하나만 지나가게 한다. 전송을 수행하는 스레드 하나에서만 부른다(스레드 안전하지 않다).
    /// </summary>
    internal sealed class ReportThrottle
    {
        /// <summary>보고 사이의 가장 짧은 간격. 사람 눈에는 충분히 부드럽다.</summary>
        public const int IntervalMilliseconds = 100;

        /// <summary>다음 보고를 보낼 수 있는 시각(<see cref="Environment.TickCount64"/>). 처음 것은 바로 지나간다.</summary>
        private long _nextTicks;

        /// <summary>지금 보고를 보내도 되는지. 참이면 다음 간격을 새로 잰다.</summary>
        /// <param name="force">간격과 상관없이 반드시 보낼 보고인지(항목이 바뀌었거나 다 끝난 순간).</param>
        public bool TryPass(bool force)
        {
            long now = Environment.TickCount64;

            if (!force && now < _nextTicks)
                return false;

            _nextTicks = now + IntervalMilliseconds;

            return true;
        }
    }
}
