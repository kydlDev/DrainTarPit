// PumpFxStream.cs - / The particle effects of the pump (PumpFx): the spurt out of the nozzle with its ...

using System;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Effects;

/// The particle effects of the pump (PumpFx): the spurt out of the nozzle with its splashes and puddle, and the
/// droplets at the pump.
internal static partial class PumpFxStream
{
    private const float Number0p853 = 0.85f;
    private const float Number23 = 2f;

    private const float Number0p8 = 0.8f;
    private const float Number0p852 = 0.85f;
    private const float Number70 = 70f;
    private const float Number330 = 330f;
    private const float Number1p06 = 1.06f;
    private const float Number33 = 3f;

    private const float Number0p04 = 0.04f;
    private const float Number28 = 28f;
    private const int Number64 = 64;
    private const float Number1p4 = 1.4f;
    private const float Number2p4 = 2.4f;
    private const float Number0p5 = 0.5f;
    private const double Number2 = 2d;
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


    internal static readonly Color TarDark = new(0.04f, 0.03f, 0.02f, 1f), TarLight = new(0.2f, 0.14f, 0.07f, 1f);

    internal static readonly Color WaterDark = new(0.30f, 0.52f, 0.68f, 0.9f),
        WaterLight = new(0.78f, 0.92f, 1f, 0.95f);

    internal static readonly Color TarPuddle = new(0.05f, 0.04f, 0.03f, 0.75f),
        WaterPuddle = new(0.32f, 0.55f, 0.7f, 0.55f);


    // A pressurised spurt (stretched droplets shot out of the nozzle along its axis, then falling in an arc), the
    // splashes where it hits the ground and a puddle that spreads and fades. One spurt per press: it starts hard, fades
    // out within NozzleFlowSeconds and the landing point is worked out from the exit speed, so the splashes / puddle
    // appear where the stream really comes down.
    /// `landing`: where and how long after the start the first droplets come down (the water splash sound plays there,
    /// then). `style` (T-60): the water colour of this pump's pool (PoolHooks.ColourFor); null = the pool under the
    /// nozzle, else the fixed blue.
    private const float MinNozzleSpeed = 0.5f, MinSpurtSeconds = 0.1f, SpurtBase = 0.75f, SpurtSpread = 0.5f;

    /// Everything one nozzle spurt is built from (set step by step by Stream).
    private sealed class Plan
    {
        internal Vector3 Pos, Dir, Land;
        internal float Frac, Amount, Speed, Dur, Fall, GroundY;
        internal Color DarkTint, LightTint, PuddleTint;
        internal Material Droplet;
    }

    private static void SetColours(Plan plan, PumpLiquid liquid, WaterColour? style)
    {
        bool water = liquid == PumpLiquid.Water;
        Color dark = water ? WaterDark : TarDark,
            light = water ? WaterLight : TarLight,
            puddle = water ? WaterPuddle : TarPuddle;
        if (water)
        {
            StyleColours(style ?? PoolHooks.ColourFor(null, null, plan.Pos), ref dark, ref light, ref puddle);
        }

        plan.DarkTint = dark;
        plan.LightTint = light;
        plan.PuddleTint = puddle;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.SetColours", Number2,
                $"PumpFxStream.SetColours: water={water}, dark={dark}, light={light}, puddle={puddle}");
        }
    }

    private static AnimationCurve BurstCurve()
    {
        var burst = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.12f, 1f), new Keyframe(0.55f, 0.55f),
            new Keyframe(1f, 0f));
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.BurstCurve", Number2, $"PumpFxStream.BurstCurve: returns {burst.length} keys");
        }

        return burst;
    }

    /// Where the stream comes down: the ground at the landing point can be higher / lower than under the nozzle, so
    /// it is refined a few times. Fills plan.GroundY, plan.Fall and plan.Land.
    private static void FindLanding(Plan plan)
    {
        Vector3 pos = plan.Pos, v = plan.Dir * plan.Speed;
        const float g = 9.81f;
        // where does it come down? the ground at the landing point can be higher / lower than under the nozzle, so
        // refine a few times
        float groundY = PumpStreamGround.HitHeight(pos, PumpStreamGround.GroundBelow(pos)), fall = 0.15f;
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
            groundY = PumpStreamGround.HitHeight(probe, PumpStreamGround.GroundBelow(probe));
        }

        plan.GroundY = groundY;
        plan.Fall = fall;
        plan.Land = land;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.FindLanding", Number2,
                $"PumpFxStream.FindLanding: land={land}, groundY={groundY}, fall={fall}, speed={plan.Speed}");
        }
    }

    private static void SpawnSpurt(Plan plan)
    {
        Vector3 pos = plan.Pos, dir = plan.Dir;
        float frac = plan.Frac, amount = plan.Amount, speed = plan.Speed, dur = plan.Dur, fall = plan.Fall;
        Color dark = plan.DarkTint, light = plan.LightTint;
        Material mat = plan.Droplet;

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
        AnimationCurve burst = BurstCurve();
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.SpawnSpurt", Number2,
                $"PumpFxStream.SpawnSpurt: pos={pos}, dir={dir}, dur={plan.Dur}, fall={plan.Fall}");
        }
    }

    private static void SpawnSplash(Plan plan)
    {
        Vector3 land = plan.Land;
        float frac = plan.Frac, amount = plan.Amount, dur = plan.Dur, fall = plan.Fall, groundY = plan.GroundY;
        Color dark = plan.DarkTint, light = plan.LightTint;
        Material mat = plan.Droplet;

        AnimationCurve burst = BurstCurve();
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

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.SpawnSplash", Number2,
                $"PumpFxStream.SpawnSplash: land={plan.Land}, groundY={plan.GroundY}, dur={plan.Dur}");
        }
    }

    private static void SpawnPuddle(Plan plan)
    {
        Vector3 land = plan.Land;
        float frac = plan.Frac, dur = plan.Dur, fall = plan.Fall, groundY = plan.GroundY;
        Color puddle = plan.PuddleTint;
        Material mat = plan.Droplet;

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

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.SpawnPuddle", Number2,
                $"PumpFxStream.SpawnPuddle: land={plan.Land}, groundY={plan.GroundY}, puddle={plan.PuddleTint}");
        }
    }

    internal static void Stream(Vector3 pos, Vector3 dir, float frac, float amount, PumpLiquid liquid,
        out StreamLanding landing, WaterColour? style = null)
    {
        landing = new StreamLanding(pos, 0f);
        var plan = new Plan { Pos = pos, Frac = frac, Amount = amount };
        SetColours(plan, liquid, style);
        plan.Droplet = PumpDropletMaterial.Get();
        if (plan.Droplet == null)
        {
            ModLog.Verbose($"Pour stream: no particle material, nothing shown (material={plan.Droplet != null})");
            return;
        }

        if (dir.sqrMagnitude < Number0p01)
        {
            dir = Vector3.down;
        }

        dir.Normalize();
        plan.Dir = dir;
        plan.Speed = Mathf.Max(MinNozzleSpeed, ModSettings.NozzlePressure.Value);
        FindLanding(plan);
        landing = new StreamLanding(new Vector3(plan.Land.x, plan.GroundY, plan.Land.z), plan.Fall);
        plan.Dur = Mathf.Max(MinSpurtSeconds,
            ModSettings.NozzleFlowSeconds.Value * (SpurtBase + SpurtSpread * frac)); // how long this press keeps spurting
        SpawnSpurt(plan);
        SpawnSplash(plan);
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

        SpawnPuddle(plan);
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

}
