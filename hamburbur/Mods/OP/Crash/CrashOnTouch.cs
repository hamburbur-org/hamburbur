using GorillaLocomotion;
using hamburbur.Mod_Backend;
using hamburbur.Tools;
using UnityEngine;

namespace hamburbur.Mods.OP.Crash;

[hamburburmod("Crash On Touch", "Crash people when you touch them", ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled, 0)]
public class CrashOnTouch : hamburburmod
{
    private static readonly Collider[] handOverlaps = new Collider[30];

    protected override void Update()
    {
        VRRig touchedRig = GetTouchedRig(true) ?? GetTouchedRig(false);
        
        if (touchedRig && !CrashManager.Crashed.Contains(touchedRig.GetNetPlayer().ActorNumber))
            CrashManager.CrashPlayer(touchedRig.GetPhotonPlayer());
            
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