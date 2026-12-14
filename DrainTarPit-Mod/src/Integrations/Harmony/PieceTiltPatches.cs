// PieceTiltPatches.cs - Patch_Update Placement Ghost

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Building;

[HarmonyPatch(typeof(Player), "UpdatePlacementGhost")]
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
internal static class Patch_UpdatePlacementGhost
{
    private const double Number22 = 2d;

    private static void Prefix(Player __instance)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Patch_UpdatePlacementGhost.Prefix", Number22,
                $"Patch_UpdatePlacementGhost.Prefix(__instance={__instance})");
        }

        PieceTilt.TrackGhost(__instance);
        PieceTilt.GhostIsDtp = PieceTilt.IsDtpGhost(__instance);
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo euler = AccessTools.Method(typeof(Quaternion), "Euler",
            new[] { typeof(float), typeof(float), typeof(float) });
        MethodInfo replacement = AccessTools.Method(typeof(PieceTilt), "Euler");
        FieldInfo degrees = AccessTools.Field(typeof(Player), "m_placeRotationDegrees");

        var code = new List<CodeInstruction>(instructions);
        int patched = 0;
        for (int i = 0; i < code.Count; i++)
        {
            var mi = code[i].operand as MethodInfo;
            if (code[i].opcode != OpCodes.Call || mi == null || mi != euler)
            {
                continue;
            }

            // only the yaw one: m_placeRotationDegrees is loaded shortly before the call
            bool yaw = false;
            for (int j = Math.Max(0, i - 8); j < i; j++)
            {
                if (code[j].opcode == OpCodes.Ldfld && code[j].operand as FieldInfo == degrees)
                {
                    yaw = true;
                    break;
                }
            }

            if (!yaw)
            {
                continue;
            }

            code[i].operand = replacement;
            patched++;
        }

        if (patched == 0)
        {
            ModLog.Error(
                $"PieceTilt: could not find the yaw Quaternion.Euler call in Player.UpdatePlacementGhost - vertical " +
                $"rotation disabled (game update?), patched={patched}.");
        }
        else
        {
            ModLog.Verbose("PieceTilt: patched " + patched + " Euler call(s) in UpdatePlacementGhost.");
        }

        return code;
    }
}

[HarmonyPatch(typeof(Player), "UpdatePlacement")]
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
internal static class Patch_UpdatePlacement
{
    private const double Number2 = 2d;

    private static void Prefix(Player __instance, ref int __state)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Patch_UpdatePlacement.Prefix", Number2,
                $"Patch_UpdatePlacement.Prefix(__instance={__instance}, __state={__state})");
        }

        __state = PieceTilt.GetPlaceRotation(__instance);
    }

    private static void Postfix(Player __instance, bool takeInput, int __state)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Patch_UpdatePlacement.Postfix", Number2,
                $"Patch_UpdatePlacement.Postfix(__instance={__instance}, takeInput={takeInput}, __state={__state})");
        }

        PieceTilt.HandleInput(__instance, takeInput, __state);
    }
}
