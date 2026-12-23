// PumpFxStream.cs - / The particle effects of the pump (PumpFx): the spurt out of the nozzle with its ...

using DrainTarPit.Core;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Effects;

/// The particle effects of the pump (PumpFx): the spurt out of the nozzle with its splashes and puddle, and the
/// droplets at the pump.
internal static partial class PumpFxStream
{
    private const float DarkShade = 0.85f;
    private const float FallFactor = 2f;

    private const float DropletSlowest = 0.8f;
    private const float SplashBase = 70f;
    private const float PourPerFlow = 330f;
    private const float PourFastest = 1.06f;
    private const float MaxFall = 3f;

    private const float DropletRadius = 0.04f;
    private const float DropletAngle = 28f;
    private const int MaxDroplets = 64;
    private const float DropletGravity = 1.4f;
    private const float DropletFastest = 2.4f;
    private const float DropletSeconds = 0.5f;
    private const double LogSeconds = 2d;
    private const float LightShade = 0.45f;
    private const float MinFall = 0.1f;
    private const float PuddleRadius = 0.1f;
    private const int MaxPuddles = 8;
    private const float FullTurnPis = 2f;
    private const float PuddleLargest = 1.6f;
    private const float SplashGravity = 1.6f;
    private const float PuddleLift = 0.025f;
    private const float SplashRadius = 0.08f;
    private const float SplashAngle = 40f;
    private const float SplashPerFlow = 160f;
    private const int MaxSplashDrops = 300;
    private const float SplashLift = 0.03f;
    private const float PourRadius = 0.03f;
    private const float PourLength = 1.3f;
    private const float PourStretch = 0.02f;
    private const float PourAngle = 3.5f;
    private const float PourBase = 190f;
    private const int MaxPourDrops = 600;
    private const float PourSlowest = 0.94f;
    private const float FallMargin = 0.05f;
    private const int FallRounds = 3;
    private const float MinDirectionSquare = 0.01f;


    // A pressurised spurt (stretched droplets shot out of the nozzle along its axis, then falling in an arc), the
    // splashes where it hits the ground and a puddle that spreads and fades. One spurt per press: it starts hard, fades
    // out within NozzleFlowSeconds and the landing point is worked out from the exit speed, so the splashes / puddle
    // appear where the stream really comes down.
    /// `landing`: where and how long after the start the first droplets come down (the water splash sound plays there,
    /// then). `style` (T-60): the water colour of this pump's pool (PoolHooks.ColourFor); null = the pool under the
    /// nozzle, else the fixed blue.
    private const float MinNozzleSpeed = 0.5f, MinSpurtSeconds = 0.1f, SpurtBase = 0.75f, SpurtSpread = 0.5f;


    internal static readonly Color TarDark = new(0.04f, 0.03f, 0.02f, 1f), TarLight = new(0.2f, 0.14f, 0.07f, 1f);

    internal static readonly Color WaterDark = new(0.30f, 0.52f, 0.68f, 0.9f),
        WaterLight = new(0.78f, 0.92f, 1f, 0.95f);

    internal static readonly Color TarPuddle = new(0.05f, 0.04f, 0.03f, 0.75f),
        WaterPuddle = new(0.32f, 0.55f, 0.7f, 0.55f);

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
            ModLog.Every("PumpFxStream.SetColours", LogSeconds,
                $"PumpFxStream.SetColours: water={water}, dark={dark}, light={light}, puddle={puddle}");
        }
    }

    private static AnimationCurve BurstCurve()
    {
        var burst = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.12f, 1f), new Keyframe(0.55f, 0.55f),
            new Keyframe(1f, 0f));
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.BurstCurve", LogSeconds, $"PumpFxStream.BurstCurve: returns {burst.length} " +
                                                                $"keys");
        }

        return burst;
    }

    /// Where the stream comes down: the ground at the landing point can be higher / lower than under the nozzle, so it
    /// is refined a few times. Fills plan.GroundY, plan.Fall and plan.Land.
    private static void FindLanding(Plan plan)
    {
        Vector3 pos = plan.Pos, v = plan.Dir * plan.Speed;
        const float g = 9.81f;
        // where does it come down? the ground at the landing point can be higher / lower than under the nozzle, so
        // refine a few times
        float groundY = PumpStreamGround.HitHeight(pos, PumpStreamGround.GroundBelow(pos)), fall = 0.15f;
        var land = new Vector3(pos.x, groundY, pos.z);
        bool sideways = v.x * v.x + v.z * v.z > 0.04f;
        for (int i = 0; i < FallRounds; i++)
        {
            float h = Mathf.Max(0.15f, pos.y - groundY);
            fall = Mathf.Clamp((v.y + Mathf.Sqrt(v.y * v.y + FallFactor * g * h)) / g, MinFall, MaxFall);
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
            ModLog.Every("PumpFxStream.FindLanding", LogSeconds,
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
        main.startLifetime = fall + FallMargin;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * PourSlowest, speed * PourFastest);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
        main.startColor = new ParticleSystem.MinMaxGradient(dark, light);
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = MaxPourDrops;
        main.stopAction = ParticleSystemStopAction.Destroy;
        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = true;
        AnimationCurve burst = BurstCurve();
        em.rateOverTime = new ParticleSystem.MinMaxCurve((PourBase + PourPerFlow * frac) * amount, burst);
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = PourAngle;
        shape.radius = PourRadius;
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = PourStretch;
        r.lengthScale = PourLength;
        ps.Play();

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.SpawnSpurt", LogSeconds,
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
        go2.transform.position = new Vector3(land.x, groundY + SplashLift, land.z);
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
        m2.gravityModifier = SplashGravity;
        m2.simulationSpace = ParticleSystemSimulationSpace.World;
        m2.maxParticles = MaxSplashDrops;
        m2.stopAction = ParticleSystemStopAction.Destroy;
        ParticleSystem.EmissionModule e2 = ps2.emission;
        e2.enabled = true;
        e2.rateOverTime = new ParticleSystem.MinMaxCurve((SplashBase + SplashPerFlow * frac) * amount, burst);
        ParticleSystem.ShapeModule s2 = ps2.shape;
        s2.enabled = true;
        s2.shapeType = ParticleSystemShapeType.Cone;
        s2.angle = SplashAngle;
        s2.radius = SplashRadius;
        ParticleSystemRenderer r2 = go2.GetComponent<ParticleSystemRenderer>();
        r2.sharedMaterial = mat;
        r2.renderMode = ParticleSystemRenderMode.Billboard;
        ps2.Play();

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.SpawnSplash", LogSeconds,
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
        go3.transform.position = new Vector3(land.x, groundY + PuddleLift, land.z);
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
        m3.startSize = new ParticleSystem.MinMaxCurve(size, size * PuddleLargest);
        m3.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * FullTurnPis);
        m3.startColor = puddle;
        m3.gravityModifier = 0f;
        m3.simulationSpace = ParticleSystemSimulationSpace.World;
        m3.maxParticles = MaxPuddles;
        m3.stopAction = ParticleSystemStopAction.Destroy;
        ParticleSystem.EmissionModule e3 = ps3.emission;
        e3.enabled = true;
        e3.rateOverTime = 0f;
        e3.SetBursts(new[] { new ParticleSystem.Burst(0f, 1, 2) });
        ParticleSystem.ShapeModule s3 = ps3.shape;
        s3.enabled = true;
        s3.shapeType = ParticleSystemShapeType.Circle;
        s3.radius = PuddleRadius;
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
            ModLog.Every("PumpFxStream.SpawnPuddle", LogSeconds,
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

        if (dir.sqrMagnitude < MinDirectionSquare)
        {
            dir = Vector3.down;
        }

        dir.Normalize();
        plan.Dir = dir;
        plan.Speed = Mathf.Max(MinNozzleSpeed, ModSettings.NozzlePressure.Value);
        FindLanding(plan);
        landing = new StreamLanding(new Vector3(plan.Land.x, plan.GroundY, plan.Land.z), plan.Fall);
        plan.Dur = Mathf.Max(MinSpurtSeconds,
            ModSettings.NozzleFlowSeconds.Value *
            (SpurtBase + SpurtSpread * frac)); // how long this press keeps spurting
        SpawnSpurt(plan);
        SpawnSplash(plan);
        if (!ModSettings.NozzlePuddle.Value)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpFxStream.Stream:154", LogSeconds,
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
        dark = new Color(lit.r * DarkShade, lit.g * DarkShade, lit.b * DarkShade, WaterDark.a);
        light = Color.Lerp(lit, Color.white, LightShade);
        light.a = WaterLight.a;
        puddle = new Color(lit.r, lit.g, lit.b, WaterPuddle.a);
        ModLog.Verbose("Pour stream: " + from + " water style colours: droplets " + dark + " - " + light + ", puddle " +
                       puddle);
    }

    /// Everything one nozzle spurt is built from (set step by step by Stream).
    private sealed class Plan
    {
        internal Color DarkTint, LightTint, PuddleTint;
        internal Material Droplet;
        internal float Frac, Amount, Speed, Dur, Fall, GroundY;
        internal Vector3 Pos, Dir, Land;
    }
}
