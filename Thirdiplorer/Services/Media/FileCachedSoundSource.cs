using System.IO;
using CSCore;
using CSCore.Streams;

namespace Thirdiplorer.Services.Media
{
    /// <summary>큰 소리 파일을 메모리 대신 임시 파일에 캐시한다(되감기가 가능하도록).</summary>
    public sealed class FileCachedSoundSource : CachedSoundSource
    {
        // CreateStream이 채운다. 그 전에 Dispose가 돌면 File.Exists("")가 false라 아무 일도 하지 않는다.
        private string _filename = string.Empty;

        public FileCachedSoundSource(IWaveSource source) : base(source)
        {
        }

        protected override Stream CreateStream()
        {
            // 사용자 임시 폴더에 만들고, 닫힐 때 지워지게 한다.
            _filename = Path.GetTempFileName();
            return new FileStream(_filename, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (File.Exists(_filename))
            {
                File.Delete(_filename);
            }
        }
    }
}
