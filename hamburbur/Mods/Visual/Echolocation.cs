using System;
using System.Collections.Generic;
using System.Linq;
using hamburbur.GUI;
using hamburbur.Managers;
using hamburbur.Mod_Backend;
using hamburbur.Tools;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace hamburbur.Mods.Visual;

[hamburburmod(                "Echolocation",       "Right trigger to echo - open the menu to see normally", ButtonType.Togglable,
        AccessSetting.Public, EnabledType.Disabled, 0)]
public class Echolocation : hamburburmod
{
    private const int MaxPoints           = 8192;
    private const int MaxPulses           = 18;
    private const int RaysPerFrame        = 220;
    private const int ActiveRays          = 1400;
    private const int AudioSamples        = 256;
    private const int AudioSourcesPerTick = 48;
    private const int VisibilityPerFrame  = 256;

    private const float MaxRange        = 23f;
    private const float EchoSpeed       = 65f;
    private const float ActiveInterval  = 0.35f;
    private const float AudioInterval   = 0.075f;
    private const float MotionInterval  = 0.12f;
    private const float RefreshInterval = 1.25f;
    private const float FadeDuration    = 0.4f;
    private const float WSpeedAngle     = 2.39996323f;

    private const int SurfaceMask = 1 << (int)UnityLayer.Default             |
                                    1 << (int)UnityLayer.GorillaObject       |
                                    1 << (int)UnityLayer.GorillaInteractable |
                                    1 << (int)UnityLayer.GorillaThrowable    |
                                    1 << (int)UnityLayer.BuilderProp         |
                                    1 << (int)UnityLayer.Prop                |
                                    1 << (int)UnityLayer.RopeSwing;

    private readonly float[]                        audioBuffer    = new float[AudioSamples];
    private readonly Dictionary<AudioSource, float> audioCooldowns = new();
    private readonly List<AudioSource>              audioSources   = new();
    private readonly ParticleSystem.Particle[]      particles      = new ParticleSystem.Particle[MaxPoints];
    private readonly EchoPoint[]                    points         = new EchoPoint[MaxPoints];
    private readonly List<Pulse>                    pulses         = new(MaxPulses);

    private int         audioIndex, pointIndex, visibilityIndex;
    private Rigidbody[] bodies = [];
    private AudioClip   clickClip;
    private AudioSource clickSource;
    private Texture2D   dotTexture;
    private int         echoLayer = -1;

    private GameObject                     echoObject;
    private ParticleSystem                 echoParticles;
    private float                          fade;
    private Material                       fadeMaterial;
    private GameObject                     fadeObject;
    private bool                           initFailed;
    private Material                       material;
    private float                          nextPing, nextAudio, nextMotion, nextRefresh, lastMotionTime;
    private bool                           normalVision = true;
    private Dictionary<Rigidbody, Vector3> objectMotion = new();
    private Color                          originalBackground;
    private CameraClearFlags               originalClearFlags;
    private int                            originalMask;

    private Camera                         playerCamera;
    private Dictionary<Rigidbody, Vector3> previousBodies = new();
    private Dictionary<VRRig, RigMotion>   previousRigs   = new();

    private Dictionary<VRRig, RigMotion> rigMotion = new();

    private VRRig[] rigs = [];
    private bool    wasPressed;

    protected override void Start() => clickClip                = Plugin.Instance.HamburburBundle.LoadAsset<AudioClip>("echolocation");

    protected override void OnEnable()
    {
        nextPing       = nextAudio = nextMotion = nextRefresh = 0f;
        wasPressed     = true;
        lastMotionTime = Time.unscaledTime;
    }

    protected override void LateUpdate()
    {
        if (!GorillaTagger.Instance || !GorillaTagger.Instance.mainCamera)
        {
            RestoreCamera();

            return;
        }

        Camera camera = GorillaTagger.Instance.mainCamera.GetComponent<Camera>();
        if (!camera || !camera.isActiveAndEnabled)
        {
            RestoreCamera();

            return;
        }

        bool trigger = InputManager.Instance.RightTrigger.IsPressed;

        if (initFailed)
            return;

        if (!echoObject && !CreateParticles())
        {
            initFailed = true;

            return;
        }

        if (playerCamera != camera)
        {
            RestoreCamera();
            ClearEchoes();
            CaptureCamera(camera);
            nextRefresh = 0f;
        }

        bool menuOpen = !MenuHandler.Instance || MenuHandler.Instance.MenuOpen;
        UpdateVision(menuOpen);

        if (normalVision)
        {
            wasPressed = trigger;

            return;
        }

        float   now      = Time.unscaledTime;
        Vector3 listener = camera.transform.position;

        if (now >= nextRefresh)
        {
            nextRefresh = now + RefreshInterval;
            int availableLayer = FindEchoLayer(echoObject);
            if (availableLayer < 0)
            {
                RestoreCamera();
                ClearEchoes();
                initFailed = true;

                return;
            }

            if (availableLayer != echoLayer)
            {
                echoLayer        = availableLayer;
                echoObject.layer = echoLayer;
                if (fadeObject)
                    fadeObject.layer = echoLayer;

                camera.cullingMask = 1 << echoLayer;
            }

            RefreshSources(listener);
        }

        if (trigger && !wasPressed && now >= nextPing)
        {
            nextPing = now + ActiveInterval;
            QueuePulse(listener, 1f, MaxRange, ActiveRays, now, true);
            clickSource.PlayOneShot(clickClip, 0.12f);
        }

        wasPressed = trigger;

        if (now >= nextAudio)
        {
            nextAudio = now + AudioInterval;
            UpdateAudio(listener, now);
        }

        if (now >= nextMotion)
        {
            nextMotion = now + MotionInterval;
            UpdateMotion(listener, now);
        }

        UpdatePulses(listener, now);
        UpdateVisibility(listener, now);
        UpdateParticles(now);
    }

    protected override void OnDisable()
    {
        RestoreCamera();
        ClearEchoes();
        rigMotion.Clear();
        objectMotion.Clear();
        previousRigs.Clear();
        previousBodies.Clear();
        audioCooldowns.Clear();
        audioSources.Clear();
        rigs   = [];
        bodies = [];

        if (echoObject)
            Object.Destroy(echoObject);

        if (material)
            Object.Destroy(material);

        if (dotTexture)
            Object.Destroy(dotTexture);

        echoObject    = null;
        echoParticles = null;
        material      = null;
        dotTexture    = null;
        clickSource   = null;
        echoLayer     = -1;
        initFailed    = false;
        audioIndex    = 0;
    }

    private bool CreateParticles()
    {
        Shader shader = Shaders.SpritesDefaultShader;
        if (!shader || !shader.isSupported)
            shader = Shaders.TextShader;

        if (!shader || !shader.isSupported)
            return false;

        echoLayer = FindEchoLayer();

        if (echoLayer < 0)
            return false;

        dotTexture = CreateDotTexture();
        material = new Material(shader)
        {
                name        = "Echolocation Dot Material",
                mainTexture = dotTexture,
                color       = Color.white,
                renderQueue = (int)RenderQueue.Transparent,
        };

        echoObject = new GameObject("Echolocation Cloud")
        {
                layer = echoLayer,
        };

        Object.DontDestroyOnLoad(echoObject);

        echoParticles = echoObject.AddComponent<ParticleSystem>();
        echoParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = echoParticles.main;
        main.playOnAwake     = false;
        main.loop            = false;
        main.startSpeed      = 0f;
        main.maxParticles    = MaxPoints;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode     = ParticleSystemCullingMode.AlwaysSimulate;
        main.useUnscaledTime = true;
        main.gravityModifier = 0f;

        ParticleSystem.EmissionModule emission = echoParticles.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = echoParticles.shape;
        shape.enabled = false;

        ParticleSystemRenderer renderer = echoParticles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial    = material;
        renderer.renderMode        = ParticleSystemRenderMode.Billboard;
        renderer.alignment         = ParticleSystemRenderSpace.View;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows    = false;
        renderer.lightProbeUsage   = LightProbeUsage.Off;
        renderer.minParticleSize   = 0f;
        renderer.maxParticleSize   = 0.12f;
        renderer.SetActiveVertexStreams([
                                                ParticleSystemVertexStream.Position,
                                                ParticleSystemVertexStream.Color,
                                                ParticleSystemVertexStream.UV,
                                        ]);

        echoParticles.Play();
        echoParticles.Pause();

        clickSource              = echoObject.AddComponent<AudioSource>();
        clickSource.playOnAwake  = false;
        clickSource.spatialBlend = 0f;

        return true;
    }

    private int FindEchoLayer(GameObject excluded = null)
    {
        int used = Object.FindObjectsOfType<Renderer>().Where(renderer => renderer.gameObject != excluded && renderer.gameObject != fadeObject).Aggregate(0, (current, renderer) => current | 1 << renderer.gameObject.layer);

        if ((used & 1 << 3) == 0)
            return 3;

        if ((used & 1 << (int)UnityLayer.Bake) == 0)
            return (int)UnityLayer.Bake;

        return -1;
    }

    private void CaptureCamera(Camera camera)
    {
        playerCamera       = camera;
        originalMask       = camera.cullingMask;
        originalClearFlags = camera.clearFlags;
        originalBackground = camera.backgroundColor;
        normalVision       = true;
        fade               = 0f;

        Shader shader = Shaders.SpritesDefaultShader;
        if (!shader || !shader.isSupported)
            return;

        fadeMaterial = new Material(shader)
        {
                color       = Color.clear,
                mainTexture = Texture2D.whiteTexture,
                renderQueue = 5000,
        };

        fadeObject                                  = GameObject.CreatePrimitive(PrimitiveType.Quad);
        fadeObject.name                             = "Echolocation Fade";
        fadeObject.layer                            = echoLayer;
        fadeObject.GetComponent<Collider>().enabled = false;
        Object.Destroy(fadeObject.GetComponent<Collider>());

        Transform transform = fadeObject.transform;
        transform.SetParent(camera.transform, false);
        transform.localPosition = Vector3.forward * (camera.nearClipPlane + 0.05f);
        transform.localRotation = Quaternion.identity;
        transform.localScale    = Vector3.one * Mathf.Max(4f, camera.nearClipPlane * 20f);

        MeshRenderer renderer = fadeObject.GetComponent<MeshRenderer>();
        renderer.sharedMaterial    = fadeMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows    = false;
        fadeObject.SetActive(false);
    }

    private void UpdateVision(bool showWorld)
    {
        if (!fadeObject)
        {
            if (normalVision != showWorld)
                SetVision(showWorld);

            return;
        }

        float step = Time.unscaledDeltaTime / (FadeDuration * 0.5f);
        fade = Mathf.MoveTowards(fade, normalVision != showWorld ? 1f : 0f, step);

        if (fade >= 1f && normalVision != showWorld)
            SetVision(showWorld);

        fadeMaterial.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, fade));
        fadeObject.SetActive(fade > 0f);

        playerCamera.cullingMask = normalVision
                                           ? originalMask | (fade > 0f ? 1 << echoLayer : 0)
                                           : 1 << echoLayer;
    }

    private void SetVision(bool showWorld)
    {
        normalVision = showWorld;

        playerCamera.clearFlags      = showWorld ? originalClearFlags : CameraClearFlags.SolidColor;
        playerCamera.backgroundColor = showWorld ? originalBackground : Color.black;
        playerCamera.cullingMask     = showWorld ? originalMask : 1 << echoLayer;

        ClearEchoes();
        nextRefresh    = 0f;
        lastMotionTime = Time.unscaledTime;
        rigMotion.Clear();
        objectMotion.Clear();
    }

    private void RestoreCamera()
    {
        if (playerCamera)
        {
            playerCamera.cullingMask     = originalMask;
            playerCamera.clearFlags      = originalClearFlags;
            playerCamera.backgroundColor = originalBackground;
        }

        if (fadeObject)
        {
            fadeObject.SetActive(false);
            Object.Destroy(fadeObject);
        }

        if (fadeMaterial)
            Object.Destroy(fadeMaterial);

        playerCamera = null;
        fadeObject   = null;
        fadeMaterial = null;
        normalVision = true;
        fade         = 0f;
    }

    private void RefreshSources(Vector3 listener)
    {
        audioSources.Clear();
        foreach (AudioSource source in Object.FindObjectsOfType<AudioSource>())
        {
            if (source == clickSource || source.spatialBlend < 0.2f)
                continue;

            if ((source.transform.position - listener).sqrMagnitude > MaxRange * MaxRange * 2f)
                continue;

            audioSources.Add(source);
        }

        rigs       = Object.FindObjectsOfType<VRRig>();
        bodies     = Object.FindObjectsOfType<Rigidbody>();
        audioIndex = audioSources.Count == 0 ? 0 : audioIndex % audioSources.Count;

        (rigMotion, previousRigs) = (previousRigs, rigMotion);
        rigMotion.Clear();
        foreach (VRRig rig in rigs)
        {
            if (rig.isLocal || !rig.mainSkin || !rig.mainSkin.enabled)
                continue;

            if ((rig.transform.position - listener).sqrMagnitude > MaxRange * MaxRange * 2f)
                continue;

            rigMotion[rig] = previousRigs.TryGetValue(rig, out RigMotion previous)
                                     ? previous
                                     : ReadRig(rig);
        }

        (objectMotion, previousBodies) = (previousBodies, objectMotion);
        objectMotion.Clear();
        foreach (Rigidbody body in bodies)
        {
            if (body.GetComponentInParent<VRRig>()) 
                continue;

            if ((body.position - listener).sqrMagnitude > MaxRange * MaxRange)
                continue;

            objectMotion[body] = previousBodies.TryGetValue(body, out Vector3 previous)
                                         ? previous
                                         : body.position;
        }

        previousRigs.Clear();
        previousBodies.Clear();
        audioCooldowns.Clear();
    }

    private void UpdateAudio(Vector3 listener, float now)
    {
        int count = audioSources.Count;

        if (count == 0)
            return;

        int budget  = Mathf.Min(count, AudioSourcesPerTick);
        int emitted = 0;

        for (int i = 0; i < budget; i++)
        {
            AudioSource source = audioSources[audioIndex++ % count];

            if (!source || source == clickSource || !source.isPlaying || source.mute ||
                source.volume     <= 0.001f      || source.spatialBlend < 0.2f)
                continue;

            Vector3 origin   = source.transform.position;
            float   distance = Vector3.Distance(listener, origin);

            if (distance > MaxRange || distance > source.maxDistance)
                continue;

            if (audioCooldowns.TryGetValue(source, out float last) && now - last < 0.16f)
                continue;

            source.GetOutputData(audioBuffer, 0);
            float energy                                 = audioBuffer.Sum(sample => sample * sample);

            float rms     = Mathf.Sqrt(energy             / audioBuffer.Length);
            float level   = Mathf.Clamp01(Mathf.Sqrt(rms) * 2.1f);
            float audible = level * GetAttenuation(distance, 5f);

            if (rms < 0.0015f || audible < 0.045f)
                continue;

            float range = Mathf.Lerp(2.5f, 13f, level);
            int   rays  = Mathf.RoundToInt(Mathf.Lerp(48f, 180f, level));

            QueuePulse(origin, level * 0.85f, range, rays, now, false);
            audioCooldowns[source] = now;

            if (IsVisible(listener, origin))
                AddActivity(origin, audible * 0.65f, now + distance / EchoSpeed, 5);

            if (++emitted >= 4)
                break;
        }

        audioIndex %= count;
    }

    private void UpdateMotion(Vector3 listener, float now)
    {
        float dt = Mathf.Max(now - lastMotionTime, MotionInterval);
        lastMotionTime = now;
        int emitted = 0;

        foreach (VRRig rig in rigs)
        {
            if (!rig || rig.isLocal || !rig.mainSkin || !rig.mainSkin.enabled ||
                !rigMotion.TryGetValue(rig, out RigMotion previous))
                continue;

            RigMotion current = ReadRig(rig);
            rigMotion[rig] = current;

            if (emitted >= 5 || (current.Body - listener).sqrMagnitude > MaxRange * MaxRange)
                continue;

            Vector3 origin     = current.Body;
            float   speed      = (current.Body  - previous.Body).magnitude  / dt;
            float   leftSpeed  = (current.Left  - previous.Left).magnitude  / dt;
            float   rightSpeed = (current.Right - previous.Right).magnitude / dt;

            if (leftSpeed > speed)
            {
                speed  = leftSpeed;
                origin = current.Left;
            }

            if (rightSpeed > speed)
            {
                speed  = rightSpeed;
                origin = current.Right;
            }

            if (EmitMotion(origin, speed, listener, now))
                emitted++;
        }

        foreach (Rigidbody body in bodies)
        {
            if (!body || !objectMotion.TryGetValue(body, out Vector3 previous))
                continue;

            Vector3 position = body.position;
            objectMotion[body] = position;

            if (emitted >= 5 || (position - listener).sqrMagnitude > MaxRange * MaxRange)
                continue;

            float speed = (position - previous).magnitude / dt;
            if (EmitMotion(position, speed, listener, now))
                emitted++;
        }
    }

    private bool EmitMotion(Vector3 origin, float speed, Vector3 listener, float now)
    {
        if (speed < 0.65f || speed > 25f || !IsVisible(listener, origin))
            return false;

        float distance = Vector3.Distance(origin, listener);
        float strength = Mathf.InverseLerp(0.65f, 7f, speed) * 0.55f;

        if (strength < 0.06f)
            return false;

        AddActivity(origin, strength * GetAttenuation(distance, 5f), now + distance / EchoSpeed, 4);

        QueuePulse(origin, strength, Mathf.Lerp(2f, 6f, strength), 48, now, false);

        return true;
    }

    private static RigMotion ReadRig(VRRig rig) =>
            new()
            {
                    Body  = rig.mainSkin.bounds.center,
                    Left  = rig.leftHandTransform ? rig.leftHandTransform.position : rig.transform.position,
                    Right = rig.rightHandTransform ? rig.rightHandTransform.position : rig.transform.position,
            };

    private void QueuePulse(Vector3 origin, float strength, float range, int rays, float now, bool active)
    {
        if (pulses.Count >= MaxPulses)
        {
            if (!active)
                return;

            pulses.RemoveAt(pulses.Count - 1);
        }

        Pulse pulse = new()
        {
                Origin    = origin,
                Rotation  = Random.rotationUniform,
                Strength  = strength,
                Range     = range,
                RayCount  = rays,
                EmittedAt = now,
                Active    = active,
        };

        if (active)
            pulses.Insert(0, pulse);
        else
            pulses.Add(pulse);
    }

    private void UpdatePulses(Vector3 listener, float now)
    {
        int budget = RaysPerFrame;
        while (budget > 0 && pulses.Count > 0)
        {
            Pulse pulse = pulses[0];
            if (now - pulse.EmittedAt > 1.1f)
            {
                pulses.RemoveAt(0);

                continue;
            }

            int count = Mathf.Min(budget, pulse.RayCount - pulse.RayIndex);
            for (int i = 0; i < count; i++)
            {
                int     index     = pulse.RayIndex++;
                Vector3 direction = pulse.Rotation * GetRayDirection(index, pulse.RayCount);
                CastRay(pulse, direction, index, listener, now);
            }

            budget -= count;
            if (pulse.RayIndex >= pulse.RayCount)
                pulses.RemoveAt(0);
            else
                pulses[0] = pulse;
        }
    }

    private void CastRay(Pulse pulse, Vector3 direction, int index, Vector3 listener, float now)
    {
        if (!Physics.Raycast(pulse.Origin, direction, out RaycastHit hit, pulse.Range,
                    SurfaceMask, QueryTriggerInteraction.Ignore))
            return;

        float incidence = Mathf.Clamp01(Vector3.Dot(-direction, hit.normal));
        float strength  = pulse.Strength * Mathf.Lerp(0.20f, 1f, Mathf.Sqrt(incidence));
        AddReflection(hit, hit.distance, strength, pulse.EmittedAt, listener, now, pulse.Active);

        if (index % 6 != 0 || strength < 0.25f || hit.distance > pulse.Range * 0.75f)
            return;

        Vector3 reflected = Vector3.Reflect(direction, hit.normal);
        Vector3 origin    = hit.point + hit.normal * 0.025f;
        if (Physics.Raycast(origin, reflected, out RaycastHit bounce, pulse.Range - hit.distance,
                    SurfaceMask, QueryTriggerInteraction.Ignore))
            AddReflection(bounce,    hit.distance + bounce.distance, strength * 0.42f,
                    pulse.EmittedAt, listener,                       now, pulse.Active);
    }

    private void AddReflection(RaycastHit hit,      float travelled, float strength, float emittedAt,
                               Vector3    listener, float now,       bool  active)
    {
        Vector3 point          = hit.point + hit.normal * 0.012f;
        float   returnDistance = Vector3.Distance(listener, point);

        if (returnDistance > MaxRange || !IsVisible(listener, point))
            return;

        float totalDistance = travelled + returnDistance;
        float brightness    = strength * GetAttenuation(totalDistance, 11f);

        if (brightness < 0.025f)
            return;

        float arrival  = Mathf.Max(now, emittedAt + totalDistance / EchoSpeed);
        float lifetime = Mathf.Lerp(0.32f, active ? 1.9f : 1.15f, Mathf.Sqrt(brightness));
        float size     = Mathf.Clamp(0.022f + returnDistance * 0.003f, 0.022f, 0.115f);
        size *= Random.Range(0.7f, 1.3f);

        AddPoint(point, arrival, lifetime, size, brightness);
    }

    private void AddActivity(Vector3 origin, float strength, float arrival, int count)
    {
        if (strength < 0.025f)
            return;

        for (int i = 0; i < count; i++)
        {
            Vector3 point = origin + Random.insideUnitSphere * 0.10f;
            AddPoint(point,                     arrival + Random.Range(0f, 0.035f),
                    Random.Range(0.20f, 0.50f), Random.Range(0.025f, 0.065f),
                    strength * Random.Range(0.55f, 1f));
        }
    }

    private void AddPoint(Vector3 position, float arrival, float lifetime, float size, float brightness)
    {
        points[pointIndex] = new EchoPoint
        {
                Position   = position,
                Arrival    = arrival,
                Lifetime   = lifetime,
                Size       = size,
                Brightness = Mathf.Clamp01(brightness),
                Visible    = true,
        };

        pointIndex = (pointIndex + 1) % MaxPoints;
    }

    private void UpdateVisibility(Vector3 listener, float now)
    {
        for (int i = 0; i < VisibilityPerFrame; i++)
        {
            int           index = visibilityIndex++ % MaxPoints;
            ref EchoPoint point = ref points[index];

            if (point.Lifetime <= 0f || now > point.Arrival + point.Lifetime)
                continue;

            point.Visible = IsVisible(listener, point.Position);
        }

        visibilityIndex %= MaxPoints;
    }

    private void UpdateParticles(float now)
    {
        int count = 0;
        foreach (EchoPoint point in points)
        {
            float age = now - point.Arrival;

            if (!point.Visible || point.Lifetime <= 0f || age < 0f || age >= point.Lifetime)
                continue;

            float progress = age / point.Lifetime;
            float attack   = Mathf.Clamp01(age / 0.025f);
            float fade     = 1f - progress;
            float alpha    = point.Brightness * attack * fade * fade;

            if (alpha < 0.008f)
                continue;

            particles[count++] = new ParticleSystem.Particle
            {
                    position          = point.Position,
                    startColor        = new Color(1f, 1f, 1f, alpha),
                    startSize         = point.Size * Mathf.Lerp(1f, 0.45f, progress),
                    startLifetime     = 10f,
                    remainingLifetime = 10f,
            };
        }

        echoParticles.SetParticles(particles, count);
    }

    private void ClearEchoes()
    {
        pulses.Clear();
        Array.Clear(points, 0, points.Length);
        pointIndex = visibilityIndex = 0;
        if (echoParticles)
            echoParticles.Clear();
    }

    private static bool IsVisible(Vector3 origin, Vector3 target)
    {
        Vector3 offset   = target - origin;
        float   distance = offset.magnitude;

        if (distance < 0.045f)
            return true;

        return !Physics.Raycast(origin, offset / distance, distance - 0.025f,
                       SurfaceMask, QueryTriggerInteraction.Ignore);
    }

    // 4 years of physics just for bs like this
    // https://dbauer.physics.ucla.edu/5b/21-sound-intensity/
    private static float GetAttenuation(float distance, float reference)
    {
        float ratio = distance / reference;

        return 1f / (1f + ratio * ratio);
    }

    private static Vector3 GetRayDirection(int index, int count)
    {
        float y      = 1f - 2f * ((index + 0.5f) / count);
        float radius = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
        float angle  = WSpeedAngle * index;

        return new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
    }

    private static Texture2D CreateDotTexture()
    {
        const int Size = 32;
        Texture2D texture = new(Size, Size, TextureFormat.RGBA32, false)
        {
                name       = "Echo Dot",
                wrapMode   = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
        };

        Color32[] pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx     = (x + 0.5f) / Size * 2f - 1f;
                float dy     = (y + 0.5f) / Size * 2f - 1f;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha  = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(radius));
                pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);

        return texture;
    }

    private struct EchoPoint
    {
        public Vector3 Position;
        public float   Arrival, Lifetime, Size, Brightness;
        public bool    Visible;
    }

    private struct Pulse
    {
        public Vector3    Origin;
        public Quaternion Rotation;
        public float      Strength, Range, EmittedAt;
        public int        RayCount, RayIndex;
        public bool       Active;
    }

    private struct RigMotion
    {
        public Vector3 Body, Left, Right;
    }
}