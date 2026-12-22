using hamburbur.Mod_Backend;
using hamburbur.Patches;

namespace hamburbur.Mods.Misc;

[hamburburmod("Anti Jman Sounds", "Makes it so you cant hear when people play the annoying jman sounds", ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled, 0)]
public class AntiJmanSounds : hamburburmod
{
    protected override void OnEnable()  => AntiJmanSoundsPatch.Enabled = true;
    protected override void OnDisable() => AntiJmanSoundsPatch.Enabled = false;
}