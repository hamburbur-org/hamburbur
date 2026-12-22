using HarmonyLib;

namespace hamburbur.Patches;

[HarmonyPatch(typeof(VRRigSerializer), nameof(VRRigSerializer.PlayHandTapShared))]
public class AntiJmanSoundsPatch
{
    public static bool Enabled = false;

    private static bool Prefix(int soundIndex) => !Enabled || soundIndex is not (336 or 337 or 338);
}