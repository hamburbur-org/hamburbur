using System.Collections.Generic;
using GorillaLocomotion;
using hamburbur.Mod_Backend;
using hamburbur.Tools;
using UnityEngine;

namespace hamburbur.Mods.OP;

[hamburburmod("Crash On Touch [M]", "Crash someone when your hands touches them, Master Only", ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled, 0)]
public class MasterCrashOnTouch : hamburburmod
{
    private static readonly Collider[]  handOverlaps   = new Collider[30];
    private readonly        List<VRRig> crashedPlayers = [];

    protected override void Update()
    {
        VRRig touchedRig = GetTouchedRig(true) ?? GetTouchedRig(false);
        
        if (touchedRig && !crashedPlayers.Contains(touchedRig))
        {
            MasterCrashGun.Crash(touchedRig.GetPhotonPlayer().ActorNumber);
            crashedPlayers.Add(touchedRig);
        }
    }

    private static VRRig GetTouchedRig(bool isLeftHand)
    {
        GTPlayer player = GTPlayer.Instance;

        int count = Physics.OverlapSphereNonAlloc(
                player.GetHandFollower(isLeftHand).position,
                0.03f * player.scale,
                handOverlaps,
                UnityLayer.GorillaTagCollider.ToLayerMask(),
                QueryTriggerInteraction.Collide);

        for (int i = 0; i < count; i++)
        {
            VRRig rig = handOverlaps[i].GetComponentInParent<VRRig>();

            if (rig && rig != VRRig.LocalRig)
                return rig;
        }

        return null;
    }
}