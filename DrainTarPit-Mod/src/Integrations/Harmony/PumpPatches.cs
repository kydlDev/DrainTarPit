using System.Collections.Generic;
using System.Reflection;
using DrainTarPit.Building;
using DrainTarPit.Drain;
using DrainTarPit.Effects;
using KydlCore.Common;
using HarmonyLib;
using UnityEngine;

namespace DrainTarPit.Pump
{
    /// Lets the pump play the Exit clip before the player is released, and cleans up when the player leaves.
    [HarmonyPatch(typeof(Player), "AttachStop")]
    static class Patch_PlayerAttachStop
    {
        static bool Prefix(Player __instance)
        {
            var c = PumpController.For(__instance);
            return c == null || c.AllowAttachStop();
        }

        static void Postfix(Player __instance)
        {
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
            if (PumpHandIK.Pinned.Count == 0) return true;
            var p = FChar.GetValue(__instance) as Player;
            return !PumpHandIK.IsPinned(p);
        }
    }

}
