// TarFlow.Part2.cs - more members of TarFlow (class split: no class over 500 lines)

using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Effects;

internal static partial class TarFlow
{
    private const float GlowThreshold = 0.001f;

    private static Material WaterMat(WaterColour look)
    {
        string style = look.Key;
        Material m;
        if (!WaterMats.TryGetValue(style, out m) || m == null)
        {
            m = NewWaterMat(style);
        }

        string key = look.Key + " " + look.Body + " " + look.Glow, was;
        if (!WaterLookKeys.TryGetValue(style, out was) || was != key)
        {
            WaterLookKeys[style] = key;
            ApplyWaterLook(m, look);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.WaterMat:done", LogSeconds, $"Timed.WaterMat: returns {m} (style={style}, key={key})");
        }

        return m;
    }

    private static Material NewWaterMat(string style)
    {
        Shader sh = Shader.Find("Standard") ?? Shader.Find("Custom/Piece") ?? Shader.Find("Sprites/Default");
        var m = new Material(sh) { name = "DTP_WaterLiquid_" + style };
        if (m.HasProperty("_Glossiness"))
        {
            m.SetFloat("_Glossiness", WaterGloss);
        }

        if (m.HasProperty("_Metallic"))
        {
            m.SetFloat("_Metallic", 0f);
        }

        WaterMats[style] = m;
        WaterLookKeys.Remove(style);
        ModLog.Verbose("TarFlow: hose water material for the " + style + " style made (shader '" + sh.name + "')");
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarFlow.NewWaterMat", LogSeconds, $"TarFlow.NewWaterMat: returns {m} (style={style})");
        }

        return m;
    }

    private static void ApplyWaterLook(Material m, WaterColour look)
    {
        Color col = look.Body;
        Color glow = look.Glow;
        m.color = col;
        if (m.HasProperty("_EmissionColor"))
        {
            if (glow.maxColorComponent > GlowThreshold)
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

        ModLog.Verbose("TarFlow: hose water colour set from the " + look.Key + " water style: " +
                       "colour " + col + ", glow " + glow);
    }

    // --- path tracing
    // -------------------------------------------------------------------------------------------------
    /// Pump snap -> ... -> strainer tip / nozzle tip. null = the chain is not complete. Uses the same walk as the drain
    /// check (HoseNetwork.Walk), so what is drawn is exactly what is validated.
    private static Path Trace(DtpPiece pump, string snapKey)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.Trace", LogSeconds, $"Timed.Trace(pump={pump}, snapKey={snapKey})");
        }

        HoseWalk w = HoseNetwork.Walk(pump, snapKey, snapKey.Contains("intake") ? DtpKind.Strainer : DtpKind.Nozzle);
        if (!w.Ok)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.Trace:258", LogSeconds,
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
                ModLog.Every("Timed.Trace:526", LogSeconds, $"Timed.Trace: returns {trace} (line 526)");
            }

            return trace;
        }
    }

    /// Centre line of the elbow tube: stub, quarter circle of BendRadius, stub (same as the Blender model).
    private static void AddElbow(Path path, DtpPiece elbow, Vector3 a, Vector3 b)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.AddElbow", LogSeconds, $"Timed.AddElbow(path={path}, elbow={elbow}, a={a}, b={b})");
        }

        Vector3 c = elbow.transform.TransformPoint(ElbowCorner);
        Vector3 u = (a - c).normalized, w = (b - c).normalized;
        const float r = BendRadius;
        Vector3 t1 = c + u * r, t2 = c + w * r, o = c + (u + w) * r;
        path.Add(a);
        path.Add(t1);
        Vector3 d0 = t1 - o, d1 = t2 - o;
        for (int k = 1; k < BendPoints; k++)
        {
            path.Add(o + Vector3.Slerp(d0, d1, k / BendSteps));
        }

        path.Add(t2);
        path.Add(b);
    }

    private static Path Reverse(Path p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.Reverse", LogSeconds, $"Timed.Reverse(p={p})");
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
                ModLog.Every("Timed.Reverse:574", LogSeconds, $"Timed.Reverse: returns {reverse} (line 574)");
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
            ModLog.Every("Timed.At", LogSeconds, $"Timed.At(p={p}, s={s})");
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
                ModLog.Every("Timed.At:604", LogSeconds, $"Timed.At: returns {lerp} (line 604)");
            }

            return lerp;
        }
    }

    /// Appends a tube for path distance [s0, s1] (clipped to the path).
    private static void AddTube(Path p, float s0, float s1, float radius)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.AddTube", LogSeconds, $"Timed.AddTube(p={p}, s0={s0}, s1={s1}, radius={radius})");
        }

        if (p == null || p.Pts.Count < 2)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.AddTube:313", LogSeconds,
                    $"Timed.AddTube: returns (line 624) - inputs (p={p}, s0={s0}, s1={s1}, radius={radius})");
            }

            return;
        }

        s0 = Mathf.Max(s0, 0f);
        s1 = Mathf.Min(s1, p.Length);
        if (s1 - s0 < MinSlugLength)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Timed.AddTube:315", LogSeconds,
                    $"Timed.AddTube: returns (line 637) - inputs (p={p}, s0={s0}, s1={s1}, radius={radius})");
            }

            return;
        }

        int rings = Mathf.Max(2, Mathf.CeilToInt((s1 - s0) / Step) + 1);
        int first = Verts.Count;
        (Vector3 TanFirst, Vector3 TanLast, Vector3 CentreFirst, Vector3 CentreLast) ends =
            AddRings(p, s0, s1, radius, rings);
        StitchRings(first, rings);
        CapEnds(first, rings, ends, radius);
    }

    /// The ring vertices along the path (Seg per ring, parallel-transported: no twisting between rings). Returns the
    /// tangents and centres of the first and the last ring (for the end caps).
    private static (Vector3 TanFirst, Vector3 TanLast, Vector3 CentreFirst, Vector3 CentreLast) AddRings(Path p,
        float s0, float s1, float radius, int rings)
    {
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
            if (tan.sqrMagnitude < MinTangentSquare)
            {
                tan = Vector3.forward;
            }

            if (i == 0)
            {
                n = Vector3.Cross(tan, Mathf.Abs(tan.y) > NearlyVertical ? Vector3.right : Vector3.up).normalized;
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.AddRings", LogSeconds,
                $"Timed.AddRings: returns {rings} ring(s) (s0={s0}, s1={s1}, radius={radius}, first={centreFirst}, " +
                $"last={centreLast})");
        }

        return (tanFirst, tanLast, centreFirst, centreLast);
    }

    /// Triangles between neighbouring rings.
    private static void StitchRings(int first, int rings)
    {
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.StitchRings", LogSeconds, $"Timed.StitchRings: first={first}, rings={rings}");
        }
    }

    /// Rounded-ish ends: one apex vertex in front of the head ring and behind the tail ring.
    private static void CapEnds(int first, int rings,
        (Vector3 TanFirst, Vector3 TanLast, Vector3 CentreFirst, Vector3 CentreLast) ends, float radius)
    {
        int apexHead = Verts.Count;
        Verts.Add(ends.CentreLast + ends.TanLast * radius * CapRound);
        int apexTail = Verts.Count;
        Verts.Add(ends.CentreFirst - ends.TanFirst * radius * CapRound);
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.CapEnds", LogSeconds,
                $"Timed.CapEnds: first={first}, rings={rings}, apexHead={apexHead}, apexTail={apexTail}");
        }
    }

    internal static void Tick()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.Tick", LogSeconds, $"Timed.Tick: {Pending.Count} pending pour(s)");
        }

        if (Pending.Count > 0)
        {
            RunDue(); // before the meshes: the pour starts in the frame the head reaches the nozzle
        }

        float speed = ModSettings.LiquidFlowSpeed.Value, len = ModSettings.TarSlugLength.Value;
        for (int i = Slugs.Count - 1; i >= 0; i--)
        {
            Slug s = Slugs[i];
            float head = (Time.time - s.T0) * speed;
            if (!BuildSlug(s, head - len, head))
            {
                Remove(i);
            }
        }
    }

    /// Expected outcome: the slug's mesh holds the tube(s) of its two path halves between tail and head (empty when
    /// nothing of it is inside the paths). `la` = length of the first half.
    private static void RebuildMesh(Slug s, float la, float tail, float head, float radius)
    {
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
        if (Verts.Count > 0)
        {
            s.Mesh.SetVertices(Verts);
            s.Mesh.SetTriangles(Tris, 0);
            s.Mesh.RecalculateNormals();
            s.Mesh.RecalculateBounds();
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.RebuildMesh", LogSeconds,
                $"Timed.RebuildMesh: {Verts.Count} vertices (tail={tail}, head={head}, la={la})");
        }
    }

    /// Rebuilds the mesh of one slug between its tail and head. false once the whole slug has passed the nozzle.
    private static bool BuildSlug(Slug s, float tail, float head)
    {
        const float radius = 0.042f; // bore radius is 0.048
        float la = s.A != null ? s.A.Length : 0f, lb = s.B != null ? s.B.Length : 0f;
        float total = la + (s.A != null && s.B != null ? PumpGap : 0f) + lb;
        bool alive = tail < total;
        if (alive)
        {
            RebuildMesh(s, la, tail, head, radius);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Timed.BuildSlug", LogSeconds,
                $"Timed.BuildSlug: returns {alive} (tail={tail}, head={head}, total={total})");
        }

        return alive;
    }
}
