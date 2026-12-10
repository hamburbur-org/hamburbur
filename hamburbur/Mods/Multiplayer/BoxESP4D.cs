using System.Collections.Generic;
using System.Linq;
using hamburbur.Mod_Backend;
using hamburbur.Mods.Settings;
using hamburbur.Tools;
using UnityEngine;

namespace hamburbur.Mods.Multiplayer;

[hamburburmod("4D Box ESP", "Puts a 4D rotating box over players that you can see through walls",
        ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled, 0)]
public class BoxESP4D : hamburburmod
{
    private const float Size               = 0.1f;
    private const float Thickness          = 0.002f;
    private const float RotationSpeed      = 0.8f;
    private const float ProjectionDistance = 3.5f;

    private static readonly int ColourId = Shader.PropertyToID("_Color");

    private readonly Dictionary<VRRig, MeshRenderer> boxes = new();

    private readonly Vector4[] vertices4D = new Vector4[16];
    private readonly Vector3[] vertices3D = new Vector3[16];
    private readonly Vector2Int[] edges   = new Vector2Int[32];

    private readonly Vector3[] meshVertices = new Vector3[32 * 8];

    private Mesh mesh;
    private Material material;
    private MaterialPropertyBlock properties;

    private float startTime;

    protected override void OnEnable()
    {
        startTime = Time.time;

        properties = new MaterialPropertyBlock();
        material   = new Material(Shaders.TextShader);

        CreateGeometry();
        CreateMesh();

        foreach (VRRig rig in NetworkSystem.Instance.Rigs())
            CreateBox(rig);

        RigUtils.OnRigLoaded   += CreateBox;
        RigUtils.OnRigUnloaded += RemoveBox;

        FirstPersonVisuals.OnFirstPersonOnlyChange += UpdateVisuals;
    }

    protected override void OnDisable()
    {
        RigUtils.OnRigLoaded   -= CreateBox;
        RigUtils.OnRigUnloaded -= RemoveBox;

        FirstPersonVisuals.OnFirstPersonOnlyChange -= UpdateVisuals;

        foreach (MeshRenderer renderer in boxes.Values.Where(renderer => renderer))
            Object.Destroy(renderer.gameObject);

        boxes.Clear();

        Object.Destroy(mesh);
        Object.Destroy(material);
    }

    protected override void LateUpdate()
    {
        UpdateMesh((Time.time - startTime) * RotationSpeed);

        foreach (KeyValuePair<VRRig, MeshRenderer> pair in boxes.Where(pair => pair.Key && pair.Value))
        {
            properties.SetColor(ColourId, pair.Key.GetTrueColour());
            pair.Value.SetPropertyBlock(properties);
        }
    }

    private void CreateGeometry()
    {
        int edgeIndex = 0;

        for (int i = 0; i < 16; i++)
        {
            vertices4D[i] = new Vector4(
                    (i & 1) == 0 ? -1f : 1f,
                    (i & 2) == 0 ? -1f : 1f,
                    (i & 4) == 0 ? -1f : 1f,
                    (i & 8) == 0 ? -1f : 1f
            );

            for (int axis = 0; axis < 4; axis++)
            {
                int other = i ^ 1 << axis;

                if (other > i)
                    edges[edgeIndex++] = new Vector2Int(i, other);
            }
        }
    }

    private void CreateMesh()
    {
        mesh = new Mesh { name = "Tesseract", };
        mesh.MarkDynamic();

        int[] triangles = new int[32 * 36];
        int triangleIndex = 0;

        for (int i = 0; i < edges.Length; i++)
        {
            int offset = i * 8;

            for (int side = 0; side < 4; side++)
            {
                int a = offset + side;
                int b = offset + (side + 1) % 4;

                triangles[triangleIndex++] = a;
                triangles[triangleIndex++] = b;
                triangles[triangleIndex++] = b + 4;

                triangles[triangleIndex++] = a;
                triangles[triangleIndex++] = b + 4;
                triangles[triangleIndex++] = a + 4;
            }

            triangles[triangleIndex++] = offset;
            triangles[triangleIndex++] = offset + 2;
            triangles[triangleIndex++] = offset + 1;

            triangles[triangleIndex++] = offset;
            triangles[triangleIndex++] = offset + 3;
            triangles[triangleIndex++] = offset + 2;

            triangles[triangleIndex++] = offset + 4;
            triangles[triangleIndex++] = offset + 5;
            triangles[triangleIndex++] = offset + 6;

            triangles[triangleIndex++] = offset + 4;
            triangles[triangleIndex++] = offset + 6;
            triangles[triangleIndex++] = offset + 7;
        }

        UpdateMesh(0f);

        mesh.triangles = triangles;
    }

    private void UpdateMesh(float angle)
    {
        float sinXw = Mathf.Sin(angle);
        float cosXw = Mathf.Cos(angle);

        float sinYw = Mathf.Sin(angle * 0.65f);
        float cosYw = Mathf.Cos(angle * 0.65f);

        for (int i = 0; i < vertices4D.Length; i++)
        {
            Vector4 point = vertices4D[i];

            float x = point.x * cosXw - point.w * sinXw;
            float w = point.x * sinXw + point.w * cosXw;

            float y = point.y * cosYw - w * sinYw;
            w       = point.y * sinYw + w * cosYw;

            float perspective = ProjectionDistance /
                                (ProjectionDistance - w);

            vertices3D[i] = new Vector3(x, y, point.z) *
                            (perspective * Size);
        }

        for (int i = 0; i < edges.Length; i++)
        {
            Vector2Int edge = edges[i];

            UpdateEdge(
                    i * 8,
                    vertices3D[edge.x],
                    vertices3D[edge.y]
            );
        }

        mesh.vertices = meshVertices;
        mesh.RecalculateBounds();
    }

    private void UpdateEdge(int offset, Vector3 start, Vector3 end)
    {
        Vector3 direction = (end - start).normalized;

        Vector3 reference = Mathf.Abs(direction.y) > 0.99f
                ? Vector3.right
                : Vector3.up;

        Vector3 right = Vector3.Cross(direction, reference).normalized *
                        Thickness;

        Vector3 up = Vector3.Cross(direction, right).normalized *
                     Thickness;

        meshVertices[offset]     = start + right + up;
        meshVertices[offset + 1] = start - right + up;
        meshVertices[offset + 2] = start - right - up;
        meshVertices[offset + 3] = start + right - up;

        meshVertices[offset + 4] = end + right + up;
        meshVertices[offset + 5] = end - right + up;
        meshVertices[offset + 6] = end - right - up;
        meshVertices[offset + 7] = end + right - up;
    }

    private void CreateBox(VRRig rig)
    {
        if (!rig || rig.IsLocalRig() || boxes.ContainsKey(rig))
            return;

        GameObject box = new("4D-ESP");

        box.transform.SetParent(rig.transform, false);
        box.transform.localPosition = new Vector3(0f, -0.2f, 0f);

        MeshFilter filter     = box.AddComponent<MeshFilter>();
        MeshRenderer renderer = box.AddComponent<MeshRenderer>();

        filter.sharedMesh       = mesh;
        renderer.sharedMaterial = material;

        renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;

        renderer.receiveShadows = false;

        properties.SetColor(ColourId, rig.GetTrueColour());
        renderer.SetPropertyBlock(properties);

        box.SetLayer(FirstPersonVisuals.FirstPersonOnly
                ? UnityLayer.FirstPersonOnly
                : UnityLayer.Default);

        boxes.Add(rig, renderer);
    }

    private void RemoveBox(VRRig rig)
    {
        if (!boxes.TryGetValue(rig, out MeshRenderer renderer))
            return;

        if (renderer)
            Object.Destroy(renderer.gameObject);

        boxes.Remove(rig);
    }

    private void UpdateVisuals(bool firstPersonOnly)
    {
        UnityLayer layer = firstPersonOnly
                ? UnityLayer.FirstPersonOnly
                : UnityLayer.Default;

        foreach (MeshRenderer renderer in boxes.Values)
            renderer.gameObject.SetLayer(layer);
    }
}