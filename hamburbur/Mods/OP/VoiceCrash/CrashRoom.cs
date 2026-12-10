using hamburbur.GUI;
using hamburbur.Mod_Backend;
using hamburbur.Plugins;

namespace hamburbur.Mods.OP.VoiceCrash;

[hamburburmod("Crash Room", "Crash an entire room without being in the room", ButtonType.Fixed, AccessSetting.Public, EnabledType.Disabled, 0)]
public class CrashRoom : hamburburmod
{
    protected override void Pressed() =>
            ButtonHandler.Instance.Prompt(new PromptData(
                    PromptType.Keyboard,
                    "Enter room code to crash",
                    CrashManager.CrashRoom,
                    null));
}