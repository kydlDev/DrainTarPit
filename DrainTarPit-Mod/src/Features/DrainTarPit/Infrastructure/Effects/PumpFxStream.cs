// PumpFxStream.cs - / The particle effects of the pump (PumpFx): the spurt out of the nozzle with its ...

using System;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Effects;

/// The particle effects of the pump (PumpFx): the spurt out of the nozzle with its splashes and puddle, and the
/// droplets at the pump.
[SuppressMessage("Major Code Smell", "S1200:Classes should not be coupled to too many other classes",
    Justification = "Composition root of the feature; splitting would only move the same dependencies")]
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
internal static class PumpFxStream
{
    private const float Number0p853 = 0.85f;
    private const float Number23 = 2f;

    private const float Number0p8 = 0.8f;
    private const float Number0p852 = 0.85f;
    private const float Number70 = 70f;
    private const float Number330 = 330f;
    private const float Number1p06 = 1.06f;
    private const float Number33 = 3f;
    private const float Number0p12 = 0.1f;

    private const float Number0p04 = 0.04f;
    private const float Number28 = 28f;
    private const int Number64 = 64;
    private const float Number1p4 = 1.4f;
    private const float Number2p4 = 2.4f;
    private const float Number0p5 = 0.5f;
    private const double Number2 = 2d;
    private const float Number3 = 3f;
    private const int Number16 = 16;
    private const float Number0p45 = 0.45f;
    private const float Number0p85 = 0.85f;
    private const float Number0p1 = 0.1f;
    private const int Number8 = 8;
    private const float Number22 = 2f;
    private const float Number1p6 = 1.6f;
    private const float Number0p025 = 0.025f;
    private const float Number0p08 = 0.08f;
    private const float Number40 = 40f;
    private const float Number160 = 160f;
    private const int Number300 = 300;
    private const float Number0p03 = 0.03f;
    private const float Number1p3 = 1.3f;
    private const float Number0p02 = 0.02f;
    private const float Number3p5 = 3.5f;
    private const float Number190 = 190f;
    private const int Number600 = 600;
    private const float Number0p94 = 0.94f;
    private const float Number0p05 = 0.05f;
    private const int Number32 = 3;
    private const float Number0p01 = 0.01f;
    private const float Number0p6 = 0.6f;
    private const float Number0p3 = 0.3f;
    private const float Number12 = 12f;

    private static Material _mat;

    internal static readonly Color TarDark = new(0.04f, 0.03f, 0.02f, 1f), TarLight = new(0.2f, 0.14f, 0.07f, 1f);

    internal static readonly Color WaterDark = new(0.30f, 0.52f, 0.68f, 0.9f),
        WaterLight = new(0.78f, 0.92f, 1f, 0.95f);

    internal static readonly Color TarPuddle = new(0.05f, 0.04f, 0.03f, 0.75f),
        WaterPuddle = new(0.32f, 0.55f, 0.7f, 0.55f);

    // Height of the ground under the nozzle. The ray skips our own hoses / pump (the nozzle sits right above its own
    // collider, which made the puddle float at pipe height) and the player; terrain is the fallback. Bug #7:
    // TarPool.Landing already used RaycastNonAlloc; this was the last RaycastAll in the stroke path (a new array on
    // every call, up to 4 per stroke: garbage while pumping continuously). One shared buffer (main thread only). 64
    // hits is far more than a 12 m ray down through a base meets; if it is ever full the debug log says so.
    private static readonly RaycastHit[] GroundHits = new RaycastHit[64];

    internal static float GroundBelow(Vector3 pos)
    {
        float best = float.MaxValue;
        bool found = false;
        int n = 0;
        try
        {
            n = Physics.RaycastNonAlloc(pos + Vector3.up * Number0p12, Vector3.down, GroundHits, Number12, ~0,
                QueryTriggerInteraction.Ignore);
            if (n >= GroundHits.Length && RuleLog.IsOn())
            {
                ModLog.Warn("GroundBelow: " + n + " hits fill the buffer at " + pos.ToString("0.0") +
                            ", lower hits may be missed");
            }

            for (int i = 0; i < n; i++)
            {
                RaycastHit h = GroundHits[i];
                if (h.collider == null || h.distance < Number0p05)
                {
                    continue;
                }

                if (h.collider.GetComponentInParent<DtpPiece>() != null ||
                    h.collider.GetComponentInParent<Character>() != null)
                {
                    continue;
                }

                if (h.normal.y < Number0p3)
                {
                    continue; // walls / undersides are not ground
                }

                if (h.distance < best)
                {
                    best = h.distance;
                    found = true;
                }
            }
        }
        catch (Exception e)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn("GroundBelow: ray failed at " + pos.ToString("0.0") + ": " + e.Message +
                            " (terrain height used)");
            }

            found = false;
        }

        if (found)
        {
            float groundY = pos.y + 0.1f - best;
            ModLog.Verbose(
                $"PumpFxStream.GroundBelow: returns {groundY} (line 50) - ray hit the ground {best} m below {pos.y}");
            return groundY;
        }

        if (ZoneSystem.instance != null)
        {
            float terrain = ZoneSystem.instance.GetGroundHeight(pos);
            ModLog.Verbose("GroundBelow: no ground among " + n + " hits under " + pos.ToString("0.0") +
                           ", terrain height " + terrain.ToString("0.00") + " used");
            return terrain;
        }

        ModLog.Verbose("GroundBelow: no ground and no ZoneSystem at " + pos.ToString("0.0") + ", 0.6 m below used");
        return pos.y - Number0p6;
    }

    // T-40 (user: "water splash is too late, by like 0.3 sec"): the stream was followed down to the GROUND under the
    // nozzle, which in a filled pool is the pool floor; the liquid surface it really hits first is higher, so the
    // splash (sound and particles) came too late and too low. Now the stream stops at whatever is higher: the ground,
    // the surface of a pool (pump pool or vanilla tar pit, any liquid) or the sea / a lake.
    internal static float HitHeight(Vector3 p, float groundY)
    {
        float hit = groundY;
        string what = "ground";
        try
        {
            LiquidVolume vol;
            float depth, surface;
            if (TarPits.TrySample(p, out vol, out depth, out surface, LiquidType.All) && depth > Number0p02 &&
                surface > hit && surface < p.y + Number0p5)
            {
                hit = surface;
                what = "surface of " + vol.name + " (" + depth.ToString("0.00") + " m deep)";
            }

            float sea;
            if (Liquids.WaterDepthAt(p, out depth, out sea) && sea > hit && sea < p.y + Number0p5)
            {
                hit = sea;
                what = "sea / lake surface";
            }
        }
        catch (Exception e) when (e is NullReferenceException || e is MissingReferenceException)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn("HitHeight: a pool was being unloaded (" + e.Message + "), ground used");
            }

            hit = groundY;
            what = "ground";
        }
        catch (Exception e)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn("HitHeight: liquid lookup failed (" + e.Message + "), ground used");
            }

            hit = groundY;
            what = "ground";
        }

        ModLog.Verbose("Pour stream: hits the " + what + " at y " + hit.ToString("0.00") + (hit > groundY + Number0p01
            ? " (" + (hit - groundY).ToString("0.00") + " m above the ground)"
            : ""));
        return hit;
    }

    // A pressurised spurt (stretched droplets shot out of the nozzle along its axis, then falling in an arc), the
    // splashes where it hits the ground and a puddle that spreads and fades. One spurt per press: it starts hard, fades
    // out within NozzleFlowSeconds and the landing point is worked out from the exit speed, so the splashes / puddle
    // appear where the stream really comes down.
    /// `landing`: where and how long after the start the first droplets come down (the water splash sound plays there,
    /// then). `style` (T-60): the water colour of this pump's pool (PoolHooks.ColourFor); null = the pool under the
    /// nozzle, else the fixed blue.
    internal static void Stream(Vector3 pos, Vector3 dir, float frac, float amount, PumpLiquid liquid,
        out StreamLanding landing, WaterColour? style = null)
    {
        landing = new StreamLanding(pos, 0f);
        bool water = liquid == PumpLiquid.Water;
        Color dark = water ? WaterDark : TarDark,
            light = water ? WaterLight : TarLight,
            puddle = water ? WaterPuddle : TarPuddle;
        if (water)
        {
            StyleColours(style ?? PoolHooks.ColourFor(null, null, pos), ref dark, ref light, ref puddle);
        }

        Material mat = Mat();
        if (mat == null)
        {
            ModLog.Verbose($"Pour stream: no particle material, nothing shown (material={mat != null})");
            return;
        }

        if (dir.sqrMagnitude < Number0p01)
        {
            dir = Vector3.down;
        }

        dir.Normalize();
        const float g = 9.81f;
        float speed = Mathf.Max(0.5f, ModSettings.NozzlePressure.Value);
        Vector3 v = dir * speed;

        // where does it come down? the ground at the landing point can be higher / lower than under the nozzle, so
        // refine a few times
        float groundY = HitHeight(pos, GroundBelow(pos)), fall = 0.15f;
        var land = new Vector3(pos.x, groundY, pos.z);
        bool sideways = v.x * v.x + v.z * v.z > 0.04f;
        for (int i = 0; i < Number32; i++)
        {
            float h = Mathf.Max(0.15f, pos.y - groundY);
            fall = Mathf.Clamp((v.y + Mathf.Sqrt(v.y * v.y + Number23 * g * h)) / g, Number0p1, Number33);
            land = new Vector3(pos.x + v.x * fall, groundY, pos.z + v.z * fall);
            if (!sideways)
            {
                break;
            }

            var probe = new Vector3(land.x, Mathf.Max(pos.y, groundY + 1.5f), land.z);
            groundY = HitHeight(probe, GroundBelow(probe));
        }

        landing = new StreamLanding(new Vector3(land.x, groundY, land.z), fall);
        float dur = Mathf.Max(0.1f,
            ModSettings.NozzleFlowSeconds.Value * (0.75f + 0.5f * frac)); // how long this press keeps spurting

        // 1) the spurt: fast start, then fades out (not a constant flow)
        var go = new GameObject("DTP_pour");
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(dir);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.duration = dur;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = fall + Number0p05;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * Number0p94, speed * Number1p06);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
        main.startColor = new ParticleSystem.MinMaxGradient(dark, light);
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Number600;
        main.stopAction = ParticleSystemStopAction.Destroy;
        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = true;
        var burst = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.12f, 1f), new Keyframe(0.55f, 0.55f),
            new Keyframe(1f, 0f));
        em.rateOverTime = new ParticleSystem.MinMaxCurve((Number190 + Number330 * frac) * amount, burst);
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = Number3p5;
        shape.radius = Number0p03;
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = Number0p02;
        r.lengthScale = Number1p3;
        ps.Play();

        // 2) splashes where it lands, starting when the first droplets arrive
        var go2 = new GameObject("DTP_pourSplash");
        go2.transform.position = new Vector3(land.x, groundY + Number0p03, land.z);
        go2.transform.rotation = Quaternion.LookRotation(Vector3.up);
        ParticleSystem ps2 = go2.AddComponent<ParticleSystem>();
        ps2.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule m2 = ps2.main;
        m2.duration = dur;
        m2.startDelay = fall;
        m2.loop = false;
        m2.playOnAwake = false;
        m2.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
        m2.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.9f);
        m2.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
        m2.startColor = new ParticleSystem.MinMaxGradient(dark, light);
        m2.gravityModifier = Number1p6;
        m2.simulationSpace = ParticleSystemSimulationSpace.World;
        m2.maxParticles = Number300;
        m2.stopAction = ParticleSystemStopAction.Destroy;
        ParticleSystem.EmissionModule e2 = ps2.emission;
        e2.enabled = true;
        e2.rateOverTime = new ParticleSystem.MinMaxCurve((Number70 + Number160 * frac) * amount, burst);
        ParticleSystem.ShapeModule s2 = ps2.shape;
        s2.enabled = true;
        s2.shapeType = ParticleSystemShapeType.Cone;
        s2.angle = Number40;
        s2.radius = Number0p08;
        ParticleSystemRenderer r2 = go2.GetComponent<ParticleSystemRenderer>();
        r2.sharedMaterial = mat;
        r2.renderMode = ParticleSystemRenderMode.Billboard;
        ps2.Play();

        if (!ModSettings.NozzlePuddle.Value)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxStream.Stream:154", Number2,
                    $"PumpFxStream.Stream: returns (line 154) - inputs (pos={pos}, dir={dir}, frac={frac}, " +
                    $"amount={amount}, liquid={liquid}, style={style})");
            }

            return;
        }

        // 3) puddle: a flat disc on the ground that grows quickly, stays a moment and fades out
        var go3 = new GameObject("DTP_puddle");
        go3.transform.position = new Vector3(land.x, groundY + Number0p025, land.z);
        go3.transform.rotation = Quaternion.LookRotation(Vector3.up);
        ParticleSystem ps3 = go3.AddComponent<ParticleSystem>();
        ps3.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule m3 = ps3.main;
        float size = 0.22f + 0.2f * frac;
        m3.duration = dur;
        m3.startDelay = fall;
        m3.loop = false;
        m3.playOnAwake = false;
        m3.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
        m3.startSpeed = 0f;
        m3.startSize = new ParticleSystem.MinMaxCurve(size, size * Number1p6);
        m3.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * Number22);
        m3.startColor = puddle;
        m3.gravityModifier = 0f;
        m3.simulationSpace = ParticleSystemSimulationSpace.World;
        m3.maxParticles = Number8;
        m3.stopAction = ParticleSystemStopAction.Destroy;
        ParticleSystem.EmissionModule e3 = ps3.emission;
        e3.enabled = true;
        e3.rateOverTime = 0f;
        e3.SetBursts(new[] { new ParticleSystem.Burst(0f, 1, 2) });
        ParticleSystem.ShapeModule s3 = ps3.shape;
        s3.enabled = true;
        s3.shapeType = ParticleSystemShapeType.Circle;
        s3.radius = Number0p1;
        ParticleSystem.SizeOverLifetimeModule sz = ps3.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.15f, 0.9f), new Keyframe(1f, 1.2f)));
        ParticleSystem.ColorOverLifetimeModule col3 = ps3.colorOverLifetime;
        col3.enabled = true;
        var gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(1f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            });
        col3.color = gr;
        ParticleSystemRenderer r3 = go3.GetComponent<ParticleSystemRenderer>();
        r3.sharedMaterial = mat;
        r3.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        ps3.Play();
    }

    // T-054 (user: the stream out of the nozzle stayed blue while the hose water and the Ashlands pool were red): with
    // a pool water style in use the spurt / splash / puddle colours come from it (WaterTint, same as the hose water);
    // the Game style keeps the blue above.
    private static void StyleColours(WaterColour style, ref Color dark, ref Color light, ref Color puddle)
    {
        Color body, glow;
        body = style.Body;
        glow = style.Glow;
        string from = style.Key;
        if (from == "Game")
        {
            ModLog.Verbose($"Pour stream: Game water style, blue droplets (style={from})");
            return;
        }

        Color lit = body + glow; // unlit particles: the glow is added to the colour itself
        dark = new Color(lit.r * Number0p85, lit.g * Number0p852, lit.b * Number0p853, WaterDark.a);
        light = Color.Lerp(lit, Color.white, Number0p45);
        light.a = WaterLight.a;
        puddle = new Color(lit.r, lit.g, lit.b, WaterPuddle.a);
        ModLog.Verbose("Pour stream: " + from + " water style colours: droplets " + dark + " - " + light + ", puddle " +
                       puddle);
    }

    // --- droplets ---------------------------------------------------------------------------------------------------
    internal static Material Mat()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.Mat", Number2, $"PumpFxStream.Mat: cached material={_mat != null}");
        }

        if (_mat != null)
        {
            Material matResult = _mat;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxStream.Mat:202", Number2, $"PumpFxStream.Mat: returns {matResult} (line 202)");
            }

            return matResult;
        }

        Shader sh = null;
        foreach (string n in new[]
                 {
                     "Sprites/Default", "UI/Default", "Legacy Shaders/Particles/Alpha Blended",
                     "Particles/Standard Unlit"
                 })
        {
            sh = Shader.Find(n);
            if (sh != null)
            {
                break;
            }
        }

        if (sh == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxStream.Mat:206", Number2,
                    $"PumpFxStream.Mat: returns null (line 206) - when sh == null: sh={sh}");
            }

            return null;
        }

        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < Number16; y++)
        {
            for (int x = 0; x < Number16; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8f, 8f)) / 8f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * Number3)));
            }
        }

        tex.Apply();
        _mat = new Material(sh) { name = "DTP_Droplet", mainTexture = tex };
        {
            Material matValue = _mat;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxStream.Mat:216", Number2, $"PumpFxStream.Mat: returns {matValue} (line 216)");
            }

            return matValue;
        }
    }

    internal static void Droplets(Vector3 pos, Vector3 up, int count, float power)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.Droplets", Number2,
                $"PumpFxStream.Droplets(pos={pos}, up={up}, count={count}, power={power})");
        }

        Material mat = Mat();
        if (mat == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxStream.Droplets:222", Number2,
                    $"PumpFxStream.Droplets: returns (line 222) - inputs (pos={pos}, up={up}, count={count}, " +
                    $"power={power})");
            }

            return;
        }

        var go = new GameObject("DTP_fx");
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(up);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = Number0p5;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(Number0p8 * power, Number2p4 * power);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
        main.startColor =
            new ParticleSystem.MinMaxGradient(new Color(0.05f, 0.04f, 0.03f, 1f), new Color(0.2f, 0.14f, 0.07f, 1f));
        main.gravityModifier = Number1p4;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Number64;
        main.stopAction = ParticleSystemStopAction.Destroy;

        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = Number28;
        shape.radius = Number0p04;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        ps.Play();
    }
}
