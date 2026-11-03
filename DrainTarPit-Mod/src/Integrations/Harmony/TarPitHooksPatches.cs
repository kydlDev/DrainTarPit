using System.Collections.Generic;
using KydlCore.Common;
using HarmonyLib;
using UnityEngine;
using static DrainTarPit.Drain.TarPits;
using static DrainTarPit.Drain.TarPitDrain;
using static DrainTarPit.Drain.TarPitFlow;
using static DrainTarPit.Drain.TarPitSettle;

namespace DrainTarPit.Drain
{
    internal static partial class TarPitHooks
    {
        [HarmonyPatch(typeof(LiquidVolume), "GetSurface", new[] { typeof(Vector3) })]
        static class Patch_GetSurface
        {
            static void Postfix(LiquidVolume __instance, Vector3 p, ref float __result)
            {
                if (!IsLiquid(__instance)) return;
                if (!InGrid(__instance, ToGrid(__instance, p))) __result = -10000f;
            }
        }

        [HarmonyPatch(typeof(LiquidVolume), "Awake")]
        static class Patch_Awake
        {
            static void Postfix(LiquidVolume __instance)
            {
                if (!IsLiquid(__instance)) return;
                if (!All.Contains(__instance)) All.Add(__instance);
                EnsureRegistered(__instance);
            }
        }

        [HarmonyPatch(typeof(LiquidVolume), "OnDestroy")]
        static class Patch_OnDestroy
        {
            static void Prefix(LiquidVolume __instance) { All.Remove(__instance); Registered.Remove(__instance); RefillTimers.Remove(__instance); SettleTimers.Remove(__instance); UnboostIfDone(__instance, true); PoolHooks.RaiseDestroyed(__instance); }
        }

        [HarmonyPatch(typeof(LiquidVolume), "Update")]
        static class Patch_Update
        {
            static void Postfix(LiquidVolume __instance)
            {
                if (!IsLiquid(__instance)) return;
                EnsureRegistered(__instance);
                if (Boosted.Count > 0) UnboostIfDone(__instance, false);
                RefillTick(__instance, Time.deltaTime);
                float next; SettleTimers.TryGetValue(__instance, out next);
                if (Time.time >= next) { SettleTimers[__instance] = Time.time + 1f; SettleFloaters(__instance); }
                PoolHooks.RaiseUpdate(__instance);                               // WaterAndTarPools: deposits, runoff, films, mesh
            }
        }

    }
}
