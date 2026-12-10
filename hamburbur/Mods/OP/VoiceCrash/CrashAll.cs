using hamburbur.Mod_Backend;
using Photon.Pun;
using Photon.Realtime;

namespace hamburbur.Mods.OP.VoiceCrash;

[hamburburmod("Crash All", "Crash everyone in your room", ButtonType.Fixed, AccessSetting.Public, EnabledType.Disabled, 0)]
public class CrashAll : hamburburmod
{
    protected override void Pressed()
    {
        foreach (Player player in PhotonNetwork.PlayerListOthers)
            CrashManager.CrashPlayer(player);
    }
}