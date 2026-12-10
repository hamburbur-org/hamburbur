using hamburbur.Components;
using hamburbur.Tools;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace hamburbur.Misc;

public class HamburburPromotionManager : Singleton<HamburburPromotionManager>
{
    public GameObject RandomAssPoster;
    private                              GameObject stumpObj;

    private GameObject crab;
    private AudioSource crabMusic;

    private void Start()
    {
        RandomAssPoster                      = GameObject.CreatePrimitive(PrimitiveType.Cube);
        RandomAssPoster.transform.localScale = new Vector3(0.8f,    0.9f, 0.0001f);
        RandomAssPoster.transform.position   = new Vector3(-64.72f, 12f,  -84.72f);
        RandomAssPoster.transform.rotation   = Quaternion.Euler(0f, 271.63f, 0f);

        if (RandomAssPoster.TryGetComponent(out Collider collider)) collider.Obliterate();

        if (!RandomAssPoster.TryGetComponent(out Renderer renderer))
            return;

        renderer.sharedMaterial.shader      = Shaders.UberShader;
        renderer.sharedMaterial.mainTexture = Plugin.Instance.HamburburBundle.LoadAsset<Texture2D>(Tools.Utils.RandomBoolean() ? "fin" : "amen");
        renderer.sharedMaterial.EnableKeyword("_USE_TEXTURE");
        renderer.sharedMaterial.color = Color.white;

        crab                    = Instantiate(Plugin.Instance.HamburburBundle.LoadAsset<GameObject>("DanceCrabDance"));
        crab.transform.position = new Vector3(43.4096f, 9.3196f, 29.8723f);
        crab.transform.rotation = Quaternion.Euler(0f, 300f, 20f);
        crab.transform.localScale = Vector3.one * 0.6667f;
        
        crabMusic               = crab.transform.GetComponentInChildren<AudioSource>();
        crabMusic.spatialBlend = 1f;
        crabMusic.rolloffMode  = AudioRolloffMode.Custom;
        crabMusic.minDistance  = 0.3f;
        crabMusic.maxDistance  = 5f;
        crabMusic.dopplerLevel = 0f;
        crabMusic.loop         = true;

        AnimationCurve rolloff = new(
                new Keyframe(0f,    1f),
                new Keyframe(0.06f, 1f),
                new Keyframe(0.2f,  0.75f),
                new Keyframe(0.4f,  0.35f),
                new Keyframe(0.6f,  0.12f),
                new Keyframe(0.8f,  0.025f),
                new Keyframe(0.9f,  0.005f),
                new Keyframe(1f,    0f)
        );

        for (int i = 0; i < rolloff.length; i++)
            rolloff.SmoothTangents(i, 0f);

        crabMusic.SetCustomCurve(AudioSourceCurveType.CustomRolloff, rolloff);
        
        if (!crabMusic.isPlaying)
            crabMusic.Play();
        
        // My slop is better than another axioms slop
        // https://files.hamburbur.org/hamburburSlopIsBetter.png
        GameObject.Find("Networking Scripts/BundleManager/TreeRoomBundles/Canvas/EndCap_Treeroom")?.Destroy();
    }

    public void CreateStumpStatus(string text, Texture2D icon)
    {
        if (stumpObj != null)
            return;

        stumpObj = new GameObject("HamburburStatusStump");
        Canvas canvas = stumpObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        CanvasScaler scaler = stumpObj.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 10f;
        stumpObj.AddComponent<GraphicRaycaster>();

        RectTransform canvasRect = stumpObj.GetComponent<RectTransform>();
        canvasRect.sizeDelta          = new Vector2(2f, 2f);
        stumpObj.transform.position   = new Vector3(-64.3f, 12.4f, -82.7f);
        stumpObj.transform.localScale = Vector3.one * 0.003f;
        stumpObj.transform.Rotate(0f, 180f, 0f);

        TextMeshProUGUI textObj = new GameObject("StatusText").AddComponent<TextMeshProUGUI>();
        textObj.transform.SetParent(stumpObj.transform, false);
        textObj.text = $"<mark=#{ColorUtility.ToHtmlStringRGB(Plugin.Instance.MainColour)}>{text}</mark>";

        textObj.fontSize  = 30f;
        textObj.fontStyle = FontStyles.Bold;
        textObj.color     = Color.white;
        textObj.alignment = TextAlignmentOptions.Center;
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchoredPosition = new Vector2(0f,   -50f);
        textRect.sizeDelta        = new Vector2(400f, 200f);

        if (icon == null)
            return;

        GameObject imageObj = new("StatusIcon");
        imageObj.transform.SetParent(stumpObj.transform, false);
        Image uiImage = imageObj.AddComponent<Image>();

        RectTransform imgRect = imageObj.GetComponent<RectTransform>();

        const float TargetHeight = 100f;
        float       aspect       = (float)icon.width / icon.height;
        float       targetWidth  = TargetHeight      * aspect * 1f; // zlothy multiplying by one T-T

        imgRect.sizeDelta        = new Vector2(targetWidth, TargetHeight);
        imgRect.anchoredPosition = new Vector2(0f,          80f);

        Sprite sprite = Sprite.Create(icon, new Rect(0, 0, icon.width, icon.height), new Vector2(0.5f, 0.5f));
        uiImage.sprite = sprite;

        stumpObj.AddComponent<LookAtCamera>();
    }
}