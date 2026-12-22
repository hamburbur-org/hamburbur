using System.Collections.Generic;
using System.Linq;
using ExitGames.Client.Photon;
using hamburbur.Libs;
using hamburbur.Managers;
using hamburbur.Mod_Backend;
using hamburbur.Tools;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace hamburbur.Mods.Misc;

[hamburburmod("Block Gun", "Be able to remotely banish someone from the earth", ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled, 0)]
public class BlockGun : hamburburmod
{
    private readonly Dictionary<int, BlockedRig> blocked = new();

    private readonly GunLib gunLib = new() { ShouldFollow = true, };
    private          float  nextRefresh;

    private        Photon.Realtime.Room room;
    private        bool                 wasShooting;
    private static BlockGun             Instance { get; set; }

    protected override void Start() => gunLib.Start();

    protected override void OnEnable()
    {
        Instance                    =  this;
        room                        =  PhotonNetwork.CurrentRoom;
        VRRigCache.OnRigDeactivated += OnRigDeactivated;
    }

    protected override void OnDisable()
    {
        Instance                    =  null;
        VRRigCache.OnRigDeactivated -= OnRigDeactivated;
        Clear();
        room = null;
        gunLib.OnDisable();
    }

    protected override void LateUpdate()
    {
        if (!ReferenceEquals(room, PhotonNetwork.CurrentRoom))
        {
            Clear();
            room = PhotonNetwork.CurrentRoom;
        }

        if (blocked.Count > 0 && Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.25f;
            foreach (BlockedRig target in blocked.Values)
                target.Refresh();
        }

        gunLib.LateUpdate();
        bool pressed = gunLib.IsShooting && !wasShooting;
        wasShooting = gunLib.IsShooting;

        VRRig rig = gunLib.ChosenRig;

        if (!pressed || room == null || !rig || rig == VRRig.LocalRig || !rig.rigContainer)
            return;

        NetPlayer player = rig.Creator;

        if (player == null || player.IsNull || !player.IsValid || player.IsLocal || player.ActorNumber <= 0)
            return;

        int actor = player.ActorNumber;
        if (blocked.Remove(actor, out BlockedRig previous))
        {
            previous.Restore();
            Notify($"Unblocked player {actor}");

            return;
        }

        BlockedRig targetRig = new(rig.rigContainer);
        blocked.Add(actor, targetRig);
        targetRig.Refresh();
        Notify($"Blocked player {actor}");
    }

    private static void Notify(string message) =>
            NotificationManager.SendNotification("<color=yellow>Player</color>", message, 3f, true, true);

    private void OnRigDeactivated(RigContainer container)
    {
        foreach (KeyValuePair<int, BlockedRig> entry in blocked.Where(entry => entry.Value.Container == container))
        {
            blocked.Remove(entry.Key);
            entry.Value.Restore();

            return;
        }
    }

    private void Clear()
    {
        wasShooting = false;
        foreach (BlockedRig target in blocked.Values)
            target.Restore();

        blocked.Clear();
    }

    [HarmonyPatch(typeof(PhotonNetwork), "ExecuteRpc", typeof(Hashtable), typeof(Player))]
    private static class IncomingRpcPatch
    {
        private static bool Prefix(Player __1)
        {
            if (Instance == null || __1 == null || __1.IsLocal ||
                !ReferenceEquals(Instance.room, PhotonNetwork.CurrentRoom))
                return true;

            return !Instance.blocked.ContainsKey(__1.ActorNumber);
        }
    }

    private sealed class BlockedRig(RigContainer container)
    {
        private const    RigContainer.MuteReason BlockMute = (RigContainer.MuteReason)(1 << 20);
        private const    float                   Alpha     = 0.1f;
        private readonly HashSet<Renderer>       hidden    = [];

        private readonly List<Renderer> renderers = [];

        private SkinnedMeshRenderer ghost;
        private Material            material;

        public RigContainer Container { get; } = container;

        public void Refresh()
        {
            if (!Container || !Container.Rig)
                return;

            Container.SetMuted(BlockMute, true);
            VRRig               rig  = Container.Rig;
            SkinnedMeshRenderer skin = rig.mainSkin;

            if (!skin || !skin.sharedMesh)
                return;

            if (!ghost)
            {
                Shader shader = Shaders.SpritesDefaultShader;
                material = new Material(shader);
                GameObject body = new("Blocked Player") { layer = skin.gameObject.layer, };
                body.transform.SetParent(skin.transform, false);
                ghost                   = body.AddComponent<SkinnedMeshRenderer>();
                ghost.shadowCastingMode = ShadowCastingMode.Off;
                ghost.receiveShadows    = false;
            }

            Color tint = rig.playerColor;
            tint.a         = Alpha;
            material.color = tint;

            if (ghost.sharedMesh != skin.sharedMesh)
            {
                ghost.sharedMesh  = skin.sharedMesh;
                ghost.bones       = skin.bones;
                ghost.rootBone    = skin.rootBone;
                ghost.localBounds = skin.localBounds;

                Material[] slots = new Material[skin.sharedMesh.subMeshCount];
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = material;

                ghost.sharedMaterials = slots;
            }

            rig.GetComponentsInChildren(true, renderers);
            foreach (Renderer r in renderers.Where(r => r && r != ghost && !r.forceRenderingOff))
            {
                hidden.Add(r);
                r.forceRenderingOff = true;
            }

            hidden.RemoveWhere(ReleaseDetached);
        }

        private bool ReleaseDetached(Renderer renderer)
        {
            if (!renderer)
                return true;

            if (renderer.transform.IsChildOf(Container.Rig.transform))
                return false;

            renderer.forceRenderingOff = false;

            return true;
        }

        public void Restore()
        {
            foreach (Renderer renderer in hidden.Where(renderer => renderer))
                renderer.forceRenderingOff = false;

            hidden.Clear();

            if (ghost)
            {
                ghost.enabled = false;
                Object.Destroy(ghost.gameObject);
            }

            if (material)
                Object.Destroy(material);

            if (Container)
                Container.SetMuted(BlockMute, false);
        }
    }
}