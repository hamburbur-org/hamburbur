using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ExitGames.Client.Photon;
using hamburbur.Libs;
using hamburbur.Mod_Backend;
using hamburbur.Tools;
using Photon.Realtime;
using Photon.Voice;
using Photon.Voice.PUN;

namespace hamburbur.Mods.OP;

[hamburburmod("Deafen Player (30s ish)", "Deafens a player for around 30 seconds, we cannot hear them speak, they cannot hear anyone else speak", ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled, 0)]
public class DeafenPlayer : hamburburmod
{
    private static readonly byte[] Evil   = [4, 0, 0,];
    private readonly        GunLib gunLib = new() { ShouldFollow = true, };

    private bool wasShooting;

    protected override void Start() => gunLib.Start();

    protected override void LateUpdate()
    {
        gunLib.LateUpdate();

        if (!gunLib.IsShooting || gunLib.ChosenRig == null)
        {
            wasShooting = false;

            return;
        }

        if (wasShooting)
            return;

        wasShooting = true;

        Mute(gunLib.ChosenRig.GetNetPlayer().ActorNumber);
    }

    private static int Mute(int actorNumber, int events = 3000)
    {
        PhotonVoiceNetwork net = PhotonVoiceNetwork.Instance;

        if (net == null) return -1;
        LoadBalancingTransport client = net.Client;

        if (client is not { InRoom: true, } || client.CurrentRoom == null) return -2;

        int voiceActor = ResolveVoiceActor(actorNumber);

        if (voiceActor == 0) return -3;

        return Send(client, [voiceActor,], events);
    }

    private static int Send(LoadBalancingTransport client, int[] voiceActors, int events)
    {
        if (events < 1) return 0;
        RaiseEventOptions raise = new()
                { TargetActors = voiceActors, };

        SendOptions send = new()
                { Reliability = false, };

        int sent = 0;
        for (int i = 0; i < events; i++)
            if (client.LoadBalancingPeer.OpRaiseEvent(203, Evil, raise, send))
                sent++;

        return sent;
    }

    private static int ResolveVoiceActor(int actorNumber)
    {
        if (actorNumber <= 0) return 0;

        PhotonVoiceNetwork net = PhotonVoiceNetwork.Instance;

        if (net == null) return 0;
        LoadBalancingTransport client = net.Client;

        if (client?.CurrentRoom == null) return 0;

        HashSet<int> live = [];
        foreach (Player p in client.CurrentRoom.Players.Values) live.Add(p.ActorNumber);

        VoiceClient voiceClient = client.VoiceClient;
        if (voiceClient != null)
        {
            FieldInfo field = voiceClient.GetType().GetField("remoteVoices",
                    BindingFlags.NonPublic | BindingFlags.Instance);

            IDictionary byPlayer = field == null ? null : field.GetValue(voiceClient) as IDictionary;
            if (byPlayer != null)
            {
                foreach (DictionaryEntry entry in byPlayer)
                {
                    int voiceActor;
                    try { voiceActor = Convert.ToInt32(entry.Key); }
                    catch { continue; }

                    if (!live.Contains(voiceActor)) continue;
                    IDictionary voices = entry.Value as IDictionary;

                    if (voices == null) continue;

                    foreach (DictionaryEntry voice in voices)
                    {
                        object remote = voice.Value;

                        if (remote == null) continue;
                        PropertyInfo infoProperty = remote.GetType().GetProperty("Info",
                                BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);

                        if (infoProperty == null) continue;
                        object info = infoProperty.GetValue(remote);

                        if (info == null) continue;
                        PropertyInfo userDataProperty = info.GetType().GetProperty("UserData");
                        object       userData         = userDataProperty == null ? null : userDataProperty.GetValue(info);

                        if (userData is not int data) continue;

                        if (data / 1000 == actorNumber) return voiceActor;
                    }
                }
            }
        }

        return live.Contains(actorNumber) ? actorNumber : 0;
    }

    protected override void OnDisable()
    {
        gunLib.OnDisable();
        wasShooting = false;
    }
}