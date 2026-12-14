// TarPitDrain.cs - Draining a pit with the pump (RPC to the pit owner, DrainLocal) and the slow refill of ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using static DrainTarPit.Drain.TarPitFlow;
using static DrainTarPit.Drain.TarPits;
using static DrainTarPit.Drain.TarPitSettle;

namespace DrainTarPit.Drain;

/// <summary>
///     Draining a pit with the pump (RPC to the pit owner, DrainLocal) and the slow refill of a drained vanilla pit.
/// </summary>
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
[SuppressMessage("Major Code Smell",
    "S134:Control flow statements \"if\", \"for\", \"while\", \"switch\" and \"try\" should not be nested too deeply",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static class TarPitDrain
{
    private const float Number1p01 = 1.01f;

    private const double Number2 = 2d;
    private const float Number0p01 = 0.01f;
    private const float Number22 = 2f;
    private const double Number1000 = 1000.0;
    private const float Epsilon0p001 = 0.001f;

    private const string
        VarRefillTime = "DTP_refillT",
        VarRefillTimeOld =
            "TPD_refillT"; // world time (ms) of the last drain / refill step; lets refill catch up after unload

    // runs on the pit's owner. The request comes from another machine, so it is checked: sane numbers, capped at what
    // one stroke can take, centre inside this pit, the sender near it (the chain is at most MaxChainPieces * ~2.5 m
    // long) and not faster than a pump can be worked.
    private static readonly SenderThrottle DrainThrottle = new(0.2f); // bug #9: pruned, was a dictionary that only grew

    // --- refill (owner only, config RefillMinutes > 0) --------------------------------------------------------------
    // A drained pit seeps back to its baseline volume linearly over RefillMinutes (of world time, so it also catches up
    // for the time the pit was unloaded). Nothing is written for pits that were never drained.
    internal static readonly Dictionary<LiquidVolume, float> RefillTimers = new();

    /// Tar (m3) one stroke could pull from within radius of world point c (the pull is weighted, see Weight).
    internal static float Available(LiquidVolume v, Vector3 c, float radius)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.Available", Number2, $"TarPitDrain.Available(v={v}, c={c}, radius={radius})");
        }

        float sum = 0f;
        ForCells(v, c, radius, (i, depth, w) => sum += depth * w);
        {
            float available = sum * v.m_scale * v.m_scale;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.Available:46", Number2,
                    $"TarPitDrain.Available: returns {available} (line 46)");
            }

            return available;
        }
    }

    // Suction strength at a cell: 1 at the strainer, 0.2 at the edge of the radius (t = distance / radius, squared) -
    // the pit gets a funnel around the strainer instead of a flat-bottomed hole.
    private static float Weight(float distSqOverRadiusSq)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.Weight", Number2, $"TarPitDrain.Weight(distSqOverRadiusSq={distSqOverRadiusSq})");
        }

        float t = Mathf.Clamp01(1f - distSqOverRadiusSq);
        {
            float weightResult = 0.2f + 0.8f * t * t;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.Weight:67", Number2, $"TarPitDrain.Weight: returns {weightResult} (line 67)");
            }

            return weightResult;
        }
    }

    private static void ForCells(LiquidVolume v, Vector3 c, float radius, Action<int, float, float> f)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.ForCells", Number2,
                $"TarPitDrain.ForCells(v={v}, c={c}, radius={radius}, f={f})");
        }

        using (Hold(v))
        {
            ForCellsLocked(v, c, radius, f);
        }
    }

    private static void ForCellsLocked(LiquidVolume v, Vector3 c, float radius, Action<int, float, float> f)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.ForCellsLocked", Number2,
                $"TarPitDrain.ForCellsLocked(v={v}, c={c}, radius={radius}, f={f})");
        }

        List<float> d = Depths(v);
        int stride = v.m_width + 1;
        Vector2 g = ToGrid(v, c);
        float r = radius / v.m_scale;
        int x0 = Mathf.Max(1, Mathf.FloorToInt(g.x - r)), x1 = Mathf.Min(v.m_width - 1, Mathf.CeilToInt(g.x + r));
        int y0 = Mathf.Max(1, Mathf.FloorToInt(g.y - r)), y1 = Mathf.Min(v.m_width - 1, Mathf.CeilToInt(g.y + r));
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float dx = x - g.x, dy = y - g.y;
                float q = (dx * dx + dy * dy) / (r * r);
                if (q > 1f)
                {
                    continue;
                }

                int i = y * stride + x;
                if (d[i] > 0f)
                {
                    f(i, d[i], Weight(q));
                }
            }
        }
    }

    // --- draining -----------------------------------------------------------------------------------------------
    /// Asks the pit's owner to remove tar (single player routes to itself). The owner answers with RpcDrained so the
    /// requesting client - the one standing at the pump - shows exactly what was removed pouring out at the nozzle.
    internal static void RequestDrain(LiquidVolume v, Vector3 center, float radius, float volume, Vector3 nozzleTip,
        ZDOID pumpId)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.RequestDrain", Number2,
                $"TarPitDrain.RequestDrain(v={v}, center={center}, radius={radius}, volume={volume}, " +
                $"nozzleTip={nozzleTip}, pumpId={pumpId})");
        }

        ZNetView nv = Nview(v);
        if (nv == null || !nv.IsValid())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.RequestDrain:68", Number2,
                    $"TarPitDrain.RequestDrain: returns (line 140) - inputs (v={v}, center={center}, " +
                    $"radius={radius}, " +
                    $"volume={volume}, nozzleTip={nozzleTip}, pumpId={pumpId})");
            }

            return;
        }

        var pkg = new ZPackage();
        pkg.Write(center);
        pkg.Write(radius);
        pkg.Write(volume);
        pkg.Write(nozzleTip);
        pkg.Write(pumpId);
        nv.InvokeRPC(RpcDrain, pkg);
    }

    internal static void OnDrainRequest(LiquidVolume v, long sender, ZPackage pkg)
    {
        Vector3 center = pkg.ReadVector3();
        float radius = pkg.ReadSingle(), volume = pkg.ReadSingle();
        Vector3 nozzle = pkg.ReadVector3();
        ZDOID pumpId = pkg.ReadZDOID();
        bool badRadius = float.IsNaN(radius) || float.IsInfinity(radius) || radius <= 0f;
        bool badVolume = float.IsNaN(volume) || float.IsInfinity(volume) || volume <= 0f;
        if (badRadius || badVolume)
        {
            ModLog.Verbose("Pit " + v.name + ": drain request from " + sender + " refused, bad numbers (radius " +
                           radius + ", volume " + volume + ")");
            return;
        }

        volume = Mathf.Min(volume, ModSettings.VolumePerStroke.Value * Number1p01 + Epsilon0p001);
        radius = Mathf.Min(radius, ModSettings.DrainRadius.Value + Number0p01);
        if (!InGrid(v, ToGrid(v, center)))
        {
            ModLog.Verbose("Pit " + v.name + ": drain request from " + sender + " refused, " + center.ToString("0.0") +
                           " is outside the grid");
            return;
        }

        bool local = ZDOMan.instance != null && sender == ZDOMan.GetSessionID();
        if (!local)
        {
            ZNetPeer peer = ZNet.instance != null ? ZNet.instance.GetPeer(sender) : null;
            float reach = ModSettings.MaxChainPieces.Value * 2.5f + 15f;
            if (peer == null || (peer.m_refPos - center).sqrMagnitude > reach * reach)
            {
                ModLog.Verbose("Pit " + v.name + ": drain request from " + sender + " refused, " +
                               (peer == null ? "unknown peer" : "sender farther than " + reach.ToString("0") + " m"));
                return;
            }
        }

        bool allowed = DrainThrottle.Allow(sender, Time.unscaledTime);
        ModLog.Verbose("Pit " + v.name + ": drain request, " + DrainThrottle.LastReason + " (" + DrainThrottle.Count +
                       " senders remembered)");
        if (!allowed)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.OnDrainRequest:198", Number2,
                    $"TarPitDrain.OnDrainRequest: returns (line 198) - inputs (v={v}, sender={sender}, pkg={pkg})");
            }

            return;
        }

        float removed = DrainLocal(v, center, radius, volume);
        if (removed <= 0f)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.OnDrainRequest:100", Number2,
                    $"TarPitDrain.OnDrainRequest: returns (line 206) - inputs (v={v}, sender={sender}, pkg={pkg})");
            }

            return;
        }

        var reply = new ZPackage();
        reply.Write(removed);
        reply.Write(nozzle);
        reply.Write(pumpId);
        Nview(v).InvokeRPC(sender, RpcDrained, reply);
    }

    // runs on the client that pumped; `v` is this machine's copy of the pit that answered, which says what came out
    // (tar or water)
    internal static void OnDrained(LiquidVolume v, long sender, ZPackage pkg)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.OnDrained", Number2, $"TarPitDrain.OnDrained(v={v}, sender={sender}, pkg={pkg})");
        }

        float removed = pkg.ReadSingle();
        Vector3 nozzle = pkg.ReadVector3();
        ZDOID pumpId = pkg.ReadZDOID();
        GameObject go = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(pumpId) : null;
        DrainService.Poured(go != null ? go.GetComponent<ZNetView>() : null, nozzle, removed, LiquidOf(v));
    }

    private static long NowMs()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.NowMs", Number2, $"TarPitDrain.NowMs(): tick={Environment.TickCount}");
        }

        return ZNet.instance != null ? (long)(ZNet.instance.GetTimeSeconds() * Number1000) : 0L;
    }

    /// Runs on the pit's owner. Returns the volume actually removed.
    internal static float DrainLocal(LiquidVolume v, Vector3 center, float radius, float volume)
    {
        ZNetView nv = Nview(v);
        if (nv == null || !nv.IsValid() || !nv.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.DrainLocal:121", Number2,
                    $"TarPitDrain.DrainLocal: returns 0f (line 250) - inputs (v={v}, center={center}, " +
                    $"radius={radius}, volume={volume})");
            }

            return 0f;
        }

        List<float> d = Depths(v);
        float removed = 0f;
        using (Hold(v))
        {
            float scale2 = v.m_scale * v.m_scale;
            float availableDepthSum = 0f; // weighted: what a full-strength pull (fraction 1) would take
            ForCells(v, center, radius, (i, depth, w) => availableDepthSum += depth * w);
            if (availableDepthSum <= 0f)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPitDrain.DrainLocal:129", Number2,
                        $"TarPitDrain.DrainLocal: returns 0f (line 269) - inputs (v={v}, center={center}, " +
                        $"radius={radius}, volume={volume})");
                }

                return 0f;
            }

            // remember the full volume the first time, so a refill knows where to stop
            ZDO zdo = nv.GetZDO();
            if (zdo != null)
            {
                if (ZdoKeys.Float(zdo, VarBaseline, VarBaselineOld) <= 0f)
                {
                    zdo.Set(VarBaseline, TotalVolume(v));
                }
                else if (zdo.GetFloat(VarBaseline) <= 0f)
                {
                    zdo.Set(VarBaseline, ZdoKeys.Float(zdo, VarBaseline, VarBaselineOld)); // carry the old key over
                }
                else
                {
                    // nothing else to do for this case
                }

                zdo.Set(VarRefillTime, NowMs());
                SyncRevision(v); // refill counts from the last drain
            }

            float wantDepthSum = Mathf.Min(availableDepthSum, volume / scale2);
            float fraction =
                wantDepthSum / availableDepthSum; // 0..1; every wet cell in range gives depth * weight * fraction
            ForCells(v, center, radius, (i, depth, w) =>
            {
                float take = depth * w * fraction;
                d[i] = depth - take;
                removed += take;
            });
            FDirty.SetValue(v, true);
            FNeedsSaving.SetValue(v, true);
            removed *= scale2;
        }

        if (removed > 0f)
        {
            BoostFlow(v);
            WakeItems(center, radius);
        }

        ModLog.Verbose("Pit " + v.name + ": drained " + removed.ToString("0.00") + " m3");
        return removed;
    }

    internal static void RefillTick(LiquidVolume v, float dt)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.RefillTick", Number2, $"TarPitDrain.RefillTick(v={v}, dt={dt})");
        }

        float minutes = ModSettings.RefillMinutes.Value;
        if (minutes <= 0f)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.RefillTick:161", Number2,
                    $"TarPitDrain.RefillTick: returns (line 330) - inputs (v={v}, dt={dt})");
            }

            return;
        }

        ZNetView nv = Nview(v);
        if (nv == null || !nv.IsValid() || !nv.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.RefillTick:163", Number2,
                    $"TarPitDrain.RefillTick: returns (line 342) - inputs (v={v}, dt={dt})");
            }

            return;
        }

        float t;
        RefillTimers.TryGetValue(v, out t);
        t += dt;
        if (t < Number22)
        {
            RefillTimers[v] = t;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPitDrain.RefillTick:166", Number2,
                        $"TarPitDrain.RefillTick: returns (line 358) - inputs (v={v}, dt={dt})");
                }

                return;
            }
        }

        RefillTimers[v] = 0f;

        ZDO zdo = nv.GetZDO();
        if (ZdoKeys.Bool(zdo, ZPool, ZPoolOld))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.RefillTick:170", Number2,
                    $"TarPitDrain.RefillTick: returns (line 373) - inputs (v={v}, dt={dt})");
            }

            return;
        } // pools made from pumped tar do not seep back on their own (that would create tar)

        float baseline = ZdoKeys.Float(zdo, VarBaseline, VarBaselineOld);
        if (baseline <= 0f)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.RefillTick:172", Number2,
                    $"TarPitDrain.RefillTick: returns (line 385) - inputs (v={v}, dt={dt})");
            }

            return;
        } // never drained

        List<float> d = Depths(v);
        using (Hold(v))
        {
            float scale2 = v.m_scale * v.m_scale;
            float depthSum = 0f;
            for (int i = 0; i < d.Count; i++)
            {
                if (d[i] > 0f)
                {
                    depthSum += d[i];
                }
            }

            float deficit = baseline - depthSum * scale2;
            if (deficit < Number0p01)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPitDrain.RefillTick:181", Number2,
                        $"TarPitDrain.RefillTick: returns (line 410) - inputs (v={v}, dt={dt})");
                }

                return;
            } // full again

            long now = NowMs(), last = ZdoKeys.Long(zdo, VarRefillTime, VarRefillTimeOld);
            zdo.Set(VarRefillTime, now);
            SyncRevision(v);
            if (last <= 0L || now <= last)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPitDrain.RefillTick:185", Number2,
                        $"TarPitDrain.RefillTick: returns (line 424) - inputs (v={v}, dt={dt})");
                }

                return;
            }

            float add = Mathf.Min(deficit, baseline / (minutes * 60f) * ((now - last) / 1000f));
            if (add <= 0f)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPitDrain.RefillTick:187", Number2,
                        $"TarPitDrain.RefillTick: returns (line 436) - inputs (v={v}, dt={dt})");
                }

                return;
            }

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

                if (best >= 0)
                {
                    d[best] += add / scale2; // fully drained: seep back in at the lowest point
                }
            }

            FDirty.SetValue(v, true);
            FNeedsSaving.SetValue(v, true);
        }
    }
}
