using System;
using System.Collections.Generic;
using GorillaNetworking;
using GorillaTag.CosmeticSystem;
using hamburbur.Managers;
using hamburbur.Mod_Backend;
using UnityEngine;

namespace hamburbur.Mods.Fun;

[hamburburmod(                "Projectile Spray", "Sprays projectiles out your hand", ButtonType.Togglable,
        AccessSetting.Public, EnabledType.Disabled, 0)]
public class ProjectileSpray : hamburburmod
{
    private const float MinimumInterval = 0.25f;
    private const float SyncDelay       = 0.5f;
    private       int   activeIndex     = -1;

    private VRRig activeRig;

    private float nextShotTime;

    private int previousIndex = -1;

    protected override void LateUpdate()
    {
        NetworkSystem network = NetworkSystem.Instance;

        if (!network           ||
            !network.InRoom           ||
            !InputManager.Instance.RightGrip.IsPressed)
        {
            RestoreThrowable();

            return;
        }

        VRRig rig = GorillaTagger.Instance.offlineVRRig;

        SnowballThrowable throwable =
                ChangeProjectileType.Instance?.SelectedProjectile;

        if (!rig || !throwable)
        {
            RestoreThrowable();

            return;
        }

        int projectileIndex = throwable.throwableMakerIndex;

        if (activeRig != rig || activeIndex != projectileIndex)
        {
            RestoreThrowable();

            activeRig     = rig;
            previousIndex = rig.RightThrowableProjectileIndex;
            activeIndex   = projectileIndex;

            rig.RightThrowableProjectileIndex = projectileIndex;

            nextShotTime = Time.time + SyncDelay;

            return;
        }

        if (Time.time < nextShotTime)
            return;

        nextShotTime = Time.time + GetFireInterval(rig);

        LaunchProjectile(rig, throwable);
    }

    private static void LaunchProjectile(
            VRRig             rig,
            SnowballThrowable throwable)
    {
        Transform hand = Tools.Utils.RealRightController;

        Vector3 position = hand.position + hand.forward * 0.1f;
        Vector3 velocity = hand.forward * throwable.maxLinSpeed;

        float   scale = rig.scaleFactor;
        Color32 color = rig.RightThrowableProjectileColor;

        GameObject projectileObject = ObjectPools.instance.Instantiate(
                throwable.projectilePrefab);

        if (!projectileObject)
            return;

        SlingshotProjectile projectile =
                projectileObject.GetComponent<SlingshotProjectile>();

        if (!projectile)
        {
            ObjectPools.instance.Destroy(projectileObject);

            return;
        }

        int projectileCount = ProjectileTracker.AddAndIncrementLocalProjectile(
                projectile,
                velocity,
                position,
                scale);

        projectile.Launch(
                position,
                velocity,
                NetworkSystem.Instance.LocalPlayer,
                false,
                false,
                projectileCount,
                scale,
                throwable.randomizeColor,
                color);

        RoomSystem.SendLaunchProjectile(
                position,
                velocity,
                RoomSystem.ProjectileSource.RightHand,
                projectileCount,
                throwable.randomizeColor,
                color.r,
                color.g,
                color.b,
                color.a);
    }

    private static float GetFireInterval(VRRig rig)
    {
        FXSystemSettings settings = rig.fxSettings;

        if (!settings || settings.callSettings == null)
            return MinimumInterval;

        CallLimiter limiter = settings
                             .callSettings[(int)FXType.Projectile]
                            ?.CallLimitSettings;

        if (limiter is not { callHistoryLength: > 0, })
            return MinimumInterval;

        float interval = limiter.timeCooldown /
                         limiter.callHistoryLength;

        return Mathf.Max(MinimumInterval, interval * 1.1f);
    }

    private void RestoreThrowable()
    {
        if (activeRig &&
            activeRig.RightThrowableProjectileIndex == activeIndex)
            activeRig.RightThrowableProjectileIndex = previousIndex;

        activeRig     = null;
        activeIndex   = -1;
        previousIndex = -1;
    }

    protected override void OnDisable() => RestoreThrowable();
}

[hamburburmod("Projectile Type: ", "Changes the projectile used by the spray", ButtonType.Incremental,
        AccessSetting.Public, EnabledType.Disabled, 0)]
public class ChangeProjectileType : hamburburmod
{
    private readonly List<(int Index, string Name, string Id)> projectiles = [];

    private bool catalogueLoaded;

    private int   requestedIndex = -1;
    private VRRig requestedRig;

    public static ChangeProjectileType Instance { get; private set; }

    public override string ModName
    {
        get
        {
            RefreshProjectiles();

            if (projectiles.Count == 0)
                return AssociatedAttribute.Name + "Loading...";

            (int Index, string Name, string Id) entry =
                    projectiles[Mathf.Clamp(IncrementalValue, 0, projectiles.Count - 1)];

            return $"{AssociatedAttribute.Name}{entry.Name} ({entry.Index})";
        }
    }

    public SnowballThrowable SelectedProjectile
    {
        get
        {
            RefreshProjectiles();

            if (projectiles.Count == 0)
                return null;
            
            VRRig rig = VRRig.LocalRig;

            if (!rig || rig.cosmeticsObjectRegistry == null)
                return null;

            (int Index, string Name, string Id) entry =
                    projectiles[Mathf.Clamp(IncrementalValue, 0, projectiles.Count - 1)];

            SnowballMaker maker = SnowballMaker.rightHandInstance;

            if (!maker)
                return null;

            foreach (SnowballThrowable throwable in maker.snowballs)
            {
                if (!throwable ||
                    throwable.throwableMakerIndex != entry.Index)
                    continue;

                return throwable;
            }

            if (requestedIndex == entry.Index && requestedRig == rig)
                return null;

            rig.cosmeticsObjectRegistry.Cosmetic(entry.Id);

            requestedIndex = entry.Index;
            requestedRig   = rig;


            return null;
        }
    }

    protected override void Start() => Instance = this;

    protected override void Increment()
    {
        RefreshProjectiles();

        if (projectiles.Count == 0)
            return;

        IncrementalValue = (IncrementalValue + 1) % projectiles.Count;
    }

    protected override void Decrement()
    {
        RefreshProjectiles();

        if (projectiles.Count == 0)
            return;

        IncrementalValue--;

        if (IncrementalValue < 0)
            IncrementalValue = projectiles.Count - 1;
    }

    private void RefreshProjectiles()
    {
        if (catalogueLoaded ||
            !CosmeticsV2Spawner_Dirty.isPrepared ||
            !CosmeticsController.hasInstance)
            return;

        CosmeticInfoV2[] catalogue = CosmeticsController.instance.v2_allCosmetics;
        if (catalogue == null || catalogue.Length == 0)
            return;

        HashSet<int> registeredIndices = [];

        projectiles.Clear();

        foreach (CosmeticInfoV2 info in catalogue)
        {
            if (!info.isThrowable)
                continue;

            if (!CosmeticsV2Spawner_Dirty.GetPlayfabIdFromThrowableIndex(
                        false, info.throwableIndex, out string cosmeticId))
                continue;

            if (!registeredIndices.Add(info.throwableIndex))
                continue;

            string name = info.displayName
                              .Replace("Throwable",  "", StringComparison.OrdinalIgnoreCase)
                              .Replace("Right Hand", "", StringComparison.OrdinalIgnoreCase)
                              .Replace("Left Hand",  "", StringComparison.OrdinalIgnoreCase)
                              .Replace("RIGHT",      "", StringComparison.OrdinalIgnoreCase)
                              .Replace("LEFT",       "", StringComparison.OrdinalIgnoreCase)
                              .Trim()
                              .TrimEnd('.');

            projectiles.Add((info.throwableIndex, name, cosmeticId));
        }

        projectiles.Sort((a, b) =>
                string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

        catalogueLoaded = projectiles.Count > 0;
    }
}