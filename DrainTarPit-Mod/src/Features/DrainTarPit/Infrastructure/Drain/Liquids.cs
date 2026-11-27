using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using DrainTarPit.Core;

namespace DrainTarPit.Drain;

/// What a pump system moves. A strainer is locked to ONE of these when it is built (DtpPiece.Liquid); the whole pipe system then only ever pumps that.
public enum PumpLiquid { None = 0, Tar = 1, Water = 2 }

/// <summary>
/// Finds out what a strainer tip is sitting in.
///   Tar   - a vanilla tar LiquidVolume with at least [Drain] MinTarDepth of tar under / around the tip (TarPits).
///   Water - a water pool (a LiquidVolume of type Water that this mod filled, TarPool) with at least [Drain] MinTarDepth of water under / around the tip, or the
///           world's water: Valheim has one global water plane (ZoneSystem.m_waterLevel, 30 m) over the terrain, so there is nothing to
///           lower. The water at a point is `waterLevel - terrain height`; a tip counts as 'in water' when that is at least [Drain] MinWaterDepth
///           and the tip hangs at most [Drain] StrainerReach above the surface. The sea never runs dry; a pool does (it is a finite volume).
/// Tar is checked first (a pit is never below the water plane, but a tip inside tar must never be taken for water).
/// </summary>
internal static class Liquids
{
    static readonly System.Reflection.FieldInfo FWaterLevel = AccessTools.Field(typeof(ZoneSystem), "m_waterLevel");
    const float DefaultWaterLevel = 30f;

    public static float WaterLevel()
    {
        if (RuleLog.IsOn()) ModLog.Every("Liquids.WaterLevel", 2d, $"Liquids.WaterLevel: zone system={(ZoneSystem.instance != null)}");
        if (ZoneSystem.instance != null && FWaterLevel != null)
        {
            try { { var returnedAt30 = (float)FWaterLevel.GetValue(ZoneSystem.instance); if (RuleLog.IsOn()) ModLog.Every("Liquids.WaterLevel:30", 2d, $"Liquids.WaterLevel: returns {returnedAt30} (line 30)"); return returnedAt30; } } catch (System.Exception ex) { ModLog.Verbose($"Liquids.WaterLevel: {ex.GetType().FullName}: {ex.Message} while reading the water level - using the default {DefaultWaterLevel}"); }
        }
        { var returnedAt32 = DefaultWaterLevel; if (RuleLog.IsOn()) ModLog.Every("Liquids.WaterLevel:32", 2d, $"Liquids.WaterLevel: returns {returnedAt32} (line 32)"); return returnedAt32; }
    }

    /// true when there is at least MinWaterDepth of water over the terrain at the x/z of p. depth = water depth there, surfaceY = water surface height.
    public static bool WaterDepthAt(Vector3 p, out float depth, out float surfaceY)
    {
        if (RuleLog.IsOn()) ModLog.Every("Liquids.WaterDepthAt", 2d, $"Liquids.WaterDepthAt(p={p})");
        surfaceY = WaterLevel(); depth = 0f;
        if (ZoneSystem.instance == null) { if (RuleLog.IsOn()) ModLog.Every("Liquids.WaterDepthAt:40", 2d, $"Liquids.WaterDepthAt: returns false (line 40) - inputs (p={p})"); return false; }
        float ground = ZoneSystem.instance.GetGroundHeight(p);
        depth = surfaceY - ground;
        { var returnedAt43 = depth >= ModSettings.MinWaterDepth.Value; if (RuleLog.IsOn()) ModLog.Every("Liquids.WaterDepthAt:43", 2d, $"Liquids.WaterDepthAt: returns {returnedAt43} (line 43)"); return returnedAt43; }
    }

    /// What a strainer tip at `tip` is in right now: Tar, Water or None.
    public static PumpLiquid Detect(Vector3 tip)
    {
        if (RuleLog.IsOn()) ModLog.Every("Liquids.Detect", 2d, $"Liquids.Detect(tip={tip})");
        LiquidVolume pit; float depth, surface; Vector3 at;
        if (TarPits.TrySampleNear(tip, ModSettings.StrainerSearchRadius.Value, out pit, out depth, out surface, out at)
            && depth >= ModSettings.MinTarDepth.Value && tip.y <= surface + ModSettings.StrainerReach.Value)
            { var returnedAt53 = PumpLiquid.Tar; if (RuleLog.IsOn()) ModLog.Every("Liquids.Detect:53", 2d, $"Liquids.Detect: returns {returnedAt53} (line 53)"); return returnedAt53; }
        if (ModSettings.AllowWater.Value && TarPits.TrySampleNear(tip, ModSettings.StrainerSearchRadius.Value, out pit, out depth, out surface, out at, LiquidType.Water)
            && depth >= ModSettings.MinTarDepth.Value && tip.y <= surface + ModSettings.StrainerReach.Value)
            { var returnedAt56 = PumpLiquid.Water; if (RuleLog.IsOn()) ModLog.Every("Liquids.Detect:56", 2d, $"Liquids.Detect: returns {returnedAt56} (line 56)"); return returnedAt56; }
        if (ModSettings.AllowWater.Value && WaterDepthAt(tip, out depth, out surface) && tip.y <= surface + ModSettings.StrainerReach.Value)
            { var returnedAt58 = PumpLiquid.Water; if (RuleLog.IsOn()) ModLog.Every("Liquids.Detect:58", 2d, $"Liquids.Detect: returns {returnedAt58} (line 58)"); return returnedAt58; }
        { var returnedAt59 = PumpLiquid.None; if (RuleLog.IsOn()) ModLog.Every("Liquids.Detect:59", 2d, $"Liquids.Detect: returns {returnedAt59} (line 59)"); return returnedAt59; }
    }

    /// Localized name ("tar" / "water") for status text.
    public static string Name(PumpLiquid l)
    {
        if (RuleLog.IsOn()) ModLog.Every("Liquids.Name", 2d, $"Liquids.Name(l={l})");
        { var returnedAt66 = Loc.T(l == PumpLiquid.Water ? "dtp_liquid_water" : "dtp_liquid_tar"); if (RuleLog.IsOn()) ModLog.Every("Liquids.Name:66", 2d, $"Liquids.Name: returns {returnedAt66} (line 66)"); return returnedAt66; }
    }
}
