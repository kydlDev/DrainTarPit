// PumpPatches.cs - / Lets the pump play the Exit clip before the player is released, and cleans up when ...

using System;
using System.Reflection;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;

namespace DrainTarPit.Pump;

/// Lets the pump play the Exit clip before the player is released, and cleans up when the player leaves.
[HarmonyPatch(typeof(Player), "AttachStop")]
internal static class Patch_PlayerAttachStop
{
    private const double LogSeconds = 2d;

    internal static bool Prefix(Player __instance)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Patch_PlayerAttachStop.Prefix", LogSeconds,
                $"Patch_PlayerAttachStop.Prefix(__instance={__instance})");
        }

        var c = PumpController.For(__instance);
        {
            bool prefix = c == null || c.AllowAttachStop();
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_PlayerAttachStop.Prefix:21", LogSeconds,
                    $"Patch_PlayerAttachStop.Prefix: returns {prefix} (line 26)");
            }

            return prefix;
        }
    }

    internal static void Postfix(Player __instance)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Patch_PlayerAttachStop.Postfix", LogSeconds,
                $"Patch_PlayerAttachStop.Postfix(__instance={__instance})");
        }

        var c = PumpController.For(__instance);
        if (c != null && !__instance.IsAttached())
        {
            c.OnDetached();
        }
    }
}

/// Getting hit while pumping throws the player off the pump (no Exit clip). Player.OnDamaged runs when damage was
/// applied.
[HarmonyPatch(typeof(Player), "OnDamaged")]
internal static class Patch_PumpUserDamaged
{
    private const double LogSeconds = 2d;


    internal static void Postfix(Player __instance)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Patch_PumpUserDamaged.Postfix", LogSeconds,
                $"Patch_PumpUserDamaged.Postfix(__instance={__instance})");
        }

        var c = PumpController.For(__instance);
        if (c != null)
        {
            c.OnUserDamaged();
        }
    }
}

/// While the hands are pinned to the lever the vanilla look-at IK (CharacterAnimEvent.OnAnimatorIK: head + body follow
/// the camera) is skipped. It twisted the spine towards the camera every frame, so the shoulders - and with them the
/// arm IK and the back bend - moved with every camera movement (flicker, worst with the camera at the side). The head
/// simply keeps the animation's pose while pumping.
[HarmonyPatch]
internal static class Patch_NoLookIkOnPump
{
    private const double LogSeconds = 2d;


    private static readonly FieldInfo FChar = AccessTools.Field(typeof(CharacterAnimEvent), "m_character");

    internal static bool Prepare()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Patch_NoLookIkOnPump.Prepare(): tick={Environment.TickCount}");
        }

        return FChar != null && AccessTools.Method(typeof(CharacterAnimEvent), "OnAnimatorIK") != null;
    }

    internal static MethodBase TargetMethod()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Patch_NoLookIkOnPump.TargetMethod(): tick={Environment.TickCount}");
        }

        return AccessTools.Method(typeof(CharacterAnimEvent), "OnAnimatorIK");
    }

    internal static bool Prefix(CharacterAnimEvent __instance)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Patch_NoLookIkOnPump.Prefix", LogSeconds,
                $"Patch_NoLookIkOnPump.Prefix(__instance={__instance})");
        }

        if (PumpHandIK.Pinned.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_NoLookIkOnPump.Prefix:58", LogSeconds,
                    $"Patch_NoLookIkOnPump.Prefix: returns true (line 103) - inputs (__instance={__instance})");
            }

            return true;
        }

        var p = FChar.GetValue(__instance) as Player;
        {
            bool prefix = !PumpHandIK.IsPinned(p);
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_NoLookIkOnPump.Prefix:60", LogSeconds,
                    $"Patch_NoLookIkOnPump.Prefix: returns {prefix} (line 115)");
            }

            return prefix;
        }
    }
}
