using System.Collections.Generic;
using System.Reflection;
using ExitGames.Client.Photon;
using hamburbur.Managers;
using hamburbur.Mod_Backend;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using Unity.Jobs;
using UnityEngine;

namespace hamburbur.Mods.Rig;

[hamburburmod("Legs Not Arms", "Give you networked legs",
        ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled, 0)]
public class LegsNotArms : hamburburmod, IInRoomCallbacks, IMatchmakingCallbacks, IConnectionCallbacks
{
    private const string PropertyName    = "LegsNotArms";
    private const string Version         = "2.0.0";
    private const float  ShoulderOffset  = -0.3f;
    private const float  ForearmLength   = 0.3816895f;

    private static LegsNotArms instance;

    private static readonly MethodInfo ikUpdateMethod =
            AccessTools.Method(typeof(GorillaIKMgr), nameof(GorillaIKMgr.LateUpdate));

    private static readonly MethodInfo ikPostfixMethod =
            AccessTools.Method(typeof(LegsNotArms), nameof(AfterIKUpdate));
    
    private readonly Dictionary<VRRig, RigBones> leggyRigs = new();

    protected override void OnEnable()
    {
        instance = this;

        if (!PatchManager.Patch(ikUpdateMethod, postfix: new HarmonyMethod(ikPostfixMethod)))
            return;

        VRRigCache.OnPostInitialize += RefreshRigs;
        VRRigCache.OnRigActivated   += OnRigActivated;
        VRRigCache.OnRigDeactivated += OnRigDeactivated;

        PhotonNetwork.AddCallbackTarget(this);

        SetNetworkProperty(true);
        RefreshRigs();
    }

    protected override void OnDisable()
    {
        instance = null;

        PatchManager.Unpatch(ikUpdateMethod, ikPostfixMethod);

        VRRigCache.OnPostInitialize -= RefreshRigs;
        VRRigCache.OnRigActivated   -= OnRigActivated;
        VRRigCache.OnRigDeactivated -= OnRigDeactivated;

        PhotonNetwork.RemoveCallbackTarget(this);

        SetNetworkProperty(false);

        foreach (RigBones bones in leggyRigs.Values)
            bones.Restore();

        leggyRigs.Clear();
    }

    protected override void Update()
    {
        VRRig rig = VRRig.LocalRig;

        if (rig && !leggyRigs.ContainsKey(rig))
            RefreshRig(rig);
    }

    #region Rig Management

    private void OnRigActivated(RigContainer container)
    {
        if (container)
            RefreshRig(container.Rig);
    }

    private void OnRigDeactivated(RigContainer container)
    {
        if (container)
            RestoreRig(container.Rig);
    }

    private void RefreshRigs()
    {
        RefreshRig(VRRig.LocalRig);

        foreach (VRRig rig in VRRigCache.ActiveRigs)
            RefreshRig(rig);
    }

    private void RefreshPlayer(Player player)
    {
        if (player == null || player.IsLocal)
            return;

        foreach (VRRig rig in VRRigCache.ActiveRigs)
        {
            if (!rig || rig.isLocal)
                continue;

            if (rig.Creator is not PunNetPlayer netPlayer ||
                netPlayer.PlayerRef != player)
                continue;

            RefreshRig(rig);
            return;
        }
    }

    private void RefreshRig(VRRig rig)
    {
        if (!rig)
            return;

        if (!rig.isOfflineVRRig && !IsLeggyPerson(rig.Creator))
        {
            RestoreRig(rig);
            return;
        }

        if (leggyRigs.TryGetValue(rig, out RigBones bones))
        {
            bones.Apply();
            return;
        }

        if (!RigBones.TryCreate(rig, out bones))
            return;

        bones.Apply();
        leggyRigs.Add(rig, bones);
    }

    private void RestoreRig(VRRig rig)
    {
        if (ReferenceEquals(rig, null) ||
            !leggyRigs.TryGetValue(rig, out RigBones bones))
            return;

        bones.Restore();
        leggyRigs.Remove(rig);
    }

    private static void AfterIKUpdate(ref JobHandle ___jobXformHandle)
    {
        if (instance == null || instance.leggyRigs.Count == 0)
            return;

        ___jobXformHandle.Complete();

        foreach (RigBones bones in instance.leggyRigs.Values)
            bones.AlignHands();
    }

    #endregion

    #region Networking

    private static void SetNetworkProperty(bool enabled) =>
            PhotonNetwork.LocalPlayer?.SetCustomProperties(new Hashtable
            {
                    { PropertyName, enabled ? Version : null },
            });

    private static bool IsLeggyPerson(NetPlayer player) =>
            player is PunNetPlayer { PlayerRef: not null, } punPlayer                         &&
            punPlayer.PlayerRef.CustomProperties.TryGetValue(PropertyName, out object value) &&
            value is string version                                                          &&
            !string.IsNullOrEmpty(version);

    void IConnectionCallbacks.OnConnectedToMaster()
    {
        if (instance == this)
            SetNetworkProperty(true);
    }

    void IMatchmakingCallbacks.OnJoinedRoom()
    {
        if (instance != this)
            return;

        SetNetworkProperty(true);
        RefreshRigs();
    }

    void IInRoomCallbacks.OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
    {
        if (instance != this || !changedProps.ContainsKey(PropertyName))
            return;

        RefreshPlayer(targetPlayer);
    }

    void IInRoomCallbacks.OnPlayerEnteredRoom(Player newPlayer)
    {
        if (instance == this)
            RefreshPlayer(newPlayer);
    }
    
    void IInRoomCallbacks.OnPlayerLeftRoom(Player otherPlayer) { }
    void IInRoomCallbacks.OnRoomPropertiesUpdate(Hashtable propertiesThatChanged) { }
    void IInRoomCallbacks.OnMasterClientSwitched(Player newMasterClient) { }

    void IConnectionCallbacks.OnConnected() { }
    void IConnectionCallbacks.OnDisconnected(DisconnectCause cause) { }
    void IConnectionCallbacks.OnRegionListReceived(RegionHandler regionHandler) { }
    void IConnectionCallbacks.OnCustomAuthenticationResponse(Dictionary<string, object> data) { }
    void IConnectionCallbacks.OnCustomAuthenticationFailed(string debugMessage) { }

    void IMatchmakingCallbacks.OnFriendListUpdate(List<FriendInfo> friendList)      { }
    void IMatchmakingCallbacks.OnCreatedRoom()                                      { }
    void IMatchmakingCallbacks.OnCreateRoomFailed(short returnCode, string message) { }
    void IMatchmakingCallbacks.OnJoinRoomFailed(short   returnCode, string message) { }
    void IMatchmakingCallbacks.OnJoinRandomFailed(short returnCode, string message) { }
    void IMatchmakingCallbacks.OnPreLeavingRoom() { }
    void IMatchmakingCallbacks.OnLeftRoom()       { }

    #endregion

    private sealed class RigBones
    {
        private readonly Transform leftShoulder;
        private readonly Transform rightShoulder;

        private readonly Transform leftLowerArm;
        private readonly Transform rightLowerArm;

        private readonly Transform leftHand;
        private readonly Transform rightHand;

        private readonly float originalLeftY;
        private readonly float originalRightY;

        private RigBones(GorillaIK ik)
        {
            leftShoulder  = ik.leftUpperArm.parent;
            rightShoulder = ik.rightUpperArm.parent;

            leftLowerArm  = ik.leftLowerArm;
            rightLowerArm = ik.rightLowerArm;

            leftHand      = ik.leftHand;
            rightHand     = ik.rightHand;

            originalLeftY  = leftShoulder.localPosition.y;
            originalRightY = rightShoulder.localPosition.y;
        }

        public static bool TryCreate(VRRig rig, out RigBones bones)
        {
            bones = null;

            if (!rig.TryGetComponent(out GorillaIK ik))
                return false;

            if (!ik.leftUpperArm        || !ik.rightUpperArm ||
                !ik.leftLowerArm        || !ik.rightLowerArm ||
                !ik.leftHand            || !ik.rightHand ||
                !ik.leftUpperArm.parent || !ik.rightUpperArm.parent)
                return false;

            bones = new RigBones(ik);
            return true;
        }

        public void Apply()
        {
            SetY(leftShoulder,  originalLeftY  + ShoulderOffset);
            SetY(rightShoulder, originalRightY + ShoulderOffset);
        }

        public void Restore()
        {
            SetY(leftShoulder,  originalLeftY);
            SetY(rightShoulder, originalRightY);
        }

        public void AlignHands()
        {
            Vector3 offset = Vector3.up * ForearmLength;

            if (leftLowerArm && leftHand)
                leftHand.position = leftLowerArm.TransformPoint(offset);

            if (rightLowerArm && rightHand)
                rightHand.position = rightLowerArm.TransformPoint(offset);
        }

        private static void SetY(Transform bone, float y)
        {
            if (!bone)
                return;

            Vector3 position = bone.localPosition;
            position.y = y;
            bone.localPosition = position;
        }
    }
}