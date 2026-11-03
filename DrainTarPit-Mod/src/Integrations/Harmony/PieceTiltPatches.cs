using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using KydlCore.Common;
using HarmonyLib;
using UnityEngine;

namespace DrainTarPit.Building
{
    [HarmonyPatch(typeof(Player), "UpdatePlacementGhost")]
    internal static class Patch_UpdatePlacementGhost
    {
        static void Prefix(Player __instance) { PieceTilt.TrackGhost(__instance); PieceTilt.GhostIsDtp = PieceTilt.IsDtpGhost(__instance); }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var euler = AccessTools.Method(typeof(Quaternion), "Euler", new[] { typeof(float), typeof(float), typeof(float) });
            var replacement = AccessTools.Method(typeof(PieceTilt), "Euler");
            var degrees = AccessTools.Field(typeof(Player), "m_placeRotationDegrees");

            var code = new List<CodeInstruction>(instructions);
            int patched = 0;
            for (int i = 0; i < code.Count; i++)
            {
                var mi = code[i].operand as MethodInfo;
                if (code[i].opcode != OpCodes.Call || mi == null || mi != euler) continue;
                // only the yaw one: m_placeRotationDegrees is loaded shortly before the call
                bool yaw = false;
                for (int j = System.Math.Max(0, i - 8); j < i; j++)
                    if (code[j].opcode == OpCodes.Ldfld && (code[j].operand as FieldInfo) == degrees) { yaw = true; break; }
                if (!yaw) continue;
                code[i].operand = replacement;
                patched++;
            }
            if (patched == 0) ModLog.Error("PieceTilt: could not find the yaw Quaternion.Euler call in Player.UpdatePlacementGhost - vertical rotation disabled (game update?).");
            else ModLog.Verbose("PieceTilt: patched " + patched + " Euler call(s) in UpdatePlacementGhost.");
            return code;
        }
    }

    [HarmonyPatch(typeof(Player), "UpdatePlacement")]
    internal static class Patch_UpdatePlacement
    {
        static void Prefix(Player __instance, ref int __state) { __state = PieceTilt.GetPlaceRotation(__instance); }
        static void Postfix(Player __instance, bool takeInput, int __state) { PieceTilt.HandleInput(__instance, takeInput, __state); }
    }

}
