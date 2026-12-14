using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using static DrainTarPit.Drain.TarPitDrain;
using static DrainTarPit.Drain.TarPitFlow;
using static DrainTarPit.Drain.TarPits;
using static DrainTarPit.Drain.TarPitSettle;

namespace DrainTarPit.Drain;

internal static partial class TarPitHooks
{
    [HarmonyPatch(typeof(LiquidVolume), "GetSurface", typeof(Vector3))]
    private static class Patch_GetSurface
    {
        private static void Postfix(LiquidVolume __instance, Vector3 p, ref float __result)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_GetSurface.Postfix", 2d,
                    $"Patch_GetSurface.Postfix(__instance={__instance}, p={p}, __result={__result})");
            }

            if (!IsLiquid(__instance))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_GetSurface.Postfix:21", 2d,
                        $"Patch_GetSurface.Postfix: returns (line 30) - inputs (__instance={__instance}, p={p}, " +
                        $"__result={__result})");
                }

                return;
            }

            if (!InGrid(__instance, ToGrid(__instance, p)))
            {
                __result = -10000f;
            }
        }
    }

    [HarmonyPatch(typeof(LiquidVolume), "Awake")]
    private static class Patch_Awake
    {
        private static void Postfix(LiquidVolume __instance)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_Awake.Postfix", 2d, $"Patch_Awake.Postfix(__instance={__instance})");
            }

            if (!IsLiquid(__instance))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_Awake.Postfix:32", 2d,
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
        private static void Prefix(LiquidVolume __instance)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_OnDestroy.Prefix", 2d, $"Patch_OnDestroy.Prefix(__instance={__instance})");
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
        private static void Postfix(LiquidVolume __instance)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_Update.Postfix", 2d, $"Patch_Update.Postfix(__instance={__instance})");
            }

            if (!IsLiquid(__instance))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_Update.Postfix:50", 2d,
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
