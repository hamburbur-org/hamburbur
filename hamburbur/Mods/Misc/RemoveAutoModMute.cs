using hamburbur.Mod_Backend;

namespace hamburbur.Mods.Misc;

[hamburburmod("Remove AutoMod Mute", "Removes the mute you get from auto mod", ButtonType.Fixed, AccessSetting.Public, EnabledType.Disabled, 0)]
public class RemoveAutoModMute : hamburburmod
{
    protected override void Pressed() => GorillaTagger.moderationMutedTime = -1f;
}