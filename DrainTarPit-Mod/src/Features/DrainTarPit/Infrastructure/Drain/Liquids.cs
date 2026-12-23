// Liquids.cs - Finds out what a strainer tip is sitting in. Tar - a vanilla tar LiquidVolume with at ...

using System;
using System.Reflection;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Drain;

/// What a pump system moves. A strainer is locked to ONE of these when it is built (DtpPiece.Liquid); the whole pipe
/// system then only ever pumps that.
public enum PumpLiquid
{
    None = 0,
    Tar = 1,
    Water = 2
}

/// <summary>
///     Finds out what a strainer tip is sitting in. Tar - a vanilla tar LiquidVolume with at least [Drain] MinTarDepth
///     of tar under / around the tip (TarPits). Water - a water pool (a LiquidVolume of type Water that this mod
///     filled, TarPool) with at least [Drain] MinTarDepth of water under / around the tip, or the world's water:
///     Valheim has one global water plane (ZoneSystem.m_waterLevel, 30 m) over the terrain, so there is nothing to
///     lower. The water at a point is `waterLevel - terrain height`; a tip counts as 'in water' when that is at least
///     [Drain] MinWaterDepth and the tip hangs at most [Drain] StrainerReach above the surface. The sea never runs dry;
///     a pool does (it is a finite volume). Tar is checked first (a pit is never below the water plane, but a tip
///     inside tar must never be taken for water).
/// </summary>
internal static class Liquids
{
    private const double LogSeconds = 2d;

    private const float DefaultWaterLevel = 30f;
    private static readonly FieldInfo FWaterLevel = AccessTools.Field(typeof(ZoneSystem), "m_waterLevel");

    internal static float WaterLevel()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Liquids.WaterLevel", LogSeconds,
                $"Liquids.WaterLevel: zone system={ZoneSystem.instance != null}");
        }

        if (ZoneSystem.instance != null && FWaterLevel != null)
        {
            try
            {
                {
                    float waterLevelResult = (float)FWaterLevel.GetValue(ZoneSystem.instance);
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Liquids.WaterLevel:30", LogSeconds,
                            $"Liquids.WaterLevel: returns {waterLevelResult} (line 30)");
                    }

                    return waterLevelResult;
                }
            }
            catch (Exception ex)
            {
                ModLog.Verbose(
                    $"Liquids.WaterLevel: {ex.GetType().FullName}: {ex.Message} while reading the water level - " +
                    $"using the default {DefaultWaterLevel}");
            }
        }

        {
            const float waterLevelValue = DefaultWaterLevel;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Liquids.WaterLevel:32", LogSeconds,
                    $"Liquids.WaterLevel: returns {waterLevelValue} (line 32)");
            }

            return waterLevelValue;
        }
    }

    /// true when there is at least MinWaterDepth of water over the terrain at the x/z of p. depth = water depth there,
    /// surfaceY = water surface height.
    internal static bool WaterDepthAt(Vector3 p, out float depth, out float surfaceY)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Liquids.WaterDepthAt", LogSeconds, $"Liquids.WaterDepthAt(p={p})");
        }

        surfaceY = WaterLevel();
        depth = 0f;
        if (ZoneSystem.instance == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Liquids.WaterDepthAt:40", LogSeconds,
                    $"Liquids.WaterDepthAt: returns false (line 40) - inputs (p={p})");
            }

            return false;
        }

        float ground = ZoneSystem.instance.GetGroundHeight(p);
        depth = surfaceY - ground;
        {
            bool waterDepthAt = depth >= ModSettings.MinWaterDepth.Value;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Liquids.WaterDepthAt:43", LogSeconds,
                    $"Liquids.WaterDepthAt: returns {waterDepthAt} (line 43)");
            }

            return waterDepthAt;
        }
    }

    /// Expected outcome: true when the tip is within reach of a pit of this liquid that is deep enough to pump and the
    /// tip is not higher than the strainer reach above its surface.
    private static bool TipIn(Vector3 tip, LiquidType type)
    {
        LiquidVolume pit;
        float depth, surface;
        Vector3 at;
        bool found = TarPits.TrySampleNear(tip, ModSettings.StrainerSearchRadius.Value, out pit, out depth,
            out surface, out at, type);
        bool inside = found && depth >= ModSettings.MinTarDepth.Value &&
                      tip.y <= surface + ModSettings.StrainerReach.Value;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Liquids.TipIn", LogSeconds, $"Liquids.TipIn: returns {inside} (type={type}, depth={depth})");
        }

        return inside;
    }

    /// Expected outcome: true when water pumping is allowed and the tip is in a water pool of this mod or under the
    /// world's water plane (within the strainer reach of its surface).
    private static bool WaterAt(Vector3 tip)
    {
        float depth, surface;
        bool water = ModSettings.AllowWater.Value && (TipIn(tip, LiquidType.Water) ||
                                                      (WaterDepthAt(tip, out depth, out surface) &&
                                                       tip.y <= surface + ModSettings.StrainerReach.Value));
        if (RuleLog.IsOn())
        {
            ModLog.Every("Liquids.WaterAt", LogSeconds, $"Liquids.WaterAt: returns {water} (tip={tip})");
        }

        return water;
    }

    /// What a strainer tip at `tip` is in right now: Tar, Water or None.
    internal static PumpLiquid Detect(Vector3 tip)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Liquids.Detect", LogSeconds, $"Liquids.Detect(tip={tip})");
        }

        if (TipIn(tip, LiquidType.Tar))
        {
            const PumpLiquid detect = PumpLiquid.Tar;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Liquids.Detect:53", LogSeconds, $"Liquids.Detect: returns {detect} (line 53)");
            }

            return detect;
        }

        if (WaterAt(tip))
        {
            const PumpLiquid detectResult = PumpLiquid.Water;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Liquids.Detect:56", LogSeconds, $"Liquids.Detect: returns {detectResult} (line 56)");
            }

            return detectResult;
        }

        {
            const PumpLiquid detect2 = PumpLiquid.None;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Liquids.Detect:59", LogSeconds, $"Liquids.Detect: returns {detect2} (line 59)");
            }

            return detect2;
        }
    }

    /// Localized name ("tar" / "water") for status text.
    internal static string Name(PumpLiquid l)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Liquids.Name", LogSeconds, $"Liquids.Name(l={l})");
        }

        {
            string nameResult = Loc.T(l == PumpLiquid.Water ? "dtp_liquid_water" : "dtp_liquid_tar");
            if (RuleLog.IsOn())
            {
                ModLog.Every("Liquids.Name:66", LogSeconds, $"Liquids.Name: returns {nameResult} (line 66)");
            }

            return nameResult;
        }
    }
}
