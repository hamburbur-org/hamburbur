using System.Collections.Generic;
using hamburbur.Mod_Backend;
using hamburbur.Tools;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace hamburbur.Mods.Multiplayer;

[hamburburmod(                "Liquid Players",     "Makes people liquidly", ButtonType.Togglable,
        AccessSetting.Public, EnabledType.Disabled, 0)]
public class LiquidPlayers : hamburburmod
{
    private const int    BlobCount  = 8;

    private static readonly int StartID  = Shader.PropertyToID("_BlobStart");
    private static readonly int EndID    = Shader.PropertyToID("_BlobEnd");
    private static readonly int OriginID = Shader.PropertyToID("_Origin");
    private static readonly int MinID    = Shader.PropertyToID("_BoxMin");
    private static readonly int MaxID    = Shader.PropertyToID("_BoxMax");
    private static readonly int ScaleID  = Shader.PropertyToID("_RigScale");
    private static readonly int ColourID = Shader.PropertyToID("_LiquidColor");

    private readonly Dictionary<VRRig, LiquidRig> rigs = new();
    private          Material                     material;
    protected override void OnEnable()
    {
        Shader shader = Plugin.Instance.HamburburBundle.LoadAsset<Shader>("LiquidPlayers.shader");

        if (!shader || !shader.isSupported)
            return;

        material = new Material(shader)
        {
                enableInstancing = true,
        };

        RigUtils.OnRigLoaded   += CreateRig;
        RigUtils.OnRigUnloaded += RemoveRig;

        if (NetworkSystem.Instance)
        {
            foreach (VRRig rig in NetworkSystem.Instance.Rigs())
                CreateRig(rig);
        }
    }

    protected override void OnDisable()
    {
        RigUtils.OnRigLoaded   -= CreateRig;
        RigUtils.OnRigUnloaded -= RemoveRig;

        foreach (LiquidRig data in rigs.Values)
            DestroyRig(data);

        rigs.Clear();

        if (material)
            Object.Destroy(material);

        material = null;
    }

    protected override void LateUpdate()
    {
        foreach (KeyValuePair<VRRig, LiquidRig> entry in rigs)
            UpdateRig(entry.Key, entry.Value);
    }

    private void CreateRig(VRRig rig)
    {
        if (!material || !rig || rig.IsLocalRig() || rigs.ContainsKey(rig))
            return;

        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name = "Liquid Player";
        root.SetActive(false);

        Collider collider = root.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);

        MeshRenderer renderer = root.GetComponent<MeshRenderer>();
        renderer.sharedMaterial       = material;
        renderer.shadowCastingMode    = ShadowCastingMode.Off;
        renderer.receiveShadows       = false;
        renderer.lightProbeUsage      = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        rigs.Add(rig, new LiquidRig
        {
                Root     = root,
                Renderer = renderer,
                IK       = rig.GetComponent<GorillaIK>(),
        });
    }

    private void RemoveRig(VRRig rig)
    {
        if (ReferenceEquals(rig, null) || !rigs.TryGetValue(rig, out LiquidRig data))
            return;

        DestroyRig(data);
        rigs.Remove(rig);
    }

    private static void DestroyRig(LiquidRig data)
    {
        RestoreRenderers(data);

        if (!data.Root)
            return;

        data.Root.SetActive(false);
        Object.Destroy(data.Root);
    }

    private static void RestoreRenderers(LiquidRig data)
    {
        if (data.Body && data.OwnsBody)
            data.Body.forceRenderingOff = false;

        if (data.Face && data.OwnsFace)
            data.Face.forceRenderingOff = false;

        data.Body     = null;
        data.Face     = null;
        data.OwnsBody = false;
        data.OwnsFace = false;
    }

    private static void HideLiquid(LiquidRig data)
    {
        RestoreRenderers(data);
        data.HasPose = false;

        if (data.Root)
            data.Root.SetActive(false);
    }

    private static void UpdateRig(VRRig rig, LiquidRig data)
    {
        if (!rig                         || !rig.gameObject.activeInHierarchy || !data.Root ||
            rig.IsInvisibleToLocalPlayer || rig.IsVisuallyDisplaced)
        {
            HideLiquid(data);

            return;
        }

        SkinnedMeshRenderer body = rig.bodyRenderer ? rig.bodyRenderer.ActiveBody : rig.mainSkin;
        MeshRenderer        face = rig.faceSkin;

        if (data.Body != body || data.Face != face)
            RestoreRenderers(data);

        if (!body || !body.enabled || !body.gameObject.activeInHierarchy ||
            body.forceRenderingOff && !data.OwnsBody)
        {
            HideLiquid(data);

            return;
        }

        if (!data.IK)
            data.IK = rig.GetComponent<GorillaIK>();

        GorillaIK ik = data.IK;

        if (!ik          || !ik.headBone      || !ik.bodyBone      || !ik.leftUpperArm || !ik.leftLowerArm ||
            !ik.leftHand || !ik.rightUpperArm || !ik.rightLowerArm || !ik.rightHand)
        {
            HideLiquid(data);

            return;
        }

        float   scale         = Mathf.Max(0.01f, Mathf.Abs(rig.transform.lossyScale.x));
        Vector3 origin        = ik.bodyBone.position;
        Vector3 up            = rig.transform.up;
        Vector3 leftShoulder  = ik.leftUpperArm.position;
        Vector3 rightShoulder = ik.rightUpperArm.position;
        Vector3 shoulders     = (leftShoulder + rightShoulder) * 0.5f;
        Vector3 head          = ik.headBone.position;
        Vector3 leftHand      = ik.leftHand.position;
        Vector3 rightHand     = ik.rightHand.position;

        float dt    = Mathf.Min(Time.deltaTime, 0.1f);
        float blend = 1f - Mathf.Exp(-dt * 18f);

        if (!data.HasPose || (origin - data.PreviousOrigin).sqrMagnitude > 9f * scale * scale)
        {
            data.LeftTail  = leftHand;
            data.RightTail = rightHand;
            data.HasPose   = true;
        }
        else
        {
            data.LeftTail  = leftHand  + Vector3.ClampMagnitude(Vector3.Lerp(data.LeftTail,  leftHand,  blend) - leftHand,  0.14f * scale);
            data.RightTail = rightHand + Vector3.ClampMagnitude(Vector3.Lerp(data.RightTail, rightHand, blend) - rightHand, 0.14f * scale);
        }

        data.PreviousOrigin = origin;

        SetBlob(data, 0, shoulders - up * (0.42f  * scale), shoulders,                    0.235f * scale, origin);
        SetBlob(data, 1, head      - up * (0.035f * scale), head + up * (0.085f * scale), 0.205f * scale, origin);
        SetBlob(data, 2, leftShoulder,                      ik.leftLowerArm.position,     0.105f * scale, origin);
        SetBlob(data, 3, ik.leftLowerArm.position,          leftHand,                     0.090f * scale, origin);
        SetBlob(data, 4, rightShoulder,                     ik.rightLowerArm.position,    0.105f * scale, origin);
        SetBlob(data, 5, ik.rightLowerArm.position,         rightHand,                    0.090f * scale, origin);
        SetBlob(data, 6, leftHand,                          data.LeftTail,                0.125f * scale, origin);
        SetBlob(data, 7, rightHand,                         data.RightTail,               0.125f * scale, origin);

        Bounds bounds = new(Vector3.zero, Vector3.zero);

        for (int i = 0; i < BlobCount; i++)
        {
            Vector3 a      = data.Starts[i];
            Vector3 b      = data.Ends[i];
            Vector3 radius = Vector3.one * (data.Starts[i].w + 0.13f * scale);

            bounds.Encapsulate(a - radius);
            bounds.Encapsulate(a + radius);
            bounds.Encapsulate(b - radius);
            bounds.Encapsulate(b + radius);
        }

        data.Root.layer = body.gameObject.layer;
        data.Root.transform.SetPositionAndRotation(origin + bounds.center, Quaternion.identity);
        data.Root.transform.localScale = bounds.size;

        data.Properties.SetVectorArray(StartID, data.Starts);
        data.Properties.SetVectorArray(EndID,   data.Ends);
        data.Properties.SetVector(OriginID, origin);
        data.Properties.SetVector(MinID,    bounds.min);
        data.Properties.SetVector(MaxID,    bounds.max);
        data.Properties.SetFloat(ScaleID, scale);
        data.Properties.SetColor(ColourID, rig.GetTrueColour());
        data.Renderer.SetPropertyBlock(data.Properties);

        if (!data.OwnsBody)
        {
            data.Body                   = body;
            data.Body.forceRenderingOff = true;
            data.OwnsBody               = true;
        }

        if (face && !face.forceRenderingOff)
        {
            data.Face                   = face;
            data.Face.forceRenderingOff = true;
            data.OwnsFace               = true;
        }
        else if (!data.Face)
        {
            data.Face = face;
        }

        if (!data.Root.activeSelf)
            data.Root.SetActive(true);
    }

    private static void SetBlob(LiquidRig data, int index, Vector3 a, Vector3 b, float radius, Vector3 origin)
    {
        a                  -= origin;
        b                  -= origin;
        data.Starts[index] =  new Vector4(a.x, a.y, a.z, radius);
        data.Ends[index]   =  new Vector4(b.x, b.y, b.z, 0f);
    }

    private sealed class LiquidRig
    {
        public readonly Vector4[]             Ends       = new Vector4[BlobCount];
        public readonly MaterialPropertyBlock Properties = new();
        public readonly Vector4[]             Starts     = new Vector4[BlobCount];
        public          Renderer              Body;
        public          Renderer              Face;
        public          bool                  HasPose;
        public          GorillaIK             IK;
        public          Vector3               LeftTail;
        public          bool                  OwnsBody;
        public          bool                  OwnsFace;
        public          Vector3               PreviousOrigin;
        public          MeshRenderer          Renderer;
        public          Vector3               RightTail;

        public GameObject Root;
    }
}