// TarPitHooksPatches.cs - Tar Pit Hooks

using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using static DrainTarPit.Drain.TarPitDrain;
using static DrainTarPit.Drain.TarPitFlow;
using static DrainTarPit.Drain.TarPits;
using static DrainTarPit.Drain.TarPitSettle;

namespace DrainTarPit.Drain;

[SuppressMessage("Major Code Smell",
    "S3218:Inner class members should not shadow outer class \"static\" or type members",
    Justification = "Nested type field deliberately mirrors the outer name")]
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
internal static partial class TarPitHooks
{
    [HarmonyPatch(typeof(LiquidVolume), "GetSurface", typeof(Vector3))]
    private static class Patch_GetSurface
    {
        private const float Number10000 = 10000f;
        private const double Number24 = 2d;

        private static void Postfix(LiquidVolume __instance, Vector3 p, ref float __result)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_GetSurface.Postfix", Number24,
                    $"Patch_GetSurface.Postfix(__instance={__instance}, p={p}, __result={__result})");
            }

            if (!IsLiquid(__instance))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_GetSurface.Postfix:21", Number24,
                        $"Patch_GetSurface.Postfix: returns (line 30) - inputs (__instance={__instance}, p={p}, " +
                        $"__result={__result})");
                }

                return;
            }

            if (!InGrid(__instance, ToGrid(__instance, p)))
            {
                __result = -Number10000;
            }
        }
    }

    [HarmonyPatch(typeof(LiquidVolume), "Awake")]
    private static class Patch_Awake
    {
        private const double Number23 = 2d;

        private static void Postfix(LiquidVolume __instance)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_Awake.Postfix", Number23, $"Patch_Awake.Postfix(__instance={__instance})");
            }

            if (!IsLiquid(__instance))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_Awake.Postfix:32", Number23,
                        $"Patch_Awake.Postfix: returns (line 59) - inputs (__instance={__instance})");
                }

                return;
            }

            if (!All.Contains(__instance))
            {
                All.Add(__instance);
            }

            EnsureRegistered(__instance);
        }
    }

    [HarmonyPatch(typeof(LiquidVolume), "OnDestroy")]
    private static class Patch_OnDestroy
    {
        private const double Number22 = 2d;

        private static void Prefix(LiquidVolume __instance)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_OnDestroy.Prefix", Number22, $"Patch_OnDestroy.Prefix(__instance={__instance})");
            }

            All.Remove(__instance);
            Registered.Remove(__instance);
            RefillTimers.Remove(__instance);
            SettleTimers.Remove(__instance);
            UnboostIfDone(__instance, true);
            PoolHooks.RaiseDestroyed(__instance);
        }
    }

    [HarmonyPatch(typeof(LiquidVolume), "Update")]
    private static class Patch_Update
    {
        private const double Number2 = 2d;

        private static void Postfix(LiquidVolume __instance)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_Update.Postfix", Number2, $"Patch_Update.Postfix(__instance={__instance})");
            }

            if (!IsLiquid(__instance))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_Update.Postfix:50", Number2,
                        $"Patch_Update.Postfix: returns (line 104) - inputs (__instance={__instance})");
                }

                return;
            }

            EnsureRegistered(__instance);
            if (Boosted.Count > 0)
            {
                UnboostIfDone(__instance, false);
            }

            RefillTick(__instance, Time.deltaTime);
            float next;
            SettleTimers.TryGetValue(__instance, out next);
            if (Time.time >= next)
            {
                SettleTimers[__instance] = Time.time + 1f;
                SettleFloaters(__instance);
            }

            PoolHooks.RaiseUpdate(__instance); // WaterAndTarPools: deposits, runoff, films, mesh
        }
    }
}
