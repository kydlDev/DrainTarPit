// TarLevelPatches.cs - Tar Level

using System;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Drain;

internal static partial class TarLevel
{
    [HarmonyPatch(typeof(Character), "SetLiquidLevel")]
    internal static class Patch_SetLiquidLevel
    {
        private const double LogSeconds = 2d;

        /// True when the call is one this patch tracks: a Tar or Water level (water pools write m_waterLevel the same
        /// way, and compete with the ocean's WaterVolume).
        private static bool IsTracked(Character instance, LiquidType type)
        {
            bool tracked = instance != null && (type == LiquidType.Tar || type == LiquidType.Water);
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_SetLiquidLevel.IsTracked", LogSeconds,
                    $"Patch_SetLiquidLevel.IsTracked: returns {tracked} (instance={instance}, type={type})");
            }

            return tracked;
        }

        private static void Record(Stamp st, bool water, float time, float level)
        {
            if (water)
            {
                st.WaterTime = time;
                st.WaterLevel = level;
            }
            else
            {
                st.Time = time;
                st.Level = level;
            }

            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_SetLiquidLevel.Record", LogSeconds,
                    $"Patch_SetLiquidLevel.Record: water={water}, time={time}, level={level}");
            }
        }

        // __0 = level, __1 = type: read by position (the parameter names differ between game versions). Not __args: it
        // makes an array and two boxes per call, about 30 times per frame.
        internal static bool Prefix(Character __instance, float __0, LiquidType __1)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_SetLiquidLevel.Prefix", LogSeconds,
                    $"Patch_SetLiquidLevel.Prefix(__instance={__instance}, level={__0}, type={__1})");
            }

            bool pass = true;
            if (IsTracked(__instance, __1))
            {
                bool water = __1 == LiquidType.Water;
                float level = __0;
                Stamp st = Stamps.GetOrCreateValue(__instance);
                float now = Time.fixedTime;
                float lastTime = water ? st.WaterTime : st.Time, lastLevel = water ? st.WaterLevel : st.Level;
                if (!_inUpdate && level <= ExitLevel) // a real exit: nothing tracks the character any more
                {
                    Record(st, water, -1f, level);
                }
                else if (Mathf.Approximately(lastTime, now) && lastLevel > level)
                {
                    pass = false; // another volume already gave a higher level in this step
                }
                else
                {
                    Record(st, water, now, level);
                }
            }

            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_SetLiquidLevel.Prefix:34", LogSeconds,
                    $"Patch_SetLiquidLevel.Prefix: returns {pass} (line 118) - inputs (__instance={__instance}, " +
                    $"level={__0}, type={__1})");
            }

            return pass;
        }
    }

    /// Marks the surface updates (see above) and first drops the entries that no longer belong to the surface
    /// (TarPitTracking.PurgeStale).
    [HarmonyPatch(typeof(LiquidSurface), "UpdateFloaters")]
    internal static class Patch_UpdateFloaters
    {
        private const double LogSeconds = 2d;


        internal static void Prefix(LiquidSurface __instance)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_LiquidSurfaceUpdate.Prefix", LogSeconds,
                    $"Patch_LiquidSurfaceUpdate.Prefix: purging stale entries of surface={__instance}");
            }

            _inUpdate = false; // the purge replays OnTriggerExit: its -10000 is an exit
            try
            {
                TarPitTracking.PurgeStale(__instance);
                TarPitTracking.AdoptSubmerged(__instance);
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("PurgeStale: " + e.Message);
                }
            }

            _inUpdate = true;
        }

        internal static void Finalizer()
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Patch_UpdateFloaters.Finalizer(): tick={Environment.TickCount}");
            }

            _inUpdate = false;
        } // also when the game's own loop throws
    }

    /// Enter / exit are counted per COLLIDER (TarPitTracking "the game's liquid counter"): a re-reported enter of a
    /// collider that is already inside and an exit of a collider that was already released are skipped, so the game's
    /// counter can reach exactly 0 again and reset the level.
    [HarmonyPatch(typeof(LiquidSurface), "OnTriggerEnter")]
    internal static class Patch_OnTriggerEnter
    {
        private const double LogSeconds = 2d;


        internal static bool Prefix(LiquidSurface __instance, object[] __args)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_OnTriggerEnter.Prefix", LogSeconds,
                    $"Patch_OnTriggerEnter.Prefix(__instance={__instance}, __args={__args})");
            }

            Collider col = __args != null && __args.Length > 0 ? __args[0] as Collider : null;
            {
                bool allowEnter = TarPitTracking.AllowEnter(__instance, col);
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_OnTriggerEnter.Prefix:62", LogSeconds,
                        $"Patch_OnTriggerEnter.Prefix: returns {allowEnter} (line 184)");
                }

                return allowEnter;
            }
        }
    }

    [HarmonyPatch(typeof(LiquidSurface), "OnTriggerExit")]
    internal static class Patch_OnTriggerExit
    {
        private const double LogSeconds = 2d;


        internal static bool Prefix(LiquidSurface __instance, object[] __args)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_OnTriggerExit.Prefix", LogSeconds,
                    $"Patch_OnTriggerExit.Prefix(__instance={__instance}, __args={__args})");
            }

            Collider col = __args != null && __args.Length > 0 ? __args[0] as Collider : null;
            {
                bool allowExit = TarPitTracking.AllowExit(__instance, col);
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_OnTriggerExit.Prefix:73", LogSeconds,
                        $"Patch_OnTriggerExit.Prefix: returns {allowExit} (line 209)");
                }

                return allowExit;
            }
        }
    }

    [HarmonyPatch(typeof(LiquidSurface), "OnDestroy")]
    internal static class Patch_SurfaceOnDestroy
    {
        // the game's OnDestroy decrements once per tracked object; ours does it per counted collider and empties the
        // list first
        internal static void Prefix(LiquidSurface __instance)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Patch_LiquidSurfaceDestroy.Prefix: releasing surface={__instance}");
            }

            try
            {
                TarPitTracking.ReleaseSurface(__instance, null);
            }
            catch (Exception e)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Warn("ReleaseSurface: " + e.Message);
                }

                TarPitTracking.Forget(__instance);
            }
        }
    }
}
