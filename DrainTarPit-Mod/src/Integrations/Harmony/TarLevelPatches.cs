using System.Runtime.CompilerServices;
using KydlCore.Common;
using HarmonyLib;
using UnityEngine;

namespace DrainTarPit.Drain
{
    internal static partial class TarLevel
    {
        [HarmonyPatch(typeof(Character), "SetLiquidLevel")]
        static class Patch_SetLiquidLevel
        {
            // __args: { float level, LiquidType type, Component liquidSurface } (parameter names differ between game versions, so they are read by position)
            static bool Prefix(Character __instance, object[] __args)
            {
                if (__instance == null || __args == null || __args.Length < 2) return true;
                if (!(__args[0] is float) || !(__args[1] is LiquidType)) return true;
                var type = (LiquidType)__args[1];
                if (type != LiquidType.Tar && type != LiquidType.Water) return true;           // water pools write m_waterLevel the same way (and compete with the ocean's WaterVolume)
                bool water = type == LiquidType.Water;
                float level = (float)__args[0];
                var st = Stamps.GetOrCreateValue(__instance);
                if (!_inUpdate && level <= ExitLevel)       // a real exit: nothing tracks the character any more
                {
                    if (water) { st.WaterTime = -1f; st.WaterLevel = level; } else { st.Time = -1f; st.Level = level; }
                    return true;
                }
                float now = Time.fixedTime;
                float lastTime = water ? st.WaterTime : st.Time, lastLevel = water ? st.WaterLevel : st.Level;
                if (Mathf.Approximately(lastTime, now) && lastLevel > level) return false;      // another volume already gave a higher level in this step
                if (water) { st.WaterTime = now; st.WaterLevel = level; } else { st.Time = now; st.Level = level; }
                return true;
            }
        }

        /// Marks the surface updates (see above) and first drops the entries that no longer belong to the surface (TarPitTracking.PurgeStale).
        [HarmonyPatch(typeof(LiquidSurface), "UpdateFloaters")]
        static class Patch_UpdateFloaters
        {
            static void Prefix(LiquidSurface __instance)
            {
                _inUpdate = false;                                  // the purge replays OnTriggerExit: its -10000 is an exit
                try { TarPitTracking.PurgeStale(__instance); TarPitTracking.AdoptSubmerged(__instance); }
                catch (System.Exception e) { ModLog.VerboseWarn("PurgeStale: " + e.Message); }
                _inUpdate = true;
            }

            static void Finalizer() { _inUpdate = false; }          // also when the game's own loop throws
        }

        /// Enter / exit are counted per COLLIDER (TarPitTracking "the game's liquid counter"): a re-reported enter of a collider that is already inside
        /// and an exit of a collider that was already released are skipped, so the game's counter can reach exactly 0 again and reset the level.
        [HarmonyPatch(typeof(LiquidSurface), "OnTriggerEnter")]
        static class Patch_OnTriggerEnter
        {
            static bool Prefix(LiquidSurface __instance, object[] __args)
            {
                var col = __args != null && __args.Length > 0 ? __args[0] as Collider : null;
                return TarPitTracking.AllowEnter(__instance, col);
            }
        }

        [HarmonyPatch(typeof(LiquidSurface), "OnTriggerExit")]
        static class Patch_OnTriggerExit
        {
            static bool Prefix(LiquidSurface __instance, object[] __args)
            {
                var col = __args != null && __args.Length > 0 ? __args[0] as Collider : null;
                return TarPitTracking.AllowExit(__instance, col);
            }
        }

        [HarmonyPatch(typeof(LiquidSurface), "OnDestroy")]
        static class Patch_SurfaceOnDestroy
        {
            // the game's OnDestroy decrements once per tracked object; ours does it per counted collider and empties the list first
            static void Prefix(LiquidSurface __instance)
            {
                try { TarPitTracking.ReleaseSurface(__instance, null); }
                catch (System.Exception e) { ModLog.VerboseWarn("ReleaseSurface: " + e.Message); TarPitTracking.Forget(__instance); }
            }
        }

    }
}
