using GorillaLocomotion;
using hamburbur.Libs;
using hamburbur.Mod_Backend;
using hamburbur.Tools;
using UnityEngine;

namespace hamburbur.Mods.OP;

[hamburburmod("Projectile Crash Gun [D!]", "Crash them",
        ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled, 0)]
public class ProjectileCrash : hamburburmod
{
    private static int     ProjectileId => 29;
    private static Vector3 Origin       { get; } = new(-58.9661f, 3.71f, -67.953f);
    private static Vector3 Direction    { get; } = Vector3.down;
    private static float   Speed        => 50f;

    private const float MinimumInterval = 0.1f;
    private const float SyncDelay       = 0.5f;

    private readonly GunLib gunLib = new() { ShouldFollow = true, };

    private VRRig activeRig;
    private VRRig requestedRig;

    private int activeIndex    = -1;
    private int previousIndex  = -1;
    private int requestedIndex = -1;

    private float nextShotTime;

    protected override void Start() => gunLib.Start();

    protected override void LateUpdate()
    {
        gunLib.LateUpdate();

        if (!gunLib.IsShooting)
        {
            RestoreThrowable();
            
            if (!RigUtils.IsRigEnabled)
                RigUtils.ToggleRig(true);

            return;
        }

        VRRig target = gunLib.ChosenRig;

        if (!target || target.Creator == null)
            return;

        VRRig rig = VRRig.LocalRig;

        if (!rig)
            return;

        SnowballThrowable throwable = GetProjectile(rig, ProjectileId);

        if (!throwable)
            return;

        if (activeRig != rig || activeIndex != ProjectileId)
        {
            RestoreThrowable();

            activeRig     = rig;
            previousIndex = rig.RightThrowableProjectileIndex;
            activeIndex   = ProjectileId;

            rig.RightThrowableProjectileIndex = ProjectileId;

            nextShotTime = Mathf.Max(nextShotTime, Time.time + SyncDelay);
            return;
        }

        if (Time.time < nextShotTime)
            return;

        Vector3 velocity = Direction.normalized * Mathf.Max(0f, Speed);

        if (Vector3.Distance(GTPlayer.Instance.transform.position, Origin) > 3.5f)
        {
            RigUtils.ToggleRig(false);
            RigUtils.RigPosition = Origin + Vector3.down * 1f;
        }
        else if (!RigUtils.IsRigEnabled)
        {
            RigUtils.ToggleRig(true);
        }

        velocity = rig.ClampVelocityRelativeToPlayerSafe(velocity, 50f);

        if (!LaunchProjectile(target.Creator, rig, throwable, Origin, velocity))
            return;

        nextShotTime = Time.time + GetFireInterval(rig);
    }

    private SnowballThrowable GetProjectile(VRRig rig, int projectileId)
    {
        SnowballMaker maker = SnowballMaker.rightHandInstance;

        if (!maker)
            return null;

        foreach (SnowballThrowable throwable in maker.snowballs)
            if (throwable && throwable.throwableMakerIndex == projectileId)
                return throwable;

        if (requestedRig == rig && requestedIndex == projectileId)
            return null;

        if (!CosmeticsV2Spawner_Dirty.GetPlayfabIdFromThrowableIndex(
                    false, projectileId, out string cosmeticId))
            return null;

        if (rig.cosmeticsObjectRegistry == null)
            return null;

        rig.cosmeticsObjectRegistry.Cosmetic(cosmeticId);

        requestedRig   = rig;
        requestedIndex = projectileId;

        return null;
    }

    private static bool LaunchProjectile(
            NetPlayer         target,
            VRRig             rig,
            SnowballThrowable throwable,
            Vector3           position,
            Vector3           velocity)
    {
        LoopingArray<ProjectileTracker.ProjectileInfo> projectiles =
                ProjectileTracker.m_localProjectiles;

        SlingshotProjectile previousProjectile =
                projectiles[projectiles.CurrentIndex].projectileInstance;

        if (previousProjectile &&
            previousProjectile.gameObject.activeSelf &&
            previousProjectile.projectileOwner == NetworkSystem.Instance.LocalPlayer)
            return false;

        ProjectileTracker.ProjectileInfo empty = default;

        int projectileCount = projectiles.AddAndIncrement(in empty);

        Color32 color = rig.RightThrowableProjectileColor;

        object[] data =
        [
            position,
            velocity,
            RoomSystem.ProjectileSource.RightHand,
            projectileCount,
            throwable.randomizeColor,
            color.r,
            color.g,
            color.b,
            color.a,
        ];

        RoomSystem.SendEvent(
                RoomSystem.Events.PROJECTILE,
                data,
                in target,
                reliable: false);

        return true;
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

        return Mathf.Max(MinimumInterval, interval * 0.9f);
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

    protected override void OnDisable()
    {
        gunLib.OnDisable();
        RestoreThrowable();
        
        if (!RigUtils.IsRigEnabled)
            RigUtils.ToggleRig(true);

        requestedRig   = null;
        requestedIndex = -1;
    }
}