// TarPitDrain.cs - Draining a pit with the pump (RPC to the pit owner, DrainLocal) and the slow refill of ...

using System;
using System.Collections.Generic;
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
internal static partial class TarPitDrain
{
    private const float VolumeSlack = 1.01f;

    private const double LogSeconds = 2d;
    private const float Tolerance = 0.01f;
    private const float RefillStepSeconds = 2f;
    private const double MillisecondsPerSecond = 1000.0;
    private const float Epsilon0p001 = 0.001f;
    private const float SecondsPerMinute = 60f;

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
            ModLog.Every("TarPitDrain.Available", LogSeconds, $"TarPitDrain.Available(v={v}, c={c}, radius={radius})");
        }

        float sum = 0f;
        ForCells(v, c, radius, (i, depth, w) => sum += depth * w);
        {
            float available = sum * v.m_scale * v.m_scale;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.Available:46", LogSeconds,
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
            ModLog.Every("TarPitDrain.Weight", LogSeconds, $"TarPitDrain.Weight(distSqOverRadiusSq=" +
                                                           $"{distSqOverRadiusSq})");
        }

        float t = Mathf.Clamp01(1f - distSqOverRadiusSq);
        {
            float weightResult = 0.2f + 0.8f * t * t;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.Weight:67", LogSeconds, $"TarPitDrain.Weight: returns {weightResult} (line " +
                                                                  $"67)");
            }

            return weightResult;
        }
    }

    private static void ForCells(LiquidVolume v, Vector3 c, float radius, Action<int, float, float> f)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.ForCells", LogSeconds,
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
            ModLog.Every("TarPitDrain.ForCellsLocked", LogSeconds,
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
            ModLog.Every("TarPitDrain.RequestDrain", LogSeconds,
                $"TarPitDrain.RequestDrain(v={v}, center={center}, radius={radius}, volume={volume}, " +
                $"nozzleTip={nozzleTip}, pumpId={pumpId})");
        }

        ZNetView nv = Nview(v);
        if (nv == null || !nv.IsValid())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.RequestDrain:68", LogSeconds,
                    $"TarPitDrain.RequestDrain: returns (line 140) - inputs (v={v}, center={center}, " +
                    $"radius={radius}, volume={volume}, nozzleTip={nozzleTip}, pumpId={pumpId})");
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
        string refusal = RequestRefusal(v, sender, center, radius, volume);
        float removed = 0f;
        if (refusal.Length == 0)
        {
            volume = Mathf.Min(volume, ModSettings.VolumePerStroke.Value * VolumeSlack + Epsilon0p001);
            radius = Mathf.Min(radius, ModSettings.DrainRadius.Value + Tolerance);
            removed = DrainLocal(v, center, radius, volume);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.OnDrainRequest:done", LogSeconds,
                $"TarPitDrain.OnDrainRequest: refusal='{refusal}', removed={removed} (v={v}, sender={sender})");
        }

        if (removed > 0f)
        {
            var reply = new ZPackage();
            reply.Write(removed);
            reply.Write(nozzle);
            reply.Write(pumpId);
            Nview(v).InvokeRPC(sender, RpcDrained, reply);
        }
    }

    /// Why a drain request is refused (bad numbers, outside the grid, peer too far, throttled), or "" when it is fine.
    private static string RequestRefusal(LiquidVolume v, long sender, Vector3 center, float radius, float volume)
    {
        string why = "";
        if (!IsPositiveNumber(radius) || !IsPositiveNumber(volume))
        {
            why = "bad numbers (radius " + radius + ", volume " + volume + ")";
        }
        else if (!InGrid(v, ToGrid(v, center)))
        {
            why = center.ToString("0.0") + " is outside the grid";
        }
        else
        {
            why = PeerRefusal(sender, center);
        }

        if (why.Length > 0)
        {
            ModLog.Verbose("Pit " + v.name + ": drain request from " + sender + " refused, " + why);
        }
        else
        {
            bool allowed = DrainThrottle.Allow(sender, Time.unscaledTime);
            ModLog.Verbose("Pit " + v.name + ": drain request, " + DrainThrottle.LastReason + " (" +
                           DrainThrottle.Count + " senders remembered)");
            why = allowed ? "" : "throttled";
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.RequestRefusal", LogSeconds,
                $"TarPitDrain.RequestRefusal: returns '{why}' (sender={sender}, radius={radius}, volume={volume})");
        }

        return why;
    }

    private static bool IsPositiveNumber(float x)
    {
        bool ok = !float.IsNaN(x) && !float.IsInfinity(x) && x > 0f;
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.IsPositiveNumber", LogSeconds,
                $"TarPitDrain.IsPositiveNumber: returns {ok} (x={x})");
        }

        return ok;
    }

    /// A remote sender must be a known peer standing within reach of the pump chain; "" when fine.
    private static string PeerRefusal(long sender, Vector3 center)
    {
        string why = "";
        bool local = ZDOMan.instance != null && sender == ZDOMan.GetSessionID();
        if (!local)
        {
            ZNetPeer peer = ZNet.instance != null ? ZNet.instance.GetPeer(sender) : null;
            float reach = ModSettings.MaxChainPieces.Value * 2.5f + 15f;
            if (peer == null)
            {
                why = "unknown peer";
            }
            else if ((peer.m_refPos - center).sqrMagnitude > reach * reach)
            {
                why = "sender farther than " + reach.ToString("0") + " m";
            }
            else
            {
                // a known peer within reach: nothing to refuse
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.PeerRefusal", LogSeconds,
                $"TarPitDrain.PeerRefusal: returns '{why}' (sender={sender}, local={local})");
        }

        return why;
    }

    // runs on the client that pumped; `v` is this machine's copy of the pit that answered, which says what came out
    // (tar or water)
    internal static void OnDrained(LiquidVolume v, long sender, ZPackage pkg)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.OnDrained", LogSeconds, $"TarPitDrain.OnDrained(v={v}, sender={sender}, " +
                                                              $"pkg={pkg})");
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
            ModLog.Every("TarPitDrain.NowMs", LogSeconds, $"TarPitDrain.NowMs(): tick={Environment.TickCount}");
        }

        return ZNet.instance != null ? (long)(ZNet.instance.GetTimeSeconds() * MillisecondsPerSecond) : 0L;
    }

    /// Remembers the pit's full volume the first time it is drained (so a refill knows where to stop), carries the old
    /// key over, and restarts the refill clock. Expected outcome: the ZDO holds a baseline > 0 and a fresh refill time.
    private static void RememberBaseline(LiquidVolume v, ZNetView nv)
    {
        ZDO zdo = nv.GetZDO();
        if (zdo == null)
        {
            ModLog.Verbose($"TarPitDrain.RememberBaseline: returns (no ZDO yet) - inputs (v={v})");
            return;
        }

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
            // a baseline is stored already: nothing to remember
        }

        zdo.Set(VarRefillTime, NowMs());
        SyncRevision(v); // refill counts from the last drain
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitDrain.RememberBaseline", LogSeconds,
                $"TarPitDrain.RememberBaseline: baseline={zdo.GetFloat(VarBaseline)} (v={v})");
        }
    }

    /// Runs on the pit's owner. Returns the volume actually removed.
    internal static float DrainLocal(LiquidVolume v, Vector3 center, float radius, float volume)
    {
        ZNetView nv = Nview(v);
        if (nv == null || !nv.IsValid() || !nv.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitDrain.DrainLocal:121", LogSeconds,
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
                    ModLog.Every("TarPitDrain.DrainLocal:129", LogSeconds,
                        $"TarPitDrain.DrainLocal: returns 0f (line 269) - inputs (v={v}, center={center}, " +
                        $"radius={radius}, volume={volume})");
                }

                return 0f;
            }

            // remember the full volume the first time, so a refill knows where to stop
            RememberBaseline(v, nv);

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
}
