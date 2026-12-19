using Thirdiplorer.Services.Settings;

namespace Thirdiplorer.Services.Abstractions
{
    /// <summary>설정을 읽고 쓰는 곳.</summary>
    public interface ISettingsStore
    {
        /// <summary>저장된 설정. 저장된 것이 없거나 읽을 수 없으면 기본값을 돌려준다(예외를 던지지 않는다).</summary>
        SettingsData Load();

        /// <summary>설정을 저장한다. 실패하면 기록만 하고 넘어간다 — 앱 종료를 막지 않기 위해서다.</summary>
        void Save(SettingsData data);
    }
}
