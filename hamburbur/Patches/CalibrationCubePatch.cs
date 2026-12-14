using GorillaNetworking;
using HarmonyLib;

namespace hamburbur.Patches;

[HarmonyPatch(typeof(CalibrationCube), nameof(CalibrationCube.OnCollisionExit))]
public class CalibrationCubePatch
{
    private static bool Prefix()
    {
        GorillaComputer.instance?.includeUpdatedServerSynchTest = 0;
        
        return false;
    }
}