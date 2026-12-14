// TarFlow.cs - Shows the tar being pulled through the hollow hoses. Every pump stroke sends a slug of ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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
[SuppressMessage("Major Code Smell",
    "S3218:Inner class members should not shadow outer class \"static\" or type members",
    Justification = "Nested type field deliberately mirrors the outer name")]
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
internal static class TarFlow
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
            if (s.Pump != pump || s.Claimed || s.NoPour || s.B == null)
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
        Pending.Add(new Timed { At = Time.time + delay, Do = what });
    }

    private static void RunDue()
    {
        float now = Time.time;
        Due.Clear();
        for (int i = 0; i < Pending.Count;)
        {
            if (Pending[i].At <= now)
            {
                Due.Add(Pending[i].Do);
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

    /// Called on every stroke (the pumping player and every client that sees the pump). `takesTar` = false for a stroke
    /// that found nothing to pump: its slug is shown, but no pour will follow it.
    internal static void Stroke(DtpPiece pump, bool takesTar = true, PumpLiquid liquid = PumpLiquid.Tar)
    {
        // T-068: the slug of each liquid has its own switch ([Effects] TarSlugFlow / WaterSlugFlow)
        bool slugOn = liquid == PumpLiquid.Water
            ? ModSettings.WaterSlugFlow == null || ModSettings.WaterSlugFlow.Value
            : ModSettings.TarSlugFlow.Value;
        if (!slugOn)
        {
            ModLog.Verbose("TarFlow: " + liquid + " slug not shown (" +
                           (liquid == PumpLiquid.Water ? "WaterSlugFlow" : "TarSlugFlow") + " off)");
            return;
        }

        if (!Enabled || pump == null)
        {
            string why = _disabled
                ? "switched off after an error this session"
                : "TarFlow / Effects off or no graphics";
            ModLog.Verbose("TarFlow: stroke not shown (" + (pump == null ? "no pump" : why) + ")");
            return;
        }

        GameObject go = null;
        Mesh mesh = null;
        try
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
            int dropped = 0;
            while (Slugs.Count >= MaxSlugs)
            {
                Remove(0);
                dropped++;
            }

            go = new GameObject("slug");
            go.transform.SetParent(_host.transform, false);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            Vector3? from = intake != null ? intake.Pts[0] : null;
            Vector3? to = outlet != null ? outlet.Pts[outlet.Pts.Count - 1] : null;
            mr.sharedMaterial =
                liquid == PumpLiquid.Water ? WaterMat(PoolHooks.ColourFor(pump, from, to)) : Mat(liquid);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mesh = new Mesh { name = "DTP_slug" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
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

        Shader sh = Shader.Find("Standard") ?? Shader.Find("Custom/Piece") ?? Shader.Find("Sprites/Default");
        _mat = new Material(sh) { name = "DTP_TarLiquid" };
        var c = new Color(0.035f, 0.028f, 0.02f, 1f);
        _mat.color = c;
        if (_mat.HasProperty("_Glossiness"))
        {
            _mat.SetFloat("_Glossiness", Number0p9);
        }

        if (_mat.HasProperty("_Metallic"))
        {
            _mat.SetFloat("_Metallic", Number0p1);
        }

        {
            Material matValue = _mat;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.Mat:406", Number23, $"Timed.Mat: returns {matValue} (line 406)");
            }

            return matValue;
        }
    }

    private static Material WaterMat(WaterColour look)
    {
        string style = look.Key;
        Material m;
        if (!WaterMats.TryGetValue(style, out m) || m == null)
        {
            Shader sh = Shader.Find("Standard") ?? Shader.Find("Custom/Piece") ?? Shader.Find("Sprites/Default");
            m = new Material(sh) { name = "DTP_WaterLiquid_" + style };
            if (m.HasProperty("_Glossiness"))
            {
                m.SetFloat("_Glossiness", Number0p95);
            }

            if (m.HasProperty("_Metallic"))
            {
                m.SetFloat("_Metallic", 0f);
            }

            WaterMats[style] = m;
            WaterLookKeys.Remove(style);
            ModLog.Verbose("TarFlow: hose water material for the " + style + " style made (shader '" + sh.name + "')");
        }

        Color col, glow;
        col = look.Body;
        glow = look.Glow;
        string from = look.Key;
        string key = from + " " + col + " " + glow, was;
        if (WaterLookKeys.TryGetValue(style, out was) && was == key)
        {
            Material waterMat = m;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.WaterMat:446", Number23, $"Timed.WaterMat: returns {waterMat} (line 446)");
            }

            return waterMat;
        }

        WaterLookKeys[style] = key;
        m.color = col;
        if (m.HasProperty("_EmissionColor"))
        {
            int lit = glow.maxColorComponent > 0.001f ? 1 : 0;
            if (lit == 1)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", glow);
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
        }

        ModLog.Verbose("TarFlow: hose water colour set from the " + from + " water style" +
                       ": colour " + col + ", glow " + glow);
        {
            Material waterMatResult = m;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.WaterMat:475", Number23, $"Timed.WaterMat: returns {waterMatResult} (line 475)");
            }

            return waterMatResult;
        }
    }

    // --- path tracing
    // -------------------------------------------------------------------------------------------------
    /// Pump snap -> ... -> strainer tip / nozzle tip. null = the chain is not complete. Uses the same walk as the drain
    /// check (HoseNetwork.Walk), so what is drawn is exactly what is validated.
    private static Path Trace(DtpPiece pump, string snapKey)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.Trace", Number23, $"Timed.Trace(pump={pump}, snapKey={snapKey})");
        }

        HoseWalk w = HoseNetwork.Walk(pump, snapKey, snapKey.Contains("intake") ? DtpKind.Strainer : DtpKind.Nozzle);
        if (!w.Ok)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.Trace:258", Number23,
                    $"Timed.Trace: returns null (line 499) - inputs (pump={pump}, snapKey={snapKey})");
            }

            return null;
        }

        var path = new Path();
        path.Add(w.Start.position);
        foreach (HoseLink l in w.Links)
        {
            if (l.Piece.Kind == DtpKind.Elbow)
            {
                AddElbow(path, l.Piece, l.Entry.position, l.Exit.position);
            }
            else
            {
                path.Add(l.Entry.position);
                path.Add(l.Exit.position);
            }
        }

        path.Add(w.TerminalEntry.position);
        path.Add(w.Terminal.Kind == DtpKind.Strainer ? w.Terminal.StrainerTip : w.Terminal.NozzleTip);
        {
            Path trace = path;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.Trace:526", Number23, $"Timed.Trace: returns {trace} (line 526)");
            }

            return trace;
        }
    }

    /// Centre line of the elbow tube: stub, quarter circle of BendRadius, stub (same as the Blender model).
    private static void AddElbow(Path path, DtpPiece elbow, Vector3 a, Vector3 b)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.AddElbow", Number23, $"Timed.AddElbow(path={path}, elbow={elbow}, a={a}, b={b})");
        }

        Vector3 c = elbow.transform.TransformPoint(ElbowCorner);
        Vector3 u = (a - c).normalized, w = (b - c).normalized;
        const float r = BendRadius;
        Vector3 t1 = c + u * r, t2 = c + w * r, o = c + (u + w) * r;
        path.Add(a);
        path.Add(t1);
        Vector3 d0 = t1 - o, d1 = t2 - o;
        for (int k = 1; k < Number82; k++)
        {
            path.Add(o + Vector3.Slerp(d0, d1, k / Number8));
        }

        path.Add(t2);
        path.Add(b);
    }

    private static Path Reverse(Path p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.Reverse", Number23, $"Timed.Reverse(p={p})");
        }

        var r = new Path();
        for (int i = p.Pts.Count - 1; i >= 0; i--)
        {
            r.Add(p.Pts[i]);
        }

        {
            Path reverse = r;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.Reverse:574", Number23, $"Timed.Reverse: returns {reverse} (line 574)");
            }

            return reverse;
        }
    }

    // --- geometry
    // -------------------------------------------------------------------------------------------------------
    private static Vector3 At(Path p, float s)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.At", Number23, $"Timed.At(p={p}, s={s})");
        }

        s = Mathf.Clamp(s, 0f, p.Length);
        int i = p.Cum.BinarySearch(s);
        if (i < 0)
        {
            i = ~i;
        }

        i = Mathf.Clamp(i, 1, p.Pts.Count - 1);
        float seg = p.Cum[i] - p.Cum[i - 1];
        float t = seg > 1e-5f ? (s - p.Cum[i - 1]) / seg : 0f;
        {
            var lerp = Vector3.Lerp(p.Pts[i - 1], p.Pts[i], t);
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.At:604", Number23, $"Timed.At: returns {lerp} (line 604)");
            }

            return lerp;
        }
    }

    /// Appends a tube for path distance [s0, s1] (clipped to the path).
    private static void AddTube(Path p, float s0, float s1, float radius)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.AddTube", Number23, $"Timed.AddTube(p={p}, s0={s0}, s1={s1}, radius={radius})");
        }

        if (p == null || p.Pts.Count < 2)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.AddTube:313", Number23,
                    $"Timed.AddTube: returns (line 624) - inputs (p={p}, s0={s0}, s1={s1}, radius={radius})");
            }

            return;
        }

        s0 = Mathf.Max(s0, 0f);
        s1 = Mathf.Min(s1, p.Length);
        if (s1 - s0 < Number0p02)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.AddTube:315", Number23,
                    $"Timed.AddTube: returns (line 637) - inputs (p={p}, s0={s0}, s1={s1}, radius={radius})");
            }

            return;
        }

        int rings = Mathf.Max(2, Mathf.CeilToInt((s1 - s0) / Step) + 1);
        int first = Verts.Count;
        Vector3 n = Vector3.zero,
            tanFirst = Vector3.forward,
            tanLast = Vector3.forward,
            centreFirst = Vector3.zero,
            centreLast = Vector3.zero;
        for (int i = 0; i < rings; i++)
        {
            float s = Mathf.Lerp(s0, s1, i / (float)(rings - 1));
            Vector3 c = At(p, s);
            Vector3 tan = (At(p, s + 0.04f) - At(p, s - 0.04f)).normalized;
            if (tan.sqrMagnitude < Number0p5)
            {
                tan = Vector3.forward;
            }

            if (i == 0)
            {
                n = Vector3.Cross(tan, Mathf.Abs(tan.y) > Number0p95 ? Vector3.right : Vector3.up).normalized;
                tanFirst = tan;
                centreFirst = c;
            }
            else
            {
                n = (n - tan * Vector3.Dot(n, tan)).normalized; // parallel transport: no twisting between rings
            }

            var bi = Vector3.Cross(tan, n);
            for (int j = 0; j < Seg; j++)
            {
                float ang = 2f * Mathf.PI * j / Seg;
                Verts.Add(c + (n * Mathf.Cos(ang) + bi * Mathf.Sin(ang)) * radius);
            }

            tanLast = tan;
            centreLast = c;
        }

        for (int i = 0; i < rings - 1; i++)
        {
            for (int j = 0; j < Seg; j++)
            {
                int j2 = (j + 1) % Seg;
                int a = first + i * Seg + j,
                    b = first + i * Seg + j2,
                    c2 = first + (i + 1) * Seg + j,
                    d = first + (i + 1) * Seg + j2;
                Tris.Add(a);
                Tris.Add(b);
                Tris.Add(c2);
                Tris.Add(b);
                Tris.Add(d);
                Tris.Add(c2);
            }
        }

        // rounded-ish ends: one apex vertex in front of the head ring and behind the tail ring
        int apexHead = Verts.Count;
        Verts.Add(centreLast + tanLast * radius * Number0p9);
        int apexTail = Verts.Count;
        Verts.Add(centreFirst - tanFirst * radius * Number0p9);
        int lastRing = first + (rings - 1) * Seg;
        for (int j = 0; j < Seg; j++)
        {
            int j2 = (j + 1) % Seg;
            Tris.Add(lastRing + j);
            Tris.Add(lastRing + j2);
            Tris.Add(apexHead);
            Tris.Add(first + j2);
            Tris.Add(first + j);
            Tris.Add(apexTail);
        }
    }

    internal static void Tick()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.Tick", Number23, $"Timed.Tick: {Pending.Count} pending pour(s)");
        }

        if (Pending.Count > 0)
        {
            RunDue(); // before the meshes: the pour starts in the frame the head reaches the nozzle
        }

        float speed = ModSettings.LiquidFlowSpeed.Value, len = ModSettings.TarSlugLength.Value;
        const float radius = 0.042f; // bore radius is 0.048
        for (int i = Slugs.Count - 1; i >= 0; i--)
        {
            Slug s = Slugs[i];
            float la = s.A != null ? s.A.Length : 0f, lb = s.B != null ? s.B.Length : 0f;
            float total = la + (s.A != null && s.B != null ? PumpGap : 0f) + lb;
            float head = (Time.time - s.T0) * speed, tail = head - len;
            if (tail >= total)
            {
                Remove(i);
                continue;
            }

            Verts.Clear();
            Tris.Clear();
            if (s.A != null)
            {
                AddTube(s.A, tail, head, radius);
            }

            if (s.B != null)
            {
                float off = la + (s.A != null ? PumpGap : 0f);
                AddTube(s.B, tail - off, head - off, radius);
            }

            s.Mesh.Clear();
            if (Verts.Count == 0)
            {
                continue;
            }

            s.Mesh.SetVertices(Verts);
            s.Mesh.SetTriangles(Tris, 0);
            s.Mesh.RecalculateNormals();
            s.Mesh.RecalculateBounds();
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
        internal float At;
        internal Action Do;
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
