// TarPitDebug.cs - Debug text for `dtp pits` (the pool cleanup / test doors are in WaterAndTarPools)

using System.Collections.Generic;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using static DrainTarPit.Drain.TarPits;
using static DrainTarPit.Drain.TarPitTracking;

namespace DrainTarPit.Drain;

/// <summary>
///     Debug text for `dtp pits` (the pool cleanup / test doors are in WaterAndTarPools).
/// </summary>
internal static class TarPitDebug
{
    /// Expected outcome: "[pump pool]" or "[vanilla]", the grid size and scale and whether this client owns the pool.
    private static string Header(LiquidVolume v)
    {
        ZNetView nv = Nview(v);
        bool valid = nv != null && nv.IsValid();
        ZDO zdo = valid ? nv.GetZDO() : null;
        bool pumpPool = zdo != null && ZdoKeys.Bool(zdo, ZPool, ZPoolOld);
        string text = (pumpPool ? "[pump pool] " : "[vanilla] ") + "grid " + v.m_width + "x" + v.m_width + "@" +
                      v.m_scale + "m, owner=" + (valid && nv.IsOwner());
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDebug.Header: returns {text}");
        }

        return text;
    }

    /// Expected outcome: the tar depth at grid point g, or -1 when the depth table is not complete.
    private static float DepthUnder(LiquidVolume v, Vector2 g)
    {
        float dep;
        using (Hold(v))
        {
            List<float> d = Depths(v);
            dep = d != null && d.Count >= (v.m_width + 1) * (v.m_width + 1) ? DepthAt(v, d, g.x, g.y) : -1f;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDebug.DepthUnder: returns {dep} (g={g})");
        }

        return dep;
    }

    /// Debug text (dtp pits): what this volume says about world point p - inside its grid?, tar depth there, tar
    /// surface height, kind, owner.
    internal static string DescribeAt(LiquidVolume v, Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDebug.DescribeAt(v={v}, p={p})");
        }

        Vector2 g = ToGrid(v, p);
        string s = Header(v);
        if (!InGrid(v, g))
        {
            string describeAt = s + ", tracks you: " + Tracks(v, Player.m_localPlayer) + ", you are outside its grid";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitDebug.DescribeAt: returns {describeAt} (line 24)");
            }

            return describeAt;
        }

        float dep = DepthUnder(v, g);

        {
            string describeAtResult = s + ", tracks you: " + Tracks(v, Player.m_localPlayer) + ", under you: depth " +
                                      dep.ToString("0.00") + " m, surface y " + v.GetSurface(p).ToString("0.00") +
                                      " (you y " + p.y.ToString("0.00") + ")";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitDebug.DescribeAt: returns {describeAtResult} (line 26)");
            }

            return describeAtResult;
        }
    }
}
