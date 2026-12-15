// TarPits.cs - How vanilla tar pits work (from assembly_valheim.dll): a pit is a LiquidVolume with ...

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Drain;

/// <summary>
///     How vanilla tar pits work (from assembly_valheim.dll): a pit is a LiquidVolume with m_liquidType == Tar. It is a
///     height field - m_depths holds (m_width+1)^2 floats (metres of tar per cell, index = z * (m_width+1) + x),
///     m_heights the ground height per cell, cell size m_scale, centred on the object's position. A worker thread evens
///     neighbouring surfaces (m_viscocity) and keeps the total volume constant, under the m_meshDataLock lock. The ZDO
///     owner saves the depths to the ZDO (s_liquidData) and everybody else reloads them when the revision changes.
///     Draining = subtracting depth from cells near the strainer on the OWNER (we RPC the owner), flagging the volume
///     dirty + needsSaving. The simulation then pulls the rest of the pit towards the hole, so the level drops
///     gradually and a concave pit empties from its deepest point. The code is split over several static classes
///     (PROJECT_RULES rule 8: no class over 500 lines). This class keeps the shared basics (reflection fields, the
///     lock, geometry, sampling, constants); TarPitTracking, TarPitDrain, TarPitDeposit, TarPitFlood, TarPitStats,
///     TarPitFlow, TarPitSettle, TarPitWalls, TarPitHooks and TarPitDebug hold the rest.
/// </summary>
internal static class TarPits
{
    private const double Number2 = 2d;
    private const float Epsilon0p001 = 0.001f;
    private const int Number8 = 8;
    private const int Number22 = 2;
    private const float Number0p01 = 0.01f;

    internal const string RpcDrain = "DTP_Drain"; // client -> pit owner: remove tar
    internal const string RpcDrained = "DTP_Drained"; // pit owner -> requesting client: how much was really removed

    internal const string
        ZPool = "DTP_pool",
        ZPoolOld = "TPD_pool"; // ZDO flag on the pools the pump made (WaterAndTarPools; no self-refill)

    internal const string
        RpcDeposit =
            "DTP_Deposit"; // client -> pit owner: pour tar INTO a tar volume (fills the basin around the point)

    // WORLD KEYS: VarBaseline, VarRefillTime (in TarPitDrain), TarPits.ZPool, DtpPiece.ZLiquid and
    // RunoffCleanup.ZRunoff use the "DTP_" prefix; worlds saved before the rename hold "TPD_" keys, which are still
    // read (ZdoKeys: read new, fall back to old; write new).
    internal const string
        VarBaseline = "DTP_baseline",
        VarBaselineOld = "TPD_baseline"; // total volume (m3) before the first drain; used by refill

    internal static readonly List<LiquidVolume> All = new();

    private static readonly FieldInfo FDepths = AccessTools.Field(typeof(LiquidVolume), "m_depths");
    private static readonly FieldInfo FHeights = AccessTools.Field(typeof(LiquidVolume), "m_heights");
    internal static readonly FieldInfo FLock = AccessTools.Field(typeof(LiquidVolume), "m_meshDataLock");
    internal static readonly FieldInfo FDirty = AccessTools.Field(typeof(LiquidVolume), "m_dirty");
    internal static readonly FieldInfo FNeedsSaving = AccessTools.Field(typeof(LiquidVolume), "m_needsSaving");
    private static readonly FieldInfo FNview = AccessTools.Field(typeof(LiquidVolume), "m_nview");

    // Every ZDO.Set on the pit's ZDO bumps its DataRevision, and LiquidVolume.Update -> CheckLoad() reloads the depths
    // from the LAST SAVED data whenever m_lastDataRevision differs. Our own bookkeeping writes (baseline / refill time)
    // therefore threw every drain away. Tell the pit that the revision is ours; the changed depths are written out by
    // its normal CheckSave (m_needsSaving).
    internal static readonly FieldInfo FLastRev = AccessTools.Field(typeof(LiquidVolume), "m_lastDataRevision");

    internal static readonly FieldInfo FHaveHeights = AccessTools.Field(typeof(LiquidVolume), "m_haveHeights");
    internal static readonly FieldInfo FMaxDepth = AccessTools.Field(typeof(LiquidVolume), "m_maxDepth");

    internal static Held Hold(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPits.Hold", Number2, $"TarPits.Hold(v={v})");
        }

        return new Held(FLock.GetValue(v));
    }

    internal static void SyncRevision(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Held.SyncRevision", Number2, $"Held.SyncRevision(v={v})");
        }

        ZNetView nv = Nview(v);
        if (FLastRev != null && nv != null && nv.IsValid())
        {
            FLastRev.SetValue(v, nv.GetZDO().DataRevision);
        }
    }

    internal static bool IsTar(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPits.IsTar(v={v})");
        }

        return v != null && v.m_liquidType == LiquidType.Tar;
    }

    /// A volume this mod handles: vanilla tar pits and tar pools, and water pools made from pumped water (same
    /// height-field simulation, other LiquidType).
    internal static bool IsLiquid(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPits.IsLiquid", Number2, $"TarPits.IsLiquid(v={v})");
        }

        return v != null && (v.m_liquidType == LiquidType.Tar || v.m_liquidType == LiquidType.Water);
    }

    internal static PumpLiquid LiquidOf(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPits.LiquidOf", Number2, $"TarPits.LiquidOf(v={v})");
        }

        return v != null && v.m_liquidType == LiquidType.Water ? PumpLiquid.Water : PumpLiquid.Tar;
    }

    internal static List<float> Depths(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPits.Depths", Number2, $"TarPits.Depths(v={v})");
        }

        return (List<float>)FDepths.GetValue(v);
    }

    internal static List<float> Heights(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPits.Heights", Number2, $"TarPits.Heights(v={v})");
        }

        return (List<float>)FHeights.GetValue(v);
    }

    internal static ZNetView Nview(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPits.Nview", Number2, $"TarPits.Nview(v={v})");
        }

        return FNview.GetValue(v) as ZNetView;
    }

    // --- geometry (mirrors LiquidVolume.WorldToLocal) ---------------------------------------------------------
    internal static Vector2 ToGrid(LiquidVolume v, Vector3 w)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Held.ToGrid", Number2, $"Held.ToGrid(v={v}, w={w})");
        }

        Vector3 o = v.transform.position;
        float half = v.m_width * v.m_scale * -0.5f;
        {
            var toGrid = new Vector2((w.x - (o.x + half)) / v.m_scale, (w.z - (o.z + half)) / v.m_scale);
            if (RuleLog.IsOn())
            {
                ModLog.Every("Held.ToGrid:135", Number2, $"Held.ToGrid: returns {toGrid} (line 135)");
            }

            return toGrid;
        }
    }

    internal static bool InGrid(LiquidVolume v, Vector2 g)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPits.InGrid", Number2, $"TarPits.InGrid(v={v}, g={g})");
        }

        return g.x >= 0f && g.y >= 0f && g.x <= v.m_width && g.y <= v.m_width;
    }

    internal static float DepthAt(LiquidVolume v, List<float> d, float gx, float gy)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Held.DepthAt", Number2, $"Held.DepthAt(v={v}, d={d}, gx={gx}, gy={gy})");
        }

        int stride = v.m_width + 1;
        gx = Mathf.Clamp(gx, 0f, v.m_width);
        gy = Mathf.Clamp(gy, 0f, v.m_width);
        int x = Mathf.Min((int)gx, v.m_width - 1), y = Mathf.Min((int)gy, v.m_width - 1);
        float fx = gx - x, fy = gy - y;
        float a = Mathf.Lerp(d[y * stride + x], d[y * stride + x + 1], fx);
        float b = Mathf.Lerp(d[(y + 1) * stride + x], d[(y + 1) * stride + x + 1], fx);
        {
            float lerp = Mathf.Lerp(a, b, fy);
            if (RuleLog.IsOn())
            {
                ModLog.Every("Held.DepthAt:166", Number2, $"Held.DepthAt: returns {lerp} (line 166)");
            }

            return lerp;
        }
    }

    /// Expected outcome: true (and the tar / water depth under p) when v is a volume of the asked liquid whose grid
    /// holds p and has its depth table; false otherwise (dep = 0).
    private static bool TryDepthIn(LiquidVolume v, Vector3 p, LiquidType type, out float dep)
    {
        dep = 0f;
        bool found = false;
        if (v != null && (type == LiquidType.All || v.m_liquidType == type))
        {
            Vector2 g = ToGrid(v, p);
            found = InGrid(v, g) && TryDepthAtGrid(v, g, out dep);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Held.TryDepthIn", Number2, $"Held.TryDepthIn: returns {found} (depth={dep}, type={type})");
        }

        return found;
    }

    /// Expected outcome: true and the interpolated depth at grid point g when v's depth table is complete.
    private static bool TryDepthAtGrid(LiquidVolume v, Vector2 g, out float dep)
    {
        bool complete;
        using (Hold(v))
        {
            List<float> d = Depths(v);
            complete = d != null && d.Count >= (v.m_width + 1) * (v.m_width + 1);
            dep = complete ? DepthAt(v, d, g.x, g.y) : 0f;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Held.TryDepthAtGrid", Number2, $"Held.TryDepthAtGrid: returns {complete} (depth={dep})");
        }

        return complete;
    }

    /// Finds the pit under world point p. depth = tar depth there, surfaceY = world height of the tar surface.
    internal static bool TrySample(Vector3 p, out LiquidVolume vol, out float depth, out float surfaceY,
        LiquidType type = LiquidType.Tar)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Held.TrySample", Number2, $"Held.TrySample(p={p}, type={type})");
        }

        vol = null;
        depth = 0f;
        surfaceY = 0f;
        foreach (LiquidVolume v in All)
        {
            float dep;
            if (!TryDepthIn(v, p, type, out dep))
            {
                continue; // only volumes of the asked liquid: a tar strainer never sees a water pool
            }

            if (vol == null || dep > depth)
            {
                vol = v;
                depth = dep;
                surfaceY = v.GetSurface(p);
            }
        }

        {
            bool trySample = vol != null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Held.TrySample:222", Number2, $"Held.TrySample: returns {trySample} (line 222)");
            }

            return trySample;
        }
    }

    /// Like TrySample, but also looks around p (two rings of 8 points up to `radius` away) and returns the deepest tar
    /// it finds, so the strainer does not have to be dipped in exactly the right spot. `at` = the sampled point.
    internal static bool TrySampleNear(Vector3 p, float radius, out LiquidVolume vol, out float depth,
        out float surfaceY,
        out Vector3 at, LiquidType type = LiquidType.Tar)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Held.TrySampleNear", Number2, $"Held.TrySampleNear(p={p}, radius={radius}, type={type})");
        }

        TrySample(p, out vol, out depth, out surfaceY, type);
        at = p;
        if (radius < Number0p01)
        {
            bool trySampleNear = vol != null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Held.TrySampleNear:246", Number2,
                    $"Held.TrySampleNear: returns {trySampleNear} (line 246)");
            }

            return trySampleNear;
        }

        for (int ring = 1; ring <= Number22; ring++)
        {
            for (int i = 0; i < Number8; i++)
            {
                float ang = i * Mathf.PI * 0.25f, r = radius * ring * 0.5f;
                Vector3 q = p + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                LiquidVolume v2;
                float d2, s2;
                if (TrySample(q, out v2, out d2, out s2, type) && (vol == null || d2 > depth + Epsilon0p001))
                {
                    vol = v2;
                    depth = d2;
                    surfaceY = s2;
                    at = q;
                }
            }
        }

        {
            bool trySampleNearResult = vol != null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Held.TrySampleNear:152", Number2,
                    $"Held.TrySampleNear: returns {trySampleNearResult} (line 275)");
            }

            return trySampleNearResult;
        }
    }

    internal static float TotalVolume(LiquidVolume v)
    {
        float sum = 0f;
        using (Hold(v))
        {
            List<float> d = Depths(v);
            // bug #10: a volume whose depth list does not exist yet (just spawned / not loaded) counts as empty instead
            // of throwing
            if (d == null)
            {
                ModLog.Verbose("Pit " + v.name + ": volume asked before its depth list exists, counted as 0 m3");
                return 0f;
            }

            for (int i = 0; i < d.Count; i++)
            {
                sum += d[i];
            }
        }

        {
            float totalVolume = sum * v.m_scale * v.m_scale;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Held.TotalVolume:306", Number2, $"Held.TotalVolume: returns {totalVolume} (line 306)");
            }

            return totalVolume;
        }
    }

    /// Flags one of our own pools in its ZDO (no self-refill) without making the volume reload its (empty) saved data.
    internal static void MarkPool(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Held.MarkPool(v={v})");
        }

        ZNetView nv = Nview(v);
        if (nv == null || !nv.IsValid())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Held.MarkPool: returns (line 326) - inputs (v={v})");
            }

            return;
        }

        nv.GetZDO().Set(ZPool, true);
        SyncRevision(v);
    }

    internal static bool Contains(LiquidVolume v, Vector3 p, float margin)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Held.Contains", Number2, $"Held.Contains(v={v}, p={p}, margin={margin})");
        }

        Vector2 g = ToGrid(v, p);
        float m = margin / v.m_scale;
        {
            bool contains = g.x >= m && g.y >= m && g.x <= v.m_width - m && g.y <= v.m_width - m;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Held.Contains:349", Number2, $"Held.Contains: returns {contains} (line 349)");
            }

            return contains;
        }
    }

    internal static bool HeightsReady(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPits.HeightsReady(v={v})");
        }

        return FHaveHeights == null || (bool)FHaveHeights.GetValue(v);
    }

    internal static bool IsPumpPool(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Held.IsPumpPool", Number2, $"Held.IsPumpPool(v={v})");
        }

        ZNetView nv = Nview(v);
        {
            bool isPumpPool = nv != null && nv.IsValid() && nv.GetZDO() != null &&
                              ZdoKeys.Bool(nv.GetZDO(), ZPool, ZPoolOld);
            if (RuleLog.IsOn())
            {
                ModLog.Every("Held.IsPumpPool:375", Number2, $"Held.IsPumpPool: returns {isPumpPool} (line 375)");
            }

            return isPumpPool;
        }
    }

    // The pit's worker thread rewrites m_depths under m_meshDataLock; every read / write here takes it too. IL of
    // LiquidVolume.UpdateThread / Update (assembly_valheim.dll): the game does Monitor.Enter / Monitor.TryEnter on this
    // field, i.e. it is a plain object used as a Monitor (NOT a System.Threading.Mutex - the old code cast it to a
    // Mutex, got null and so took no lock at all, which let the sim thread overwrite drained / deposited depths).
    // Monitor is re-entrant, so callers that already hold it (DrainLocal / RefillTick) are fine. A Mutex is still
    // handled in case a future game version changes the field type.
    internal sealed class Held : IDisposable
    {
        private readonly object _o;
        private readonly bool _taken;

        internal Held(object o)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Held.Held(o={o})");
            }

            _o = o;
            if (_o == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"Held.Held: returns (line 405) - inputs (o={o})");
                }

                return;
            }

            var mx = _o as Mutex;
            if (mx != null)
            {
                mx.WaitOne();
                _taken = true;
            }
            else
            {
                Monitor.Enter(_o, ref _taken);
            }
        }

        public void Dispose()
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Held.Dispose: taken={_taken}");
            }

            if (!_taken)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"Held.Dispose: returns (line 434) - when !_taken: _taken={_taken}");
                }

                return;
            }

            var mx = _o as Mutex;
            if (mx != null)
            {
                mx.ReleaseMutex();
            }
            else
            {
                Monitor.Exit(_o);
            }
        }
    }
}
