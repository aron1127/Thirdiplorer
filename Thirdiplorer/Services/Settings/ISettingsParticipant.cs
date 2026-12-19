namespace Thirdiplorer.Services.Settings
{
    /// <summary>
    /// 설정 파일에 자기 몫을 싣고 내리는 것(화면의 ViewModel들). 저장할 때는 저마다 <see cref="SettingsData"/>에
    /// 자기 값을 채우고, 켤 때는 거기서 되돌려 받는다. 저장할 것이 새로 생기면 이것을 구현해 목록에 올리기만 하면 된다.
    /// </summary>
    public interface ISettingsParticipant
    {
        /// <summary>저장된 값을 되돌린다. 창을 띄우기 전에 한 번 불린다.</summary>
        void Restore(SettingsData data);

        /// <summary>지금 값을 <paramref name="data"/>에 채운다.</summary>
        void Capture(SettingsData data);
    }
}
