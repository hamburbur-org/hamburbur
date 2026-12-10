using System.Collections.Generic;
using System.Linq;
using hamburbur.Mod_Backend;
using hamburbur.Mods.Settings;
using hamburbur.Tools;
using UnityEngine;

namespace hamburbur.Mods.Multiplayer;

[hamburburmod(                "3D Box ESP",         "Puts a 3D box over players that you can see through walls", ButtonType.Togglable,
        AccessSetting.Public, EnabledType.Disabled, 0)]
public class BoxESP3D : hamburburmod
{
    private const string BoxGUID = "fhgadhfjbvsaougwfjsdgjydsvyawuiegfdsck";

    private readonly Dictionary<VRRig, Renderer> boxes = new();

    private readonly Vector3 boxScale = new(0.3f, 0.4f, 0.3f);

    protected override void LateUpdate()
    {
        foreach (KeyValuePair<VRRig, Renderer> kvp in boxes)
        {
            VRRig    rig      = kvp.Key;
            Renderer renderer = kvp.Value;

            if (rig == null || renderer == null)
                continue;

            Color newColor = rig.GetTrueColour();
            renderer.material.color = new Color(newColor.r, newColor.g, newColor.b, 0.4f);

            renderer.transform.rotation   = rig.transform.rotation;
            renderer.transform.localScale = Vector3.Scale(boxScale, rig.transform.localScale);
        }
    }

    protected override void OnEnable()
    {
        foreach (VRRig rig in NetworkSystem.Instance.Rigs())
            CreateBox(rig);

        RigUtils.OnRigLoaded   += CreateBox;
        RigUtils.OnRigUnloaded += ObliterateBox;

        UpdateBoxVisuals(FirstPersonVisuals.FirstPersonOnly);
        FirstPersonVisuals.OnFirstPersonOnlyChange += UpdateBoxVisuals;
    }

    protected override void OnDisable()
    {
        RigUtils.OnRigLoaded   -= CreateBox;
        RigUtils.OnRigUnloaded -= ObliterateBox;

        foreach (VRRig rig in boxes.Keys.ToArray())
            ObliterateBox(rig);

        FirstPersonVisuals.OnFirstPersonOnlyChange -= UpdateBoxVisuals;

        boxes.Clear();
    }

    private void UpdateBoxVisuals(bool firstPersonOnly)
    {
        UnityLayer unityLayer = firstPersonOnly ? UnityLayer.FirstPersonOnly : UnityLayer.Default;

        foreach (Renderer renderer in boxes.Values)
            renderer.gameObject.SetLayer(unityLayer);
    }

    private void ObliterateBox(VRRig rig)
    {
        if (rig == null)
            return;

        if (boxes.TryGetValue(rig, out Renderer renderer))
        {
            if (renderer != null)
                renderer.gameObject.Obliterate();

            boxes.Remove(rig);
        }
        else
        {
            Transform oldBox = rig.transform.Find(BoxGUID);
            if (oldBox)
                oldBox.gameObject.Obliterate();
        }
    }

    private void CreateBox(VRRig rig)
    {
        if (!rig || rig.IsLocalRig() || boxes.ContainsKey(rig))
            return;

        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = BoxGUID;
        box.transform.SetParent(rig.transform);
        box.transform.localPosition = new Vector3(0f, -0.2f, 0f);
        box.transform.localRotation = rig.transform.rotation;
        box.transform.localScale    = Vector3.Scale(boxScale, rig.transform.localScale);

        if (box.TryGetComponent(out Renderer renderer))
        {
            Color boxColor = rig.GetTrueColour();
            renderer.material.shader = Shaders.TextShader;
            renderer.material.color  = new Color(boxColor.r, boxColor.g, boxColor.b, 0.4f);
            boxes[rig]               = renderer;
        }

        UpdateBoxVisuals(FirstPersonVisuals.FirstPersonOnly);

        box.GetComponent<BoxCollider>().Obliterate();
    }
}