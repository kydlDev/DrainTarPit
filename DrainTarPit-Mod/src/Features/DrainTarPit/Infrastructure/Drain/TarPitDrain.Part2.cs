// TarPitDrain.Part2.cs - more members of TarPitDrain (class split: no class over 500 lines)

using System.Collections.Generic;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using static DrainTarPit.Drain.TarPits;

namespace DrainTarPit.Drain;

internal static partial class TarPitDrain
{
    private const float MsPerSecond = 1000f;

    /// Why this volume is not refilled right now (null = it is: ours to change, timer due, drained, not a pumped pool).
    private static string RefillBlocker(LiquidVolume v, float dt, out ZDO zdo, out float baseline)
    {
        zdo = null;
        baseline = 0f;
        string why = null;
        ZNetView nv = ModSettings.RefillMinutes.Value <= 0f ? null : Nview(v);
        if (ModSettings.RefillMinutes.Value <= 0f)
        {
            why = "refill is off";
        }
        else if (nv == null || !nv.IsValid() || !nv.IsOwner())
        {
            why = "not the owner of this volume";
        }
        else if (!RefillTimerDue(v, dt))
        {
            why = "timer not due";
        }
        else
        {
            zdo = nv.GetZDO();
            baseline = ZdoKeys.Float(zdo, VarBaseline, VarBaselineOld);
            why = DrainedBlocker(zdo, baseline);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.RefillBlocker", LogSeconds,
                $"TarPitDrain.RefillBlocker: returns {why ?? "none"} (v={v}, dt={dt}, baseline={baseline})");
        }

        return why;
    }

    /// Why a pit that is ours and due still must not refill (a pool made from pumped tar, or never drained); null when
    /// nothing blocks it.
    private static string DrainedBlocker(ZDO zdo, float baseline)
    {
        string why = null;
        if (ZdoKeys.Bool(zdo, ZPool, ZPoolOld))
        {
            why = "a pool made from pumped tar (it does not seep back on its own: that would create tar)";
        }
        else if (baseline <= 0f)
        {
            why = "never drained";
        }
        else
        {
            // ours, due and drained: nothing blocks the refill
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.DrainedBlocker", LogSeconds,
                $"TarPitDrain.DrainedBlocker: returns {why ?? "none"} (baseline={baseline})");
        }

        return why;
    }

    /// Adds dt to the volume's refill timer; true (and the timer restarts) once it has run for RefillStepSeconds
    /// seconds.
    private static bool RefillTimerDue(LiquidVolume v, float dt)
    {
        float t;
        RefillTimers.TryGetValue(v, out t);
        t += dt;
        bool due = t >= RefillStepSeconds;
        RefillTimers[v] = due ? 0f : t;
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.RefillTimerDue", LogSeconds,
                $"TarPitDrain.RefillTimerDue: returns {due} (v={v}, timer={t}, dt={dt})");
        }

        return due;
    }

    private static float WetDepthSum(List<float> d)
    {
        float depthSum = 0f;
        for (int i = 0; i < d.Count; i++)
        {
            if (d[i] > 0f)
            {
                depthSum += d[i];
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.WetDepthSum", LogSeconds,
                $"TarPitDrain.WetDepthSum: returns {depthSum} (cells={d.Count})");
        }

        return depthSum;
    }

    /// Puts `add` (m3) back: proportionally on every wet cell (the sim spreads it), or, fully drained, at the lowest
    /// point of the pit.
    private static void SeepIn(LiquidVolume v, List<float> d, float add, float depthSum)
    {
        float scale2 = v.m_scale * v.m_scale;
        if (depthSum > 0f)
        {
            float k = 1f + add / scale2 / depthSum; // raise every wet cell proportionally; the sim spreads it
            for (int i = 0; i < d.Count; i++)
            {
                if (d[i] > 0f)
                {
                    d[i] *= k;
                }
            }
        }
        else
        {
            int lowest = LowestInnerCell(v);
            if (lowest >= 0)
            {
                d[lowest] += add / scale2; // fully drained: seep back in at the lowest point
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.SeepIn", LogSeconds,
                $"TarPitDrain.SeepIn: add={add}, depthSum={depthSum}, cells={d.Count}, v={v}");
        }
    }

    private static int LowestInnerCell(LiquidVolume v)
    {
        List<float> h = Heights(v);
        int stride = v.m_width + 1, best = -1;
        float bh = float.MaxValue;
        for (int y = 1; y < v.m_width; y++)
        {
            for (int x = 1; x < v.m_width; x++)
            {
                if (h[y * stride + x] < bh)
                {
                    bh = h[y * stride + x];
                    best = y * stride + x;
                }
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.LowestInnerCell", LogSeconds,
                $"TarPitDrain.LowestInnerCell: returns {best} (v={v}, lowest height={bh})");
        }

        return best;
    }

    internal static void RefillTick(LiquidVolume v, float dt)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.RefillTick", LogSeconds, $"TarPitDrain.RefillTick(v={v}, dt={dt})");
        }

        ZDO zdo;
        float baseline;
        string blocker = RefillBlocker(v, dt, out zdo, out baseline);
        if (blocker != null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.RefillTick:161", LogSeconds,
                    $"TarPitDrain.RefillTick: returns (line 330) - blocked: {blocker} (v={v}, dt={dt})");
            }

            return;
        }

        List<float> d = Depths(v);
        using (Hold(v))
        {
            float depthSum = WetDepthSum(d);
            float deficit = baseline - depthSum * v.m_scale * v.m_scale;
            long now = NowMs(), last = ZdoKeys.Long(zdo, VarRefillTime, VarRefillTimeOld);
            float add = 0f;
            if (deficit >= Tolerance) // otherwise: full again
            {
                zdo.Set(VarRefillTime, now);
                SyncRevision(v);
                add = last <= 0L || now <= last
                    ? 0f
                    : Mathf.Min(deficit, baseline / (ModSettings.RefillMinutes.Value * SecondsPerMinute) *
                                         ((now - last) / MsPerSecond));
            }

            if (add <= 0f)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPitDrain.RefillTick:181", LogSeconds,
                        $"TarPitDrain.RefillTick: returns (line 410) - nothing to add (deficit={deficit}, add={add}, " +
                        $"v={v}, dt={dt})");
                }

                return;
            }

            SeepIn(v, d, add, depthSum);
            FDirty.SetValue(v, true);
            FNeedsSaving.SetValue(v, true);
        }
    }
}
