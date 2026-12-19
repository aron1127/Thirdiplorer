namespace Thirdiplorer.Models
{
    /// <summary>복사·이동 · FTP 전송이 어디까지 갔는지. 화면 왼쪽 아래 표시줄과 진행 막대에 쓰인다.</summary>
    public struct TransferProgress
    {
        /// <summary>끝난 항목 수(대기 목록의 줄 단위).</summary>
        public int Completed { get; set; }

        /// <summary>전체 항목 수.</summary>
        public int Total { get; set; }

        /// <summary>지금 쓰고 있는 파일 이름. 폴더를 옮기는 중이면 그 안의 파일 이름이다.</summary>
        public string CurrentName { get; set; }

        /// <summary>지금 쓰고 있는 파일에서 여기까지 쓴 바이트.</summary>
        public long BytesCompleted { get; set; }

        /// <summary>
        /// 그 파일의 전체 바이트(대체 데이터 스트림 포함).
        /// 0이면 아직 모르는 것이라 백분율을 보이지 않는다.
        /// </summary>
        public long BytesTotal { get; set; }

        /// <summary>작업 전체에서 여기까지 옮긴 바이트(끝난 파일들 + 지금 파일).</summary>
        public long OverallBytesCompleted { get; set; }

        /// <summary>
        /// 작업 전체의 바이트. 0이면 재지 않은 것이다(같은 드라이브 안의 이동은 이름만 바꾸므로 잴 필요가 없다).
        /// </summary>
        public long OverallBytesTotal { get; set; }

        /// <summary>
        /// 작업 전체의 진행률(0~1). 전체 바이트를 알면 바이트 기준, 모르면 끝난 항목 수 기준이다 —
        /// 큰 파일 하나와 작은 파일 백 개가 섞여 있어도 막대가 고르게 나아가게 하려면 바이트로 재야 한다.
        /// </summary>
        public double Fraction
        {
            get
            {
                if (OverallBytesTotal > 0)
                    return Clamp((double)OverallBytesCompleted / OverallBytesTotal);

                return Total > 0 ? Clamp((double)Completed / Total) : 0;
            }
        }

        private static double Clamp(double value)
        {
            return value < 0 ? 0 : value > 1 ? 1 : value;
        }
    }
}
