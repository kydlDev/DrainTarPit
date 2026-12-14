// TarLevelPatches.cs - Tar Level

using System;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Drain;

[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S138:Functions should not have too many lines of code",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static partial class TarLevel
{
    [HarmonyPatch(typeof(Character), "SetLiquidLevel")]
    private static class Patch_SetLiquidLevel
    {
        private const double Number24 = 2d;

        // __args: { float level, LiquidType type, Component liquidSurface } (parameter names differ between game
        // versions, so they are read by position)
        private static bool Prefix(Character __instance, object[] __args)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_SetLiquidLevel.Prefix", Number24,
                    $"Patch_SetLiquidLevel.Prefix(__instance={__instance}, __args={__args})");
            }

            if (__instance == null || __args == null || __args.Length < 2)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_SetLiquidLevel.Prefix:18", Number24,
                        $"Patch_SetLiquidLevel.Prefix: returns true (line 29) - inputs (__instance={__instance}, " +
                        $"__args={__args})");
                }

                return true;
            }

            if (!(__args[0] is float) || !(__args[1] is LiquidType))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_SetLiquidLevel.Prefix:19", Number24,
                        $"Patch_SetLiquidLevel.Prefix: returns true (line 41) - inputs (__instance={__instance}, " +
                        $"__args={__args})");
                }

                return true;
            }

            var type = (LiquidType)__args[1];
            if (type != LiquidType.Tar && type != LiquidType.Water)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_SetLiquidLevel.Prefix:21", Number24,
                        $"Patch_SetLiquidLevel.Prefix: returns true (line 54) - inputs (__instance={__instance}, " +
                        $"__args={__args})");
                }

                return true;
            } // water pools write m_waterLevel the same way (and compete with the ocean's WaterVolume)

            bool water = type == LiquidType.Water;
            float level = (float)__args[0];
            Stamp st = Stamps.GetOrCreateValue(__instance);
            if (!_inUpdate && level <= ExitLevel) // a real exit: nothing tracks the character any more
            {
                if (water)
                {
                    st.WaterTime = -1f;
                    st.WaterLevel = level;
                }
                else
                {
                    st.Time = -1f;
                    st.Level = level;
                }

                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Patch_SetLiquidLevel.Prefix:28", Number24,
                            $"Patch_SetLiquidLevel.Prefix: returns true (line 81) - inputs (__instance={__instance}, " +
                            $"__args={__args})");
                    }

                    return true;
                }
            }

            float now = Time.fixedTime;
            float lastTime = water ? st.WaterTime : st.Time, lastLevel = water ? st.WaterLevel : st.Level;
            if (Mathf.Approximately(lastTime, now) && lastLevel > level)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_SetLiquidLevel.Prefix:32", Number24,
                        $"Patch_SetLiquidLevel.Prefix: returns false (line 96) - inputs (__instance={__instance}, " +
                        $"__args={__args})");
                }

                return false;
            } // another volume already gave a higher level in this step

            if (water)
            {
                st.WaterTime = now;
                st.WaterLevel = level;
            }
            else
            {
                st.Time = now;
                st.Level = level;
            }

            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_SetLiquidLevel.Prefix:34", Number24,
                        $"Patch_SetLiquidLevel.Prefix: returns true (line 118) - inputs (__instance={__instance}, " +
                        $"__args={__args})");
                }

                return true;
            }
        }
    }

    /// Marks the surface updates (see above) and first drops the entries that no longer belong to the surface
    /// (TarPitTracking.PurgeStale).
    [HarmonyPatch(typeof(LiquidSurface), "UpdateFloaters")]
    private static class Patch_UpdateFloaters
    {
        private const double Number23 = 2d;

        private static void Prefix(LiquidSurface __instance)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_LiquidSurfaceUpdate.Prefix", Number23,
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

        private static void Finalizer()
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
    private static class Patch_OnTriggerEnter
    {
        private const double Number22 = 2d;

        private static bool Prefix(LiquidSurface __instance, object[] __args)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_OnTriggerEnter.Prefix", Number22,
                    $"Patch_OnTriggerEnter.Prefix(__instance={__instance}, __args={__args})");
            }

            Collider col = __args != null && __args.Length > 0 ? __args[0] as Collider : null;
            {
                bool allowEnter = TarPitTracking.AllowEnter(__instance, col);
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_OnTriggerEnter.Prefix:62", Number22,
                        $"Patch_OnTriggerEnter.Prefix: returns {allowEnter} (line 184)");
                }

                return allowEnter;
            }
        }
    }

    [HarmonyPatch(typeof(LiquidSurface), "OnTriggerExit")]
    private static class Patch_OnTriggerExit
    {
        private const double Number2 = 2d;

        private static bool Prefix(LiquidSurface __instance, object[] __args)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Patch_OnTriggerExit.Prefix", Number2,
                    $"Patch_OnTriggerExit.Prefix(__instance={__instance}, __args={__args})");
            }

            Collider col = __args != null && __args.Length > 0 ? __args[0] as Collider : null;
            {
                bool allowExit = TarPitTracking.AllowExit(__instance, col);
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Patch_OnTriggerExit.Prefix:73", Number2,
                        $"Patch_OnTriggerExit.Prefix: returns {allowExit} (line 209)");
                }

                return allowExit;
            }
        }
    }

    [HarmonyPatch(typeof(LiquidSurface), "OnDestroy")]
    private static class Patch_SurfaceOnDestroy
    {
        // the game's OnDestroy decrements once per tracked object; ours does it per counted collider and empties the
        // list first
        private static void Prefix(LiquidSurface __instance)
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
