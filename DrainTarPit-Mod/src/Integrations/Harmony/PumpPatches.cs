using System.Collections.Generic;
using System.Reflection;
using DrainTarPit.Building;
using DrainTarPit.Drain;
using DrainTarPit.Effects;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using DrainTarPit.Core;

namespace DrainTarPit.Pump;

/// Lets the pump play the Exit clip before the player is released, and cleans up when the player leaves.
[HarmonyPatch(typeof(Player), "AttachStop")]
static class Patch_PlayerAttachStop
{
    static bool Prefix(Player __instance)
    {
        if (RuleLog.IsOn()) ModLog.Every("Patch_PlayerAttachStop.Prefix", 2d, $"Patch_PlayerAttachStop.Prefix(__instance={__instance})");
        var c = PumpController.For(__instance);
        { var returnedAt21 = c == null || c.AllowAttachStop(); if (RuleLog.IsOn()) ModLog.Every("Patch_PlayerAttachStop.Prefix:21", 2d, $"Patch_PlayerAttachStop.Prefix: returns {returnedAt21} (line 21)"); return returnedAt21; }
    }

    static void Postfix(Player __instance)
    {
        if (RuleLog.IsOn()) ModLog.Every("Patch_PlayerAttachStop.Postfix", 2d, $"Patch_PlayerAttachStop.Postfix(__instance={__instance})");
        var c = PumpController.For(__instance);
        if (c != null && !__instance.IsAttached()) c.OnDetached();
    }
}

/// Getting hit while pumping throws the player off the pump (no Exit clip). Player.OnDamaged runs when damage was applied.
[HarmonyPatch(typeof(Player), "OnDamaged")]
static class Patch_PumpUserDamaged
{
    static void Postfix(Player __instance)
    {
        if (RuleLog.IsOn()) ModLog.Every("Patch_PumpUserDamaged.Postfix", 2d, $"Patch_PumpUserDamaged.Postfix(__instance={__instance})");
        var c = PumpController.For(__instance);
        if (c != null) c.OnUserDamaged();
    }
}

/// While the hands are pinned to the lever the vanilla look-at IK (CharacterAnimEvent.OnAnimatorIK: head + body follow the camera) is skipped.
/// It twisted the spine towards the camera every frame, so the shoulders - and with them the arm IK and the back bend - moved with every
/// camera movement (flicker, worst with the camera at the side). The head simply keeps the animation's pose while pumping.
[HarmonyPatch]
static class Patch_NoLookIkOnPump
{
    static readonly FieldInfo FChar = AccessTools.Field(typeof(CharacterAnimEvent), "m_character");

    static bool Prepare() { return FChar != null && AccessTools.Method(typeof(CharacterAnimEvent), "OnAnimatorIK") != null; }
    static MethodBase TargetMethod() { return AccessTools.Method(typeof(CharacterAnimEvent), "OnAnimatorIK"); }

    static bool Prefix(CharacterAnimEvent __instance)
    {
        if (RuleLog.IsOn()) ModLog.Every("Patch_NoLookIkOnPump.Prefix", 2d, $"Patch_NoLookIkOnPump.Prefix(__instance={__instance})");
        if (PumpHandIK.Pinned.Count == 0) { if (RuleLog.IsOn()) ModLog.Every("Patch_NoLookIkOnPump.Prefix:58", 2d, $"Patch_NoLookIkOnPump.Prefix: returns true (line 58) - inputs (__instance={__instance})"); return true; }
        var p = FChar.GetValue(__instance) as Player;
        { var returnedAt60 = !PumpHandIK.IsPinned(p); if (RuleLog.IsOn()) ModLog.Every("Patch_NoLookIkOnPump.Prefix:60", 2d, $"Patch_NoLookIkOnPump.Prefix: returns {returnedAt60} (line 60)"); return returnedAt60; }
    }
}
