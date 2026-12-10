using hamburbur.Managers;
using HarmonyLib;

namespace hamburbur.Patches;

[HarmonyPatch(typeof(GorillaMetaReport), nameof(GorillaMetaReport.OnMuteSanction))]
public class AutoModPatch
{
    public static bool Prefix(string muteNotification)
    {
        string   duration;
        string[] notificationParts = muteNotification.Split('|');
        
        if (notificationParts[2].Length > 0 && int.TryParse(notificationParts[2], out int result))
            duration = result / 60 + "Minutes";
        else
            duration = "Infinite";
        
        NotificationManager.SendNotification("<color=red>AutoMod</color>", "Blocked an attempted auto mute with the duration of " + duration, 5f, true, false);

        return false;
    }
}