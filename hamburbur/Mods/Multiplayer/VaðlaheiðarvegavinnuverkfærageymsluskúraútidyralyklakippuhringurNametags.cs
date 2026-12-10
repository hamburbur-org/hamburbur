using System.Collections.Generic;
using GorillaLocomotion;
using hamburbur.Mod_Backend;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace hamburbur.Mods.Multiplayer;

[hamburburmod("Vaðlaheiðarvegavinnuverkfærageymsluskúraútidyralyklakippuhringurinn Nametags", "Kormákur make this and wanted me to add it and call them Vaðlaheiðarvegavinnuverkfærageymsluskúraútidyralyklakippuhringurinn", ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled, 0)]
public class VaðlaheiðarvegavinnuverkfærageymsluskúraútidyralyklakippuhringurinnNametags : hamburburmod
{
    private const float MinimumScale    = 0.16f;
    private const float MaximumScale    = 2.4f;
    private const float DistanceScale   = 0.034f;
    private const float HeightOffset    = 0.32f;
    private const float GradientSpeed   = 2.5f;
    private const float GradientSpacing = 0.45f;
    private const float GradientDelay   = 1f / 60f;
    private const float TransformDelay  = 1f / 30f;
    private const float InfoDelay       = 0.25f;
    private const float OutlineWidth    = 0.65f;
    private const float OutlineDarkness = 0.45f;
    private const float FaceLightness   = 0.15f;

    private static readonly int ZTestId           = Shader.PropertyToID("unity_GUIZTestMode");
    private static readonly int OutlineWidthId    = Shader.PropertyToID("_OutlineWidth");
    private static readonly int OutlineColorId    = Shader.PropertyToID("_OutlineColor");
    private static readonly int OutlineSoftnessId = Shader.PropertyToID("_OutlineSoftness");
    private static readonly int FaceDilateId      = Shader.PropertyToID("_FaceDilate");
    private static readonly int FaceColorId       = Shader.PropertyToID("_FaceColor");

    private readonly List<VRRig>            staleTags = new(20);
    private readonly Dictionary<VRRig, Tag> tags      = new(20);
    private          float                  nextGradientUpdate;
    private          float                  nextInfoUpdate;
    private          float                  nextTransformUpdate;

    private static bool ShowFPS { get; set; }

    protected override void Update()
    {
        Camera camera = GTPlayer.Instance ? GTPlayer.Instance.mainCamera : null;

        if (!camera || !NetworkSystem.Instance || !NetworkSystem.Instance.InRoom)
        {
            ClearTags();

            return;
        }

        float time = Time.unscaledTime;

        bool updateInfo      = time >= nextInfoUpdate;
        bool updateGradient  = time >= nextGradientUpdate;
        bool updateTransform = time >= nextTransformUpdate;

        if (updateInfo)
        {
            nextInfoUpdate = time + InfoDelay;
        }

        if (updateGradient)
        {
            nextGradientUpdate = Mathf.Max(time, nextGradientUpdate + GradientDelay);
        }

        if (updateTransform)
        {
            nextTransformUpdate = Mathf.Max(time, nextTransformUpdate + TransformDelay);
        }

        Transform cameraTransform = camera.transform;

        Vector3 cameraPosition = cameraTransform.position;
        float   gradientPhase  = time * GradientSpeed;
        int     frame          = Time.frameCount;

        IReadOnlyList<VRRig> rigs = VRRigCache.ActiveRigs;

        foreach (VRRig rig in rigs)
        {
            if (!rig                || rig.isLocal || !rig.isActiveAndEnabled ||
                rig.Creator == null || rig.Creator.IsLocal)
            {
                continue;
            }

            bool created = false;

            if (!tags.TryGetValue(rig, out Tag tag) || !tag.Text)
            {
                if (tag != null)
                {
                    DestroyTag(tag);
                }

                tag       = CreateTag(rig);
                tags[rig] = tag;
                created   = true;
            }

            tag.LastSeenFrame = frame;

            if (updateTransform || created)
            {
                UpdateTransform(rig, tag, cameraPosition);
            }

            if ((cameraPosition - tag.Transform.position).sqrMagnitude > 0.0001f)
            {
                tag.Transform.LookAt(cameraPosition, Vector3.up);
                tag.Transform.Rotate(0f, 180f, 0f, Space.Self);
            }

            bool textChanged   = false;
            bool colourChanged = false;

            if (updateInfo || created)
            {
                colourChanged = UpdateColour(rig, tag, created);
                textChanged   = UpdateText(rig, tag);
            }

            if (updateGradient || created || textChanged || colourChanged)
            {
                UpdateGradient(tag, gradientPhase);
            }
        }

        RemoveStaleTags(frame);
    }

    protected override void OnDisable() => ClearTags();

    private Tag CreateTag(VRRig rig)
    {
        GameObject  obj  = new("Vaðlaheiðarvegavinnuverkfærageymsluskúraútidyralyklakippuhringurinn_NameTag");
        TextMeshPro text = obj.AddComponent<TextMeshPro>();

        Transform parent = rig.transform;
        text.transform.SetParent(parent, false);

        if (rig.playerText1 && rig.playerText1.font)
        {
            text.font = rig.playerText1.font;
        }

        Material material = CreateMaterial(text.font);
        text.fontSharedMaterial = material;

        text.fontSize           = 3.2f;
        text.fontStyle          = FontStyles.Bold;
        text.alignment          = TextAlignmentOptions.Bottom;
        text.enableWordWrapping = false;
        text.overflowMode       = TextOverflowModes.Overflow;
        text.characterSpacing   = 8f;
        text.lineSpacing        = -12f;
        text.extraPadding       = true;
        text.richText           = true;
        text.color              = Color.white;

        text.rectTransform.sizeDelta = new Vector2(30f,  4f);
        text.rectTransform.pivot     = new Vector2(0.5f, 0f);
        text.UpdateMeshPadding();

        MeshRenderer renderer = obj.GetComponent<MeshRenderer>();

        renderer.shadowCastingMode         = ShadowCastingMode.Off;
        renderer.receiveShadows            = false;
        renderer.allowOcclusionWhenDynamic = false;
        renderer.sortingOrder              = short.MaxValue;

        return new Tag
        {
                Text      = text,
                Transform = text.transform,
                Parent    = parent,
                Material  = material,
        };
    }

    private static Material CreateMaterial(TMP_FontAsset font)
    {
        Material material = new(font.material)
        {
                name        = "Vaðlaheiðarvegavinnuverkfærageymsluskúraútidyralyklakippuhringurinn_NameTagMaterial",
                renderQueue = 5000,
        };

        material.SetInt(ZTestId, (int)CompareFunction.Always);
        material.SetColor(FaceColorId, Color.white);
        material.SetFloat(OutlineWidthId, OutlineWidth);
        material.SetFloat(FaceDilateId,   0.20f);

        if (material.HasProperty(OutlineSoftnessId))
        {
            material.SetFloat(OutlineSoftnessId, 0f);
        }

        material.EnableKeyword("OUTLINE_ON");
        material.SetOverrideTag("Queue", "Overlay");

        return material;
    }

    private static void UpdateTransform(VRRig rig, Tag tag, Vector3 cameraPosition)
    {
        Vector3 headPosition = rig.headConstraint
                                       ? rig.headConstraint.position
                                       : tag.Parent.position + Vector3.up * rig.scaleFactor;

        float distance = Vector3.Distance(cameraPosition, headPosition);
        float scale    = Mathf.Clamp(distance * DistanceScale, MinimumScale, MaximumScale);
        float height   = HeightOffset * rig.scaleFactor + scale * 0.12f;

        float parentScale = Mathf.Max(0.0001f, Mathf.Abs(tag.Parent.lossyScale.x));

        tag.Transform.localPosition = tag.Parent.InverseTransformPoint(headPosition + Vector3.up * height);
        tag.Transform.localScale    = Vector3.one * (scale / parentScale);
    }

    private static bool UpdateColour(VRRig rig, Tag tag, bool created)
    {
        Color playerColour = rig.playerColor;
        playerColour.a = 1f;

        if (!created && tag.PlayerColour == playerColour)
        {
            return false;
        }

        tag.PlayerColour   = playerColour;
        tag.GradientColour = Color.Lerp(playerColour, Color.white, FaceLightness);

        Color outlineColour = Color.Lerp(playerColour, Color.black, OutlineDarkness);

        tag.Material.SetColor(OutlineColorId, outlineColour);

        return true;
    }

    private static bool UpdateText(VRRig rig, Tag tag)
    {
        NetPlayer player = rig.Creator;

        string name     = rig.playerNameVisible ?? string.Empty;
        string platform = player.Platform       ?? string.Empty;

        bool isMaster = player.IsMasterClient;

        int fps = ShowFPS && rig.rigContainer != null
                          ? rig.rigContainer.PlayerStats.FPS
                          : -1;

        if (tag.Name     == name     &&
            tag.Platform == platform &&
            tag.IsMaster == isMaster &&
            tag.FPS      == fps)
        {
            return false;
        }

        tag.Name     = name;
        tag.Platform = platform;
        tag.IsMaster = isMaster;
        tag.FPS      = fps;

        string masterText   = isMaster ? "[master] " : "";
        string platformText = $"[{GetPlatformName(platform)}]";
        string fpsText      = fps > 0 ? $" [{fps} FPS]" : "";

        tag.Text.text =
                $"<noparse>{name.ToUpperInvariant()}</noparse>\n" +
                $"<size=52%>{masterText}{platformText}{fpsText}</size>";

        tag.Text.ForceMeshUpdate();

        return true;
    }

    private static void UpdateGradient(Tag tag, float phase)
    {
        TMP_TextInfo info = tag.Text.textInfo;

        if (info.characterCount == 0)
        {
            return;
        }

        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo character = info.characterInfo[i];

            if (!character.isVisible)
            {
                continue;
            }

            int line  = character.lineNumber;
            int index = i - info.lineInfo[line].firstCharacterIndex;

            float brightness = line == 0 ? 1f : 0.65f;
            float wave       = (Mathf.Sin(phase - index * GradientSpacing + line * 1.2f) + 1f) * 0.5f;

            Color32   colour  = Color.Lerp(tag.GradientColour, Color.white, wave * brightness);
            Color32[] colours = info.meshInfo[character.materialReferenceIndex].colors32;
            int       vertex  = character.vertexIndex;

            colours[vertex]     = colour;
            colours[vertex + 1] = colour;
            colours[vertex + 2] = colour;
            colours[vertex + 3] = colour;
        }

        tag.Text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
    }

    private static string GetPlatformName(string platform) =>
            platform.ToLowerInvariant() switch
            {
                    "quest" or "standalone" or "oculus" => "oculus",
                    "steam" or "steamvr" or "pc"        => "steam",
                    "viveport"                          => "viveport",
                    "psvr" or "psvr2" or "playstation"  => "playstation",
                    var _                               => "unknown",
            };

    private void RemoveStaleTags(int frame)
    {
        staleTags.Clear();

        foreach (KeyValuePair<VRRig, Tag> entry in tags)
        {
            if (!entry.Key || !entry.Value.Text || entry.Value.LastSeenFrame != frame)
            {
                staleTags.Add(entry.Key);
            }
        }

        foreach (VRRig rig in staleTags)
        {
            DestroyTag(tags[rig]);

            tags.Remove(rig);
        }
    }

    private void ClearTags()
    {
        foreach (Tag tag in tags.Values)
        {
            DestroyTag(tag);
        }

        tags.Clear();
        staleTags.Clear();

        nextInfoUpdate      = 0f;
        nextGradientUpdate  = 0f;
        nextTransformUpdate = 0f;
    }

    private static void DestroyTag(Tag tag)
    {
        if (tag.Text)
        {
            Object.Destroy(tag.Text.gameObject);
        }

        if (tag.Material)
        {
            Object.Destroy(tag.Material);
        }
    }

    private sealed class Tag
    {
        public int      FPS = -1;
        public Color    GradientColour;
        public bool     IsMaster;
        public int      LastSeenFrame;
        public Material Material;

        public string    Name;
        public Transform Parent;
        public string    Platform;

        public Color       PlayerColour;
        public TextMeshPro Text;
        public Transform   Transform;
    }
}