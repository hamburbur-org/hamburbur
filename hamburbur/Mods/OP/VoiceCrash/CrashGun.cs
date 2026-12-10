using hamburbur.Libs;
using hamburbur.Mod_Backend;
using hamburbur.Tools;

namespace hamburbur.Mods.OP.VoiceCrash;

[hamburburmod("Crash Gun", "Crash someone with bang bang", ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled, 0)]
public class CrashGun : hamburburmod
{
    private readonly GunLib gunLib = new() { ShouldFollow = true, };

    private bool wasShooting;

    protected override void Start() => gunLib.Start();

    protected override void LateUpdate()
    {
        gunLib.LateUpdate();

        if (!gunLib.IsShooting || gunLib.ChosenRig == null)
        {
            wasShooting = false;

            return;
        }

        if (wasShooting)
            return;

        wasShooting = true;

        CrashManager.CrashPlayer(gunLib.ChosenRig.GetPhotonPlayer());
    }

    protected override void OnDisable()
    {
        gunLib.OnDisable();
        wasShooting = false;
    }
}