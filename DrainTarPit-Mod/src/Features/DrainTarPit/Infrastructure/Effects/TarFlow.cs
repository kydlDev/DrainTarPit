// TarFlow.cs - Shows the tar being pulled through the hollow hoses. Every pump stroke sends a slug of ...

using System;
using System.Collections.Generic;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DrainTarPit.Effects;

/// <summary>
///     Shows the tar being pulled through the hollow hoses. Every pump stroke sends a slug of tar from the strainer tip
///     up the intake chain, through the pump and on along the outlet chain to the nozzle. The chains are traced from
///     the placed pieces (the same snap-point rule as HoseNetwork), straight pieces follow their snap points and elbows
///     follow the real bend of the model (radius 0.45 m, straight stubs). A slug is a tube mesh rebuilt every frame
///     along that path; it is thinner than the bore, so it sits inside the hose wall. Skipped on a dedicated server and
///     when [Effects] TarFlow = false.
/// </summary>
internal static partial class TarFlow
{
    private const double Number23 = 2d;
    private const float Number0p9 = 0.9f;
    private const float Number0p95 = 0.95f;
    private const float Number0p5 = 0.5f;
    private const float Number0p02 = 0.02f;
    private const float Number8 = 8f;
    private const int Number82 = 8;
    private const float Number0p1 = 0.1f;

    private const float BendRadius = 0.45f; // elbow centre line radius (Blender build_elbow, R)
    private const float PumpGap = 0.6f; // virtual length through the pump body (not drawn)
    private const float Step = 0.08f; // ring spacing along the path
    private const int Seg = 8;
    private const int MaxSlugs = 8;

    // Bug #8: a pour used to claim only a slug started less than 1.5 s ago, so on a laggy host (drain reply later than
    // that) the claim failed and the pour played at once, out of sync with its slug. Now a slug can be claimed until it
    // has reached the nozzle plus MatchSlack seconds of lag.
    private const float MatchSlack = 1.5f;

    private static readonly Vector3
        ElbowCorner = new(0.31f, 0.11f, -0.31f); // elbow prefab: corner of the two legs (local)

    private static readonly List<Slug> Slugs = new();
    private static GameObject _host;
    private static Material _mat;

    private static readonly Dictionary<string, Material>
        WaterMats = new(); // T-60: one hose water material per water style

    // Bug #3: an error used to set ModSettings.TarSlugFlow.Value = false, which BepInEx saved into the config file (the
    // switch stayed off after a restart). It is now a runtime-only switch like PumpFx._disabled: the config file is
    // never touched, the next game launch tries again.
    private static bool _disabled;

    private static readonly List<Timed> Pending = new();
    private static readonly List<Action> Due = new();

    // water in the hoses: lighter and glossy so it reads as water against the dark tar. T-053 (user: blue hose water
    // next to a red Ashlands pool): the colour follows the pool water style in use, re-checked on every stroke (style
    // switched live, F8 tuning, reset). T-60 (user: "water in pipe does not follow the user's style"): one material per
    // style, the style of the pool this pump moves water from / to as this player sees it (WaterTint.StyleFor), so two
    // pumps next to differently styled pools each show their own colour.
    private static readonly Dictionary<string, string> WaterLookKeys = new();

    private static readonly List<Vector3> Verts = new();
    private static readonly List<int> Tris = new();

    private static bool Enabled =>
        !_disabled && ModSettings.EffectsOn && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

    private static void EnsureHost()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slug.EnsureHost", Number23, $"Slug.EnsureHost: host exists={_host != null}");
        }

        if (_host != null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Slug.EnsureHost:65", Number23,
                    $"Slug.EnsureHost: returns (line 77) - when _host != null: _host={_host}");
            }

            return;
        }

        _host = new GameObject("DTP_TarFlow");
        Object.DontDestroyOnLoad(_host);
        _host.AddComponent<TarFlowRunner>();
    }

    // --- timing hooks for the nozzle effects
    // -------------------------------------------------------------------------- The pour at the nozzle (stream, sound,
    // deposit) is meant to happen when the slug of its stroke gets there. Strokes and pours are matched first-in
    // first-out per pump: every stroke that takes tar starts one slug (Stroke), every confirmed drain claims the oldest
    // unclaimed one (ClaimArrival).

    /// Expected outcome: true when the slug belongs to this pump and still waits for its pour (not claimed, not
    /// cancelled, its path exists).
    private static bool Claimable(Slug s, DtpPiece pump)
    {
        bool claimable = s.Pump == pump && !s.Claimed && !s.NoPour && s.B != null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slug.Claimable", Number23, $"Slug.Claimable: returns {claimable} (pump={pump})");
        }

        return claimable;
    }

    /// Seconds from now until the slug of the oldest unclaimed stroke of this pump reaches the nozzle (0 = it is there
    /// already), and marks that slug as taken. -1 = no slug to follow (TarFlow off, none in flight): the caller should
    /// not wait.
    internal static float ClaimArrival(DtpPiece pump)
    {
        if (pump == null)
        {
            ModLog.Verbose($"TarFlow: pour not matched, no pump (pump={pump != null})");
            return -1f;
        }

        float speed = Mathf.Max(0.1f, ModSettings.LiquidFlowSpeed.Value), now = Time.time;
        int stale = 0;
        for (int i = 0; i < Slugs.Count; i++)
        {
            Slug s = Slugs[i];
            if (!Claimable(s, pump))
            {
                continue;
            }

            float travel = s.Total / speed; // seconds from the stroke until the head reaches the nozzle
            if (now - s.T0 > travel + MatchSlack)
            {
                stale++;
                continue;
            }

            s.Claimed = true;
            float
                wait = Mathf.Max(0f,
                    s.T0 + travel -
                    now); // same formula as Tick: the head is at the nozzle when (now - T0) * speed >= Total
            ModLog.Verbose("TarFlow: pour matched to a slug started " + (now - s.T0).ToString("0.00") +
                           " s ago (travel " + travel.ToString("0.00") + " s), waits " + wait.ToString("0.00") + " s" +
                           (stale > 0 ? ", " + stale + " older slugs too old to match" : ""));
            {
                float claimArrival = wait;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Slug.ClaimArrival:134", Number23,
                        $"Slug.ClaimArrival: returns {claimArrival} (line 134)");
                }

                return claimArrival;
            }
        }

        ModLog.Verbose("TarFlow: pour not matched (no unclaimed slug of this pump" +
                       (stale > 0 ? "; " + stale + " too old" : "") + "), it plays at once");
        return -1f;
    }

    /// Runs `what` after `delay` seconds, on the same clock (Time.time) and in the same frame step as the slug
    /// animation.
    internal static void Schedule(float delay, Action what)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.Schedule", Number23, $"Timed.Schedule(delay={delay}, what={what})");
        }

        if (what == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.Schedule:107", Number23,
                    $"Timed.Schedule: returns (line 160) - inputs (delay={delay}, what={what})");
            }

            return;
        }

        EnsureHost();
        Pending.Add(new Timed { DueAt = Time.time + delay, Run = what });
    }

    private static void RunDue()
    {
        float now = Time.time;
        Due.Clear();
        for (int i = 0; i < Pending.Count;)
        {
            if (Pending[i].DueAt <= now)
            {
                Due.Add(Pending[i].Run);
                Pending.RemoveAt(i);
            }
            else
            {
                i++;
            }
        }

        for (int i = 0; i < Due.Count; i++)
        {
            try
            {
                Due[i]();
            }
            catch (Exception e)
            {
                ModLog.Warn("TarFlow: scheduled effect failed: " + e.Message);
            }
        }

        Due.Clear();
    }

    /// True when no slug is to be shown: that liquid's switch is off ([Effects] TarSlugFlow / WaterSlugFlow, T-068),
    /// or TarFlow is off / has no pump.
    private static bool SlugBlocked(DtpPiece pump, PumpLiquid liquid)
    {
        bool blocked = true;
        bool water = liquid == PumpLiquid.Water;
        bool slugOn = water
            ? ModSettings.WaterSlugFlow == null || ModSettings.WaterSlugFlow.Value
            : ModSettings.TarSlugFlow.Value;
        if (!slugOn)
        {
            ModLog.Verbose("TarFlow: " + liquid + " slug not shown (" + (water ? "WaterSlugFlow" : "TarSlugFlow") +
                           " off)");
        }
        else if (!Enabled || pump == null)
        {
            string why = _disabled
                ? "switched off after an error this session"
                : "TarFlow / Effects off or no graphics";
            ModLog.Verbose("TarFlow: stroke not shown (" + (pump == null ? "no pump" : why) + ")");
        }
        else
        {
            blocked = false;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarFlow.SlugBlocked", Number23,
                $"TarFlow.SlugBlocked: returns {blocked} (pump={pump}, liquid={liquid})");
        }

        return blocked;
    }

    /// Called on every stroke (the pumping player and every client that sees the pump). `takesTar` = false for a stroke
    /// that found nothing to pump: its slug is shown, but no pour will follow it.
    internal static void Stroke(DtpPiece pump, bool takesTar = true, PumpLiquid liquid = PumpLiquid.Tar)
    {
        if (SlugBlocked(pump, liquid))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarFlow.Stroke:blocked", Number23,
                    $"TarFlow.Stroke: returns (blocked) - inputs (pump={pump}, liquid={liquid})");
            }

            return;
        }

        GameObject go = null;
        Mesh mesh = null;
        try
        {
            StartSlug(pump, takesTar, liquid, ref go, ref mesh);
        }
        catch (MissingReferenceException e)
        {
            // a hose / the pump was removed while its chain was traced (hammer, destroyed piece): only this stroke is
            // skipped, the effect stays on
            DropHalfMade(go, mesh);
            if (RuleLog.IsOn())
            {
                ModLog.Warn("TarFlow: stroke skipped, a piece of the chain was removed while tracing it: " + e.Message);
            }
        }
        catch (Exception e)
        {
            DropHalfMade(go, mesh);
            _disabled = true;
            ModLog.Warn("TarFlow switched off for this session after an error (the config file is not changed): " + e);
        }
    }

    private static void StartSlug(DtpPiece pump, bool takesTar, PumpLiquid liquid, ref GameObject go, ref Mesh mesh)
    {
        Path intake = Trace(pump, "intake");
        Path outlet = Trace(pump, "outlet");
        if (intake == null && outlet == null)
        {
            ModLog.Verbose(
                $"TarFlow: stroke not shown, neither the intake nor the outlet chain is complete " +
                $"(intake={intake != null}, outlet={outlet != null})");
            return;
        }

        if (intake != null)
        {
            intake = Reverse(intake); // strainer tip -> pump
        }

        EnsureHost();
        int dropped = DropOldestSlugs();
        NewSlugObject(pump, liquid, intake, outlet, ref go, ref mesh);
        float la = intake != null ? intake.Length : 0f, lb = outlet != null ? outlet.Length : 0f;
        var slug = new Slug
        {
            A = intake,
            B = outlet,
            T0 = Time.time,
            Go = go,
            Mesh = mesh,
            Pump = pump,
            NoPour = !takesTar,
            Total = la + (intake != null && outlet != null ? PumpGap : 0f) + lb
        };
        Slugs.Add(slug);
        ModLog.Verbose("TarFlow: " + liquid + " slug started, intake " + la.ToString("0.00") + " m, outlet " +
                       lb.ToString("0.00") + " m, total " + slug.Total.ToString("0.00") +
                       " m" + (takesTar ? "" : " (no pour follows: nothing to pump)") + (dropped > 0
                           ? ", " + dropped + " oldest slugs dropped (max " + MaxSlugs + ")"
                           : ""));
    }

    private static int DropOldestSlugs()
    {
        int dropped = 0;
        while (Slugs.Count >= MaxSlugs)
        {
            Remove(0);
            dropped++;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarFlow.DropOldestSlugs", Number23,
                $"TarFlow.DropOldestSlugs: returns {dropped} (max={MaxSlugs})");
        }

        return dropped;
    }

    /// The slug's game object (renderer with the liquid's material, dynamic mesh) under the TarFlow host.
    private static void NewSlugObject(DtpPiece pump, PumpLiquid liquid, Path intake, Path outlet, ref GameObject go,
        ref Mesh mesh)
    {
        go = new GameObject("slug");
        go.transform.SetParent(_host.transform, false);
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        Vector3? from = intake != null ? intake.Pts[0] : null;
        Vector3? to = outlet != null ? outlet.Pts[outlet.Pts.Count - 1] : null;
        mr.sharedMaterial = liquid == PumpLiquid.Water ? WaterMat(PoolHooks.ColourFor(pump, from, to)) : Mat(liquid);
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mesh = new Mesh { name = "DTP_slug" };
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarFlow.NewSlugObject", Number23,
                $"TarFlow.NewSlugObject: pump={pump}, liquid={liquid}, from={from}, to={to}");
        }
    }

    private static void DropHalfMade(GameObject go, Mesh mesh)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.DropHalfMade", Number23, $"Timed.DropHalfMade(go={go}, mesh={mesh})");
        }

        bool tracked = false;
        for (int i = 0; i < Slugs.Count; i++)
        {
            if (Slugs[i].Go == go && go != null)
            {
                tracked = true;
            }
        }

        if (tracked)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.DropHalfMade:186", Number23,
                    $"Timed.DropHalfMade: returns (line 321) - inputs (go={go}, mesh={mesh})");
            }

            return;
        } // it made it into the list: Tick / Remove clean it up

        if (mesh != null)
        {
            Object.Destroy(mesh);
        }

        if (go != null)
        {
            Object.Destroy(go);
        }
    }

    private static void Remove(int i)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.Remove", Number23, $"Timed.Remove(i={i})");
        }

        Slug s = Slugs[i];
        if (s.Mesh != null)
        {
            Object.Destroy(s.Mesh);
        }

        if (s.Go != null)
        {
            Object.Destroy(s.Go);
        }

        Slugs.RemoveAt(i);
    }

    /// Expected outcome: the glossy near-black tar material (Standard shader, else Custom/Piece, else Sprites/Default).
    private static Material BuildTarMaterial()
    {
        Shader sh = Shader.Find("Standard") ?? Shader.Find("Custom/Piece") ?? Shader.Find("Sprites/Default");
        var mat = new Material(sh) { name = "DTP_TarLiquid" };
        mat.color = new Color(0.035f, 0.028f, 0.02f, 1f);
        if (mat.HasProperty("_Glossiness"))
        {
            mat.SetFloat("_Glossiness", Number0p9);
        }

        if (mat.HasProperty("_Metallic"))
        {
            mat.SetFloat("_Metallic", Number0p1);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.BuildTarMaterial", Number23, $"Timed.BuildTarMaterial: returns {mat} (shader={sh})");
        }

        return mat;
    }

    private static Material Mat(PumpLiquid liquid = PumpLiquid.Tar)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.Mat", Number23, $"Timed.Mat(liquid={liquid})");
        }

        if (liquid == PumpLiquid.Water)
        {
            Material mat = WaterMat(PoolHooks.ColourFor(null, null, null));
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.Mat:371", Number23, $"Timed.Mat: returns {mat} (line 371)");
            }

            return mat;
        }

        if (_mat != null)
        {
            Material matResult = _mat;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.Mat:382", Number23, $"Timed.Mat: returns {matResult} (line 382)");
            }

            return matResult;
        }

        _mat = BuildTarMaterial();
        {
            Material matValue = _mat;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.Mat:406", Number23, $"Timed.Mat: returns {matValue} (line 406)");
            }

            return matValue;
        }
    }

    private sealed class Path
    {
        private const double Number22 = 2d;
        private const float Epsilon0p002 = 0.002f;

        internal readonly List<float> Cum = new();
        internal readonly List<Vector3> Pts = new();
        internal float Length;

        internal void Add(Vector3 p)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Path.Add", Number22, $"Path.Add(p={p})");
            }

            if (Pts.Count > 0)
            {
                float d = Vector3.Distance(Pts[Pts.Count - 1], p);
                if (d < Epsilon0p002)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Path.Add:790", Number22, $"Path.Add: returns (line 790) - inputs (p={p})");
                    }

                    return;
                }

                Length += d;
            }

            Pts.Add(p);
            Cum.Add(Length);
        }
    }

    private sealed class Slug
    {
        internal Path A, B;
        internal bool Claimed, NoPour;
        internal GameObject Go;
        internal Mesh Mesh;
        internal DtpPiece Pump;
        internal float T0, Total;
    }

    private sealed class Timed
    {
        internal float DueAt;
        internal Action Run;
    }
}

internal sealed class TarFlowRunner : MonoBehaviour
{
    private const double Number2 = 2d;

    private void Update()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarFlowRunner.Update", Number2, $"TarFlowRunner.Update(): tick={Environment.TickCount}");
        }

        TarFlow.Tick();
    }
}
