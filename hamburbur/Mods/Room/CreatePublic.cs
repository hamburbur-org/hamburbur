using System;
using System.Threading.Tasks;
using GorillaGameModes;
using GorillaNetworking;
using GorillaTagScripts;
using hamburbur.Managers;
using hamburbur.Mod_Backend;
using Oculus.Platform;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace hamburbur.Mods.Room;

[hamburburmod(                "Create Public",      "Creates a public room so you have master", ButtonType.Fixed,
        AccessSetting.Public, EnabledType.Disabled, 0)]
public class CreatePublic : hamburburmod
{
    protected override void Pressed() => _ = CreatePublicRoom();

    private async static Task<bool> CreatePublicRoom()
    {
        NetworkSystem           network    = NetworkSystem.Instance;
        PhotonNetworkController controller = PhotonNetworkController.Instance;
        GorillaComputer         computer   = GorillaComputer.instance;

        if (network.netState != NetSystemState.Idle && network.netState != NetSystemState.InGame)
            return false;

        GorillaNetworkJoinTrigger trigger = null;

        if (network.InRoom)
            trigger = computer.GetJoinTriggerFromFullGameModeString(network.GameModeString);

        if (!trigger && VRRig.LocalRig.zoneEntity)
        {
            string zone = VRRig.LocalRig.zoneEntity.currentZone.GetName();
            trigger = computer.GetJoinTriggerForZone(zone);
        }

        if (!trigger)
        {
            NotificationManager.SendNotification("<color=red>Error</color>","Could not find a valid network trigger to use for room creation", 6f, true, true);
            return false;
        }

        string gameMode = trigger.GetFullDesiredGameModeString();

        if (network.InRoom && network.GameModeString.StartsWith(trigger.networkZone, StringComparison.OrdinalIgnoreCase))
            gameMode = network.GameModeString;
        
        RoomConfig config = RoomConfig.AnyPublicConfig();

        config.MaxPlayers = trigger.GetRoomSize(false);

        config.CustomProps = new Hashtable
        {
                { "gameMode", gameMode },
                { "platform", PhotonNetworkController.Instance.platformTag },
                { "queueName", computer.currentQueue },
                { "language", LocalisationManager.CurrentLanguage.ToString() },
                { "fan_club", "false" },
        };

        config.SearchFilter = new Hashtable
        {
                { Constants.HamburburUrl,
                        Guid.NewGuid().ToString("N") },
        };
        
        computer.allowedMapsToJoin = trigger.myCollider.myAllowedMapsToJoin;
        controller.currentJoinTrigger = trigger;

        NetJoinResult result = await network.ConnectToRoom(null, config);

        return result == NetJoinResult.FallbackCreated;
    }
}