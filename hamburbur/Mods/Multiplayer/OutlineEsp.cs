using System.Collections.Generic;
using hamburbur.Mod_Backend;
using hamburbur.Mods.Settings;
using hamburbur.Tools;
using UnityEngine;
using UnityEngine.Rendering;

namespace hamburbur.Mods.Multiplayer;

[hamburburmod(                "Outline ESP",        "Creates an outline around players", ButtonType.Togglable,
        AccessSetting.Public, EnabledType.Disabled, 0)]
public class OutlineEsp : hamburburmod
{
    private const string OutlineGuid = "oujiiewbf92u3bsai3qdaskjeatgffdzj";

    private const float Thickness        = 2f;
    private const float LightShadeAmount = 0.1f;
    private const float DarkShadeAmount  = 0.2f;

    private static readonly int WidthID      = Shader.PropertyToID("_Width");
    private static readonly int ColourID     = Shader.PropertyToID("_BaseColor");
    private static readonly int BoundsID     = Shader.PropertyToID("_HeightBounds");
    private static readonly int LightenID    = Shader.PropertyToID("_Lighten");
    private static readonly int DarkenID     = Shader.PropertyToID("_Darken");
    private static readonly int ColourMaskID = Shader.PropertyToID("_ColorMask");
    private static readonly int StencilID    = Shader.PropertyToID("_StencilComp");

    private static   Shader                 outlineShader;
    private readonly Dictionary<Mesh, Mesh> outlineMeshes = new();

    private readonly Dictionary<VRRig, OutlineData> outlines = new();

    private Material maskMaterial;
    private Material outlineMaterial;

    private MaterialPropertyBlock properties;

    protected override void OnEnable()
    {
        if (!outlineShader)
            outlineShader = Plugin.Instance.HamburburBundle.LoadAsset<Shader>("OutlineEspShader");
        
        properties = new MaterialPropertyBlock();

        maskMaterial = new Material(outlineShader)
        {
                renderQueue = 3990,
        };

        maskMaterial.SetFloat(WidthID, 0f);
        maskMaterial.SetInt(ColourMaskID, 0);
        maskMaterial.SetInt(StencilID,    (int)CompareFunction.Always);

        outlineMaterial = new Material(outlineShader)
        {
                renderQueue = 3991,
        };

        outlineMaterial.SetFloat(WidthID,   Thickness);
        outlineMaterial.SetFloat(LightenID, LightShadeAmount);
        outlineMaterial.SetFloat(DarkenID,  DarkShadeAmount);
        outlineMaterial.SetInt(ColourMaskID, (int)ColorWriteMask.All);
        outlineMaterial.SetInt(StencilID,    (int)CompareFunction.NotEqual);

        foreach (VRRig rig in NetworkSystem.Instance.Rigs())
            CreateOutline(rig);

        RigUtils.OnRigLoaded   += CreateOutline;
        RigUtils.OnRigUnloaded += ObliterateOutline;

        FirstPersonVisuals.OnFirstPersonOnlyChange += UpdateOutlineVisuals;
    }

    protected override void OnDisable()
    {
        RigUtils.OnRigLoaded   -= CreateOutline;
        RigUtils.OnRigUnloaded -= ObliterateOutline;

        FirstPersonVisuals.OnFirstPersonOnlyChange -= UpdateOutlineVisuals;

        foreach (OutlineData data in outlines.Values)
            data.Root.Obliterate();

        foreach (Mesh mesh in outlineMeshes.Values)
            Object.Destroy(mesh);

        outlines.Clear();
        outlineMeshes.Clear();

        Object.Destroy(maskMaterial);
        Object.Destroy(outlineMaterial);

        maskMaterial    = null;
        outlineMaterial = null;
        properties      = null;
    }

    protected override void LateUpdate()
    {
        foreach ((VRRig rig, OutlineData data) in outlines)
        {

            if (!rig || !data.Root || !data.Source)
                continue;

            bool visible = data.Source.enabled    &&
                           data.Source.sharedMesh &&
                           data.Source.gameObject.activeInHierarchy;

            if (data.Root.activeSelf != visible)
                data.Root.SetActive(visible);

            if (!visible)
                continue;

            if (data.SourceMesh != data.Source.sharedMesh)
                AssignMesh(data);

            Bounds bounds = data.Source.localBounds;

            properties.SetColor(ColourID, rig.GetTrueColour());
            properties.SetVector(BoundsID, new Vector4(
                    bounds.min.y,
                    1f / Mathf.Max(bounds.size.y, 0.001f),
                    0f,
                    0f
            ));

            data.Outline.SetPropertyBlock(properties);

            for (int i = 0; i < data.BlendShapeCount; i++)
            {
                float weight = data.Source.GetBlendShapeWeight(i);

                data.Mask.SetBlendShapeWeight(i, weight);
                data.Outline.SetBlendShapeWeight(i, weight);
            }
        }
    }

    private void CreateOutline(VRRig rig)
    {
        if (!rig || rig.IsLocalRig() || outlines.ContainsKey(rig))
            return;

        if (!rig.mainSkin || !rig.mainSkin.sharedMesh)
            return;

        GameObject root = new(OutlineGuid);

        root.transform.SetParent(rig.mainSkin.transform, false);
        root.SetActive(false);

        OutlineData data = new()
        {
                Root    = root,
                Source  = rig.mainSkin,
                Mask    = CreateRenderer(root, "Mask"),
                Outline = CreateRenderer(root, "Outline"),
        };

        AssignMesh(data);

        outlines.Add(rig, data);

        SetOutlineLayer(data, FirstPersonVisuals.FirstPersonOnly);
    }

    private static SkinnedMeshRenderer CreateRenderer(GameObject root, string name)
    {
        GameObject obj = new(name);

        obj.transform.SetParent(root.transform, false);

        SkinnedMeshRenderer renderer = obj.AddComponent<SkinnedMeshRenderer>();

        renderer.shadowCastingMode         = ShadowCastingMode.Off;
        renderer.receiveShadows            = false;
        renderer.lightProbeUsage           = LightProbeUsage.Off;
        renderer.reflectionProbeUsage      = ReflectionProbeUsage.Off;
        renderer.allowOcclusionWhenDynamic = false;
        renderer.skinnedMotionVectors      = false;
        renderer.updateWhenOffscreen       = false;

        return renderer;
    }

    private void AssignMesh(OutlineData data)
    {
        SkinnedMeshRenderer source = data.Source;
        Mesh                mesh   = GetOutlineMesh(source.sharedMesh);

        Transform[] bones = source.bones;

        Bounds bounds = source.localBounds;
        bounds.Expand(0.15f);

        data.Mask.sharedMesh    = mesh;
        data.Outline.sharedMesh = mesh;

        data.Mask.bones    = bones;
        data.Outline.bones = bones;

        data.Mask.rootBone    = source.rootBone;
        data.Outline.rootBone = source.rootBone;

        data.Mask.quality    = source.quality;
        data.Outline.quality = source.quality;

        data.Mask.localBounds    = bounds;
        data.Outline.localBounds = bounds;

        Material[] masks   = new Material[mesh.subMeshCount];
        Material[] borders = new Material[mesh.subMeshCount];

        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            masks[i]   = maskMaterial;
            borders[i] = outlineMaterial;
        }

        data.Mask.sharedMaterials    = masks;
        data.Outline.sharedMaterials = borders;

        data.SourceMesh      = source.sharedMesh;
        data.BlendShapeCount = mesh.blendShapeCount;
    }

    private Mesh GetOutlineMesh(Mesh source)
    {
        if (outlineMeshes.TryGetValue(source, out Mesh cached))
            return cached;

        if (!source.isReadable)
            return source;

        Vector3[] vertices  = source.vertices;
        Vector3[] normals   = source.normals;
        int[]     triangles = source.triangles;

        Dictionary<Vector3, Vector3> surfaceNormals = new(vertices.Length);

        foreach (Vector3 vertex in vertices)
            surfaceNormals[vertex] = Vector3.zero;

        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = vertices[triangles[i]];
            Vector3 b = vertices[triangles[i + 1]];
            Vector3 c = vertices[triangles[i + 2]];

            Vector3 normal = Vector3.Cross(b - a, c - a);

            surfaceNormals[a] += normal;
            surfaceNormals[b] += normal;
            surfaceNormals[c] += normal;
        }

        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 normal = surfaceNormals[vertices[i]];

            if (normal.sqrMagnitude > 0f)
                normals[i] = normal.normalized;
        }

        Mesh mesh = Object.Instantiate(source);

        mesh.name    = $"{source.name}_Outline";
        mesh.normals = normals;

        outlineMeshes.Add(source, mesh);

        return mesh;
    }

    private void UpdateOutlineVisuals(bool firstPersonOnly)
    {
        foreach (OutlineData data in outlines.Values)
            SetOutlineLayer(data, firstPersonOnly);
    }

    private static void SetOutlineLayer(OutlineData data, bool firstPersonOnly)
    {
        UnityLayer unityLayer = firstPersonOnly
                                        ? UnityLayer.FirstPersonOnly
                                        : UnityLayer.Default;

        data.Root.SetLayer(unityLayer);
        data.Mask.gameObject.SetLayer(unityLayer);
        data.Outline.gameObject.SetLayer(unityLayer);
    }

    private void ObliterateOutline(VRRig rig)
    {
        if (ReferenceEquals(rig, null))
            return;

        if (!outlines.TryGetValue(rig, out OutlineData data))
            return;

        data.Root.Obliterate();

        outlines.Remove(rig);
    }

    private sealed class OutlineData
    {
        public int                 BlendShapeCount;
        public SkinnedMeshRenderer Mask;
        public SkinnedMeshRenderer Outline;
        public GameObject          Root;
        public SkinnedMeshRenderer Source;
        public Mesh                SourceMesh;
    }
}