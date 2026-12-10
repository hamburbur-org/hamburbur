using System.Collections.Generic;
using System.Linq;
using GorillaLocomotion;
using hamburbur.Mod_Backend;
using hamburbur.Mods.Settings;
using hamburbur.Tools;
using UnityEngine;
using UnityEngine.Rendering;

namespace hamburbur.Mods.Multiplayer;

[hamburburmod(                "Glow Chams",         "Displays a glowing outline around players", ButtonType.Togglable,
        AccessSetting.Public, EnabledType.Disabled, 0)]
public class GlowChams : hamburburmod
{
    private const string GlowGuid = "agdhn9wha0ij29hpaimiodat3tq";

    private const    float       GlowPower     = 3.5f;
    private const    float       GlowIntensity = 0.85f;
    private const    float       GlowOffset    = 0.0125f;
    private const    float       ColourBoost   = 0.15f;
    private readonly List<Color> colours       = new();

    private readonly Dictionary<VRRig, GlowData> glows   = new();
    private readonly List<Vector3>               normals = new();

    private readonly List<Vector3> vertices = new();

    private Material glowMaterial;

    protected override void OnEnable()
    {
        glowMaterial = new Material(Shaders.TextShader)
        {
                color       = Color.white,
                mainTexture = Texture2D.whiteTexture,
                renderQueue = 4000,
        };

        foreach (VRRig rig in NetworkSystem.Instance.Rigs())
            CreateGlow(rig);

        RigUtils.OnRigLoaded   += CreateGlow;
        RigUtils.OnRigUnloaded += ObliterateGlow;

        UpdateGlowVisuals(FirstPersonVisuals.FirstPersonOnly);
        FirstPersonVisuals.OnFirstPersonOnlyChange += UpdateGlowVisuals;
    }

    protected override void OnDisable()
    {
        RigUtils.OnRigLoaded   -= CreateGlow;
        RigUtils.OnRigUnloaded -= ObliterateGlow;

        FirstPersonVisuals.OnFirstPersonOnlyChange -= UpdateGlowVisuals;

        foreach (GlowData glow in glows.Values)
            DestroyGlow(glow);

        glows.Clear();

        if (glowMaterial)
            Object.Destroy(glowMaterial);

        glowMaterial = null;
    }

    protected override void LateUpdate()
    {
        Camera camera = GTPlayer.Instance.mainCamera;

        if (!camera)
            return;

        Vector3 cameraPosition = camera.transform.position;

        foreach ((VRRig rig, GlowData glow) in glows)
        {

            if (!rig || !glow.Source || !glow.Renderer || !glow.Mesh)
                continue;

            if (!glow.Source.sharedMesh)
            {
                glow.Renderer.enabled = false;

                continue;
            }

            glow.Renderer.enabled = true;

            UpdateGlow(rig, glow, cameraPosition);
        }
    }

    private void UpdateGlow(VRRig rig, GlowData glow, Vector3 cameraPosition)
    {
        glow.Source.BakeMesh(glow.Mesh);

        glow.Mesh.GetVertices(vertices);
        glow.Mesh.GetNormals(normals);

        if (vertices.Count != normals.Count)
        {
            glow.Renderer.enabled = false;

            return;
        }

        colours.Clear();

        Transform sourceTransform = glow.Source.transform;

        Matrix4x4 localToWorld = sourceTransform.localToWorldMatrix;
        Matrix4x4 normalMatrix = sourceTransform.worldToLocalMatrix.transpose;

        Color targetColour = Color.Lerp(
                rig.GetTrueColour(),
                Color.white,
                ColourBoost
        );

        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 worldPosition = localToWorld.MultiplyPoint3x4(vertices[i]);
            Vector3 worldNormal   = normalMatrix.MultiplyVector(normals[i]).normalized;
            Vector3 viewDirection = (cameraPosition - worldPosition).normalized;

            float facing  = Mathf.Abs(Vector3.Dot(worldNormal, viewDirection));
            float fresnel = Mathf.Pow(1f - Mathf.Clamp01(facing), GlowPower);

            colours.Add(new Color(
                    targetColour.r,
                    targetColour.g,
                    targetColour.b,
                    fresnel * GlowIntensity
            ));

            vertices[i] += normals[i] * GlowOffset;
        }

        glow.Mesh.SetVertices(vertices);
        glow.Mesh.SetColors(colours);
        glow.Mesh.RecalculateBounds();

        if (glow.Renderer.sharedMaterials.Length != glow.Mesh.subMeshCount)
            UpdateMaterials(glow.Renderer, glow.Mesh.subMeshCount);
    }

    private void CreateGlow(VRRig rig)
    {
        if (!rig || rig.IsLocalRig() || glows.ContainsKey(rig))
            return;

        SkinnedMeshRenderer source = rig.mainSkin;

        if (!source || !source.sharedMesh)
            return;

        GameObject glow = new(GlowGuid);

        glow.transform.SetParent(source.transform, false);
        glow.transform.localPosition = Vector3.zero;
        glow.transform.localRotation = Quaternion.identity;
        glow.transform.localScale    = Vector3.one;

        Mesh mesh = new()
        {
                name = GlowGuid,
        };

        mesh.MarkDynamic();

        MeshFilter   filter   = glow.AddComponent<MeshFilter>();
        MeshRenderer renderer = glow.AddComponent<MeshRenderer>();

        filter.sharedMesh = mesh;

        renderer.shadowCastingMode         = ShadowCastingMode.Off;
        renderer.receiveShadows            = false;
        renderer.lightProbeUsage           = LightProbeUsage.Off;
        renderer.reflectionProbeUsage      = ReflectionProbeUsage.Off;
        renderer.allowOcclusionWhenDynamic = false;

        UpdateMaterials(renderer, source.sharedMesh.subMeshCount);

        glows[rig] = new GlowData
        {
                Source   = source,
                Renderer = renderer,
                Mesh     = mesh,
        };

        glow.SetLayer(FirstPersonVisuals.FirstPersonOnly
                              ? UnityLayer.FirstPersonOnly
                              : UnityLayer.Default);
    }

    private void UpdateMaterials(MeshRenderer renderer, int subMeshCount)
    {
        Material[] materials = new Material[subMeshCount];

        for (int i = 0; i < materials.Length; i++)
            materials[i] = glowMaterial;

        renderer.sharedMaterials = materials;
    }

    private void UpdateGlowVisuals(bool firstPersonOnly)
    {
        UnityLayer unityLayer = firstPersonOnly
                                        ? UnityLayer.FirstPersonOnly
                                        : UnityLayer.Default;

        foreach (GlowData glow in glows.Values.Where(glow => glow.Renderer))
            glow.Renderer.gameObject.SetLayer(unityLayer);
    }

    private void ObliterateGlow(VRRig rig)
    {
        if (ReferenceEquals(rig, null))
            return;

        if (!glows.TryGetValue(rig, out GlowData glow))
            return;

        DestroyGlow(glow);

        glows.Remove(rig);
    }

    private void DestroyGlow(GlowData glow)
    {
        if (glow.Renderer)
            glow.Renderer.gameObject.Obliterate();

        if (glow.Mesh)
            Object.Destroy(glow.Mesh);
    }

    private class GlowData
    {
        public Mesh                Mesh;
        public MeshRenderer        Renderer;
        public SkinnedMeshRenderer Source;
    }
}