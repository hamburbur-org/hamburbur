using System.Linq;
using hamburbur.Mod_Backend;
using hamburbur.Tools;
using UnityEngine;

namespace hamburbur.Mods.Multiplayer;

[hamburburmod("Bone ESP", "ESP but its their bones", ButtonType.Togglable, AccessSetting.Public, EnabledType.Disabled,
        0)]
public class Boners : hamburburmod
{
    protected override void OnEnable()
    {
        foreach (VRRig rig in VRRigCache.m_activeRigs.Where(rig => !rig.IsLocalRig()))
            SkellonifyRig(rig);

        RigUtils.OnRigLoaded   += SkellonifyRig;
        RigUtils.OnRigUnloaded += UnSkellonifyRig;
    }

    protected override void OnDisable()
    {
        RigUtils.OnRigLoaded   -= SkellonifyRig;
        RigUtils.OnRigUnloaded -= UnSkellonifyRig;

        foreach (VRRig rig in VRRigCache.m_activeRigs.Where(rig => !rig.IsLocalRig()))
            UnSkellonifyRig(rig);
    }

    private void SkellonifyRig(VRRig rig)
    {
        rig.skeleton.enabled                  = true;
        rig.skeleton.renderer.enabled         = true;
        rig.skeleton.renderer.material.shader = Shaders.TextShader;
        rig.skeleton.renderer.material.color  = rig.GetTrueColour();
    }

    private void UnSkellonifyRig(VRRig rig)
    {
        rig.skeleton.enabled                  = false;
        rig.skeleton.renderer.enabled         = false;
        rig.skeleton.renderer.material.shader = Shaders.UberShader;
    }
}