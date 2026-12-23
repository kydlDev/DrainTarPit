// PumpStreamGround.cs - where the pour stream comes down (split out of PumpFxStream, Sonar S1200)

using System;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Effects;

/// Height of the ground and of the liquid surface under the nozzle of the pump.
internal static class PumpStreamGround
{
    private const float HeightTolerance = 0.01f;
    private const float MinLiquidDepth = 0.02f;
    private const float MinHitDistance = 0.05f;
    private const float RayLift = 0.1f;
    private const float MinGroundNormalY = 0.3f;
    private const float MaxSurfaceAbove = 0.5f;
    private const float NoGroundDrop = 0.6f;
    private const float GroundReach = 12f;
    private const double LogSeconds = 2d;

    // Height of the ground under the nozzle. The ray skips our own hoses / pump (the nozzle sits right above its own
    // collider, which made the puddle float at pipe height) and the player; terrain is the fallback. Bug #7:
    // TarPool.Landing already used RaycastNonAlloc; this was the last RaycastAll in the stroke path (a new array on
    // every call, up to 4 per stroke: garbage while pumping continuously). One shared buffer (main thread only). 64
    // hits is far more than a 12 m ray down through a base meets; if it is ever full the debug log says so.
    private static readonly RaycastHit[] GroundHits = new RaycastHit[64];

    /// A hit counts as ground unless it is too close, our own piece or a character, or a wall / underside.
    private static bool IsGround(RaycastHit h)
    {
        bool shapeOk = h.collider != null && h.distance >= MinHitDistance && h.normal.y >= MinGroundNormalY;
        bool ground = shapeOk && h.collider.GetComponentInParent<DtpPiece>() == null &&
                      h.collider.GetComponentInParent<Character>() == null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpFxStream.IsGround", LogSeconds,
                $"PumpFxStream.IsGround: returns {ground} (distance={h.distance}, normalY={h.normal.y})");
        }

        return ground;
    }

    internal static float GroundBelow(Vector3 pos)
    {
        float best = float.MaxValue;
        bool found = false;
        int n = 0;
        try
        {
            n = Physics.RaycastNonAlloc(pos + Vector3.up * RayLift, Vector3.down, GroundHits, GroundReach, ~0,
                QueryTriggerInteraction.Ignore);
            if (n >= GroundHits.Length && RuleLog.IsOn())
            {
                ModLog.Warn("GroundBelow: " + n + " hits fill the buffer at " + pos.ToString("0.0") +
                            ", lower hits may be missed");
            }

            for (int i = 0; i < n; i++)
            {
                RaycastHit h = GroundHits[i];
                if (IsGround(h) && h.distance < best)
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
        return pos.y - NoGroundDrop;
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
            hit = PoolSurface(p, hit, ref what);
            hit = SeaSurface(p, hit, ref what);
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

        ModLog.Verbose("Pour stream: hits the " + what + " at y " + hit.ToString("0.00") + AboveGround(hit, groundY));
        return hit;
    }

    /// The surface of a pump pool or vanilla tar pit (any liquid) when it is higher than `hit` and not above the
    /// nozzle.
    private static float PoolSurface(Vector3 p, float hit, ref string what)
    {
        LiquidVolume vol;
        float depth, surface;
        float result = hit;
        if (TarPits.TrySample(p, out vol, out depth, out surface, LiquidType.All) && depth > MinLiquidDepth &&
            surface > hit && surface < p.y + MaxSurfaceAbove)
        {
            result = surface;
            what = "surface of " + vol.name + " (" + depth.ToString("0.00") + " m deep)";
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpStreamGround.PoolSurface", LogSeconds,
                $"PumpStreamGround.PoolSurface: returns {result} (hit={hit}, surface={surface}, depth={depth})");
        }

        return result;
    }

    /// The sea / lake surface when it is higher than `hit` and not above the nozzle.
    private static float SeaSurface(Vector3 p, float hit, ref string what)
    {
        float depth, sea;
        float result = hit;
        if (Liquids.WaterDepthAt(p, out depth, out sea) && sea > hit && sea < p.y + MaxSurfaceAbove)
        {
            result = sea;
            what = "sea / lake surface";
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpStreamGround.SeaSurface", LogSeconds,
                $"PumpStreamGround.SeaSurface: returns {result} (hit={hit}, sea={sea}, depth={depth})");
        }

        return result;
    }

    private static string AboveGround(float hit, float groundY)
    {
        string text = hit > groundY + HeightTolerance
            ? " (" + (hit - groundY).ToString("0.00") + " m above the ground)"
            : "";
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpStreamGround.AboveGround", LogSeconds,
                $"PumpStreamGround.AboveGround: returns '{text}' (hit={hit}, groundY={groundY})");
        }

        return text;
    }
}
