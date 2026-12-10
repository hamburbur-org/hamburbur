using System.Collections.Generic;
using System.Linq;
using Photon.Realtime;
using Photon.Voice.PUN;
using UnityEngine;

namespace hamburbur.Mods.OP.VoiceCrash;

public class CrashManager : MonoBehaviour
{
    public static readonly List<int>    Crashing = [];
    public static readonly List<int>    Crashed  = [];
    public static readonly List<Crashy> crashers = [];

    public void Update()
    {
        foreach (Crashy crasher in crashers)
        {
            crasher.Update();

            if (!crasher.done)
                continue;

            Crashing.Remove(crasher.TargetGameActor);
            Crashed.Add(crasher.TargetGameActor);
        }

        crashers.RemoveAll(item => item.done);
    }

    public static void CrashPlayer(Player player)
    {
        int    actorNumber      = player.ActorNumber;
        string text             = (string)player.CustomProperties["mothershipId"];
        int    targetVoiceActor = -6060;
        foreach (KeyValuePair<int, Player> player2 in PhotonVoiceNetwork.Instance.Client.CurrentRoom.Players.Where(player2 => player2.Value.UserId == text))
            targetVoiceActor = player2.Value.ActorNumber;

        Crashing.Add(actorNumber);
        Crashy crashy = new()
        {
                TargetGameActor   = actorNumber,
                TargetVoiceActor  = targetVoiceActor,
                TargetVoiceUserId = text,
                RunOutRoom        = false,
        };

        crashy.Execute();
        crashers.Add(crashy);
    }

    public static void CrashRoom(string code)
    {
        Crashy crashy = new()
        {
                TargetVoiceUserId = code,
                RunOutRoom        = true,
        };

        crashy.Execute();
        crashers.Add(crashy);
    }
}