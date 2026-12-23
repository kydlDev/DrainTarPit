// TarPitTracking.Part2.cs - more members of TarPitTracking (class split: no class over 500 lines)

using System.Collections.Generic;
using System.Reflection;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Drain;

internal static partial class TarPitTracking
{
    /// Replays the game's exit (Decrement per counted collider -> at 0 SetLiquidLevel(-10000)) for EVERY object this
    /// volume's surfaces track, then empties their lists. Called before a pool is destroyed while someone may stand in
    /// it (test pools, TarPool.DestroyForTest): after the T-16 suite the player swam in the invisible water of the
    /// last, destroyed test pool (m_waterLevel stayed on its surface). Done before the destroy, so the game's own
    /// teardown finds empty lists and nothing is counted twice. Returns one line per released object (for the test
    /// report).
    internal static List<string> ReleaseAll(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitTracking.ReleaseAll(v={v})");
        }

        var lines = new List<string>();
        if (v == null)
        {
            List<string> releaseAll = lines;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitTracking.ReleaseAll: returns {releaseAll} (line 483)");
            }

            return releaseAll;
        }

        foreach (LiquidSurface ls in v.GetComponentsInChildren<LiquidSurface>(true))
        {
            ReleaseSurface(ls, lines);
        }

        {
            List<string> releaseAllResult = lines;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitTracking.ReleaseAll: returns {releaseAllResult} (line 498)");
            }

            return releaseAllResult;
        }
    }

    /// The exits of every object `ls` tracks (per counted collider), then its list and bookkeeping are emptied. Also
    /// runs as the prefix of the game's LiquidSurface.OnDestroy, which would decrement only once per object.
    internal static void ReleaseSurface(LiquidSurface ls, List<string> lines)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.ReleaseSurface", LogSeconds,
                $"TarPitTracking.ReleaseSurface(ls={ls}, lines={lines})");
        }

        bool ours = ls != null && FInWater != null && Ours(ls);
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.ReleaseSurface:ours", LogSeconds,
                $"TarPitTracking.ReleaseSurface: ours={ours} (ls={ls}, lines={lines})");
        }

        if (ours)
        {
            var v = FLiquid.GetValue(ls) as LiquidVolume;
            var list = FInWater.GetValue(ls) as List<IWaterInteractable>;
            if (list != null)
            {
                ReleaseListed(ls, v, list, lines);
            }

            Forget(ls);
        }
    }

    private static void ReleaseListed(LiquidSurface ls, LiquidVolume v, List<IWaterInteractable> list,
        List<string> lines)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.ReleaseListed", LogSeconds,
                $"TarPitTracking.ReleaseListed: {list.Count} tracked object(s) (ls={ls}, pool={v})");
        }

        for (int i = list.Count - 1; i >= 0; i--)
        {
            IWaterInteractable w = list[i];
            var c = w as Component;
            if (c != null)
            {
                int left = Release(ls, w, v.m_liquidType);
                lines?.Add(c.name + " released (" + v.m_liquidType + " counter now " + left +
                           (left == 0 ? ", level reset" : ", NOT reset: another volume still counts") + ")");
            }
        }

        list.Clear();
    }

    private static string Counters(Character p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitTracking.Counters(p={p})");
        }

        int[] a = FLiquids != null ? FLiquids.GetValue(p) as int[] : null;
        if (a == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitTracking.Counters: returns \"\" (line 564) - inputs (p={p})");
            }

            return "";
        }

        const int w = (int)LiquidType.Water, t = (int)LiquidType.Tar;
        {
            string countersResult = " counters water " + (w < a.Length ? a[w].ToString() : "?") + " tar " +
                                    (t < a.Length ? a[t].ToString() : "?") + " (must be 0 on dry ground)";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitTracking.Counters: returns {countersResult} (line 576)");
            }

            return countersResult;
        }
    }

    /// The local player's water / tar level and feet height (test report: is a destroyed pool still felt?).
    internal static string PlayerLiquidLine()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitTracking.PlayerLiquidLine: local player={Player.m_localPlayer != null}");
        }

        Player p = Player.m_localPlayer;
        if (p == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"TarPitTracking.PlayerLiquidLine: returns \"no local player\" (line 597) - player={p != null}");
            }

            return "no local player";
        }

        string Lv(FieldInfo f)
        {
            object o = f != null ? f.GetValue(p) : null;
            {
                string playerLiquidLine = o is float x ? x.ToString("0.00") : "n/a";
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"TarPitTracking.PlayerLiquidLine: returns {playerLiquidLine} (line 610)");
                }

                return playerLiquidLine;
            }
        }

        {
            string playerLiquidLineResult = "player waterLevel " + Lv(FWaterLevel) + " tarLevel " + Lv(FTarLevel) +
                                            " feet y " + p.transform.position.y.ToString("0.00") +
                                            (p.IsSwimming() ? " SWIMMING" : "") + Counters(p);
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitTracking.PlayerLiquidLine: returns {playerLiquidLineResult} (line 623)");
            }

            return playerLiquidLineResult;
        }
    }
}
