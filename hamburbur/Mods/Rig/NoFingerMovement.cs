using hamburbur.Mod_Backend;
using hamburbur.Tools;
using HarmonyLib;

namespace hamburbur.Mods.Rig;

[hamburburmod("No Finger Movement", "Prevents the fingers on your rig from moving", ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled, 0)]
public class NoFingerMovement : hamburburmod
{
    public static bool isEnabled;
    
    protected override void OnEnable() => isEnabled = true;
    protected override void OnDisable() => isEnabled = false;
}

[HarmonyPatch(typeof(VRRig), nameof(VRRig.PostTick))]
public static class NoFingerPatch 
{
    private static void Postfix(VRRig __instance)
    {
        if (!NoFingerMovement.isEnabled || !__instance.IsLocalRig())
            return;
        
        FreezeFinger(__instance.leftThumb);
        FreezeFinger(__instance.rightThumb);
        FreezeFinger(__instance.leftIndex);
        FreezeFinger(__instance.rightIndex);
        FreezeFinger(__instance.leftMiddle);
        FreezeFinger(__instance.rightMiddle);
    }
    
    private static void FreezeFinger(VRMap finger)
    {
        finger.calcT = 0f;
        finger.LerpFinger(1f, false);
    }
}