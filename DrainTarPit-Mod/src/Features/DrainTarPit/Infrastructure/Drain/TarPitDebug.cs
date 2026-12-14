// TarPitDebug.cs - Debug text for `dtp pits` (the pool cleanup / test doors are in WaterAndTarPools)

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using static DrainTarPit.Drain.TarPits;
using static DrainTarPit.Drain.TarPitTracking;

namespace DrainTarPit.Drain;

/// <summary>
///     Debug text for `dtp pits` (the pool cleanup / test doors are in WaterAndTarPools).
/// </summary>
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static class TarPitDebug
{
    /// Debug text (dtp pits): what this volume says about world point p - inside its grid?, tar depth there, tar
    /// surface height, kind, owner.
    internal static string DescribeAt(LiquidVolume v, Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitDebug.DescribeAt(v={v}, p={p})");
        }

        Vector2 g = ToGrid(v, p);
        ZNetView nv = Nview(v);
        ZDO zdo = nv != null && nv.IsValid() ? nv.GetZDO() : null;
        bool pumpPool = zdo != null && ZdoKeys.Bool(zdo, ZPool, ZPoolOld);
        bool owned = nv != null && nv.IsValid() && nv.IsOwner();
        string s = (pumpPool ? "[pump pool] " : "[vanilla] ") + "grid " +
                   v.m_width + "x" + v.m_width + "@" + v.m_scale + "m, owner=" +
                   owned;
        if (!InGrid(v, g))
        {
            string describeAt = s + ", tracks you: " + Tracks(v, Player.m_localPlayer) + ", you are outside its grid";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitDebug.DescribeAt: returns {describeAt} (line 24)");
            }

            return describeAt;
        }

        float dep;
        using (Hold(v))
        {
            List<float> d = Depths(v);
            dep = d != null && d.Count >= (v.m_width + 1) * (v.m_width + 1) ? DepthAt(v, d, g.x, g.y) : -1f;
        }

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
