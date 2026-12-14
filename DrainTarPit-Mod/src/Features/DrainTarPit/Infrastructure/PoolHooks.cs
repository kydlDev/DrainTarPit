// PoolHooks.cs - The colour of the water in see-through hoses and in the nozzle stream: Key = the water ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using KydlCore.Common;
using UnityEngine;

// T-069 (user, 2026-10-21): the pools, water and pool signs are the separate WaterAndTarPools mod, which needs
// DrainTarPit installed. It uses DrainTarPit's internal code directly (logging, settings, the pit sampling, the UI
// kit); the user's KydlTools mod too.
[assembly: InternalsVisibleTo("WaterAndTarPools")]
[assembly: InternalsVisibleTo("KydlTools")]
[assembly: InternalsVisibleTo("DrainTarPit.UnitTests")]

namespace DrainTarPit;

/// <summary>
///     The colour of the water in see-through hoses and in the nozzle stream: Key = the water style it came from
///     ("Game" = the fixed blue).
/// </summary>
[SuppressMessage("Major Code Smell", "S3898:Value types should implement \"IEquatable<T>\"",
    Justification = "Small value type used as a plain record; never compared or used as a key")]
internal struct WaterColour
{
    private const double Number22 = 2d;

    internal string Key;
    internal Color Body, Glow;
    internal static readonly Color GameBody = new(0.30f, 0.55f, 0.72f, 1f);
    internal static WaterColour Game => new() { Key = "Game", Body = GameBody, Glow = Color.black };

    public override string ToString()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("WaterColour.ToString", Number22, $"WaterColour.ToString(): tick={Environment.TickCount}");
        }

        return Key + " (body " + Body + ", glow " + Glow + ")";
    }
}

/// <summary>
///     T-069: what DrainTarPit asks the WaterAndTarPools mod for. Without that mod every hook is empty: pumped liquid
///     only pours out visually, strainers never pump water (ModSettings.AllowWater stays off), the hose water is the
///     fixed blue. WaterAndTarPools fills them in its Awake.
/// </summary>
[SuppressMessage("Major Code Smell", "S3908:Generic event handlers should be used",
    Justification = "Public hook delegates other mods subscribe to; their signature is the API")]
[SuppressMessage("Major Code Smell", "S3906:Event Handlers should have the correct signature",
    Justification = "Public hook delegates other mods subscribe to; their signature is the API")]
[SuppressMessage("Major Code Smell", "S2223:Non-constant static fields should not be visible",
    Justification = "Config entries are assigned when the settings load (BepInEx Bind); they cannot be readonly")]
internal static class PoolHooks
{
    private const double Number2 = 2d;

    /// Set by WaterAndTarPools when it is loaded (its version, for the log).
    internal static string PoolsMod = "";

    /// The pour of a stroke reaches the nozzle: deposit `volume` m3 of `liquid` where the stream from `at` (direction
    /// `dir`) lands.
    internal static Action<Vector3, Vector3, float, PumpLiquid> Deposit;

    /// The colour of the water one pump moves (pump, strainer tip, nozzle tip; any may be null). null = the fixed blue.
    internal static Func<DtpPiece, Vector3?, Vector3?, WaterColour> WaterColourFor;

    /// Sounds other mods bring (WaterAndTarPools: water_splash), found by PumpFxSound.Clip when DrainTarPit's bundle
    /// has no such clip.
    internal static readonly Dictionary<string, AudioClip> Clips = new(StringComparer.OrdinalIgnoreCase);

    /// Extra `dtp` console sub-commands (name -> handler with the arguments after the name).
    internal static readonly Dictionary<string, Action<string[]>> Commands = new(StringComparer.OrdinalIgnoreCase);

    internal static bool PoolsInstalled => PoolsMod.Length > 0;

    /// A liquid volume registers its RPCs on its ZNetView (once per volume, retried until its ZDO exists).
    internal static event Action<LiquidVolume, ZNetView> VolumeRegister;

    /// Every frame of a loaded liquid volume (LiquidVolume.Update postfix).
    internal static event Action<LiquidVolume> VolumeUpdate;

    /// A liquid volume is being destroyed (unloaded / removed).
    internal static event Action<LiquidVolume> VolumeDestroyed;

    internal static WaterColour ColourFor(DtpPiece pump, Vector3? source, Vector3? dest)
    {
        if (WaterColourFor == null)
        {
            ModLog.Verbose(
                $"PoolHooks.ColourFor: returns {WaterColour.Game} (line 77) - water colour = the fixed blue " +
                $"(WaterAndTarPools not installed), pump={pump != null}");
            return WaterColour.Game;
        }

        try
        {
            WaterColour colour = WaterColourFor(pump, source, dest);
            ModLog.Verbose($"PoolHooks.ColourFor: returns {colour} (line 85) - asked WaterAndTarPools");
            return colour;
        }
        catch (MissingReferenceException e)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn(
                    $"PoolHooks.ColourFor: returns {WaterColour.Game} (line 93) - water colour lookup hit a removed " +
                    $"object ({e.GetType().FullName}: {e.Message}), fixed blue used");
            }

            return WaterColour.Game;
        }
    }

    internal static int RaiseRegister(LiquidVolume v, ZNetView nv)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolHooks.RaiseRegister", Number2, $"PoolHooks.RaiseRegister(v={v}, nv={nv})");
        }

        Action<LiquidVolume, ZNetView> h = VolumeRegister;
        if (h == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolHooks.RaiseRegister:115", Number2,
                    $"PoolHooks.RaiseRegister: returns 0 (line 115) - inputs (v={v}, nv={nv})");
            }

            return 0;
        }

        h(v, nv);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolHooks.RaiseRegister:119", Number2,
                $"PoolHooks.RaiseRegister: returns {h.GetInvocationList().Length} (line 119) - inputs (v={v}, " +
                $"nv={nv})");
        }

        return h.GetInvocationList().Length;
    }

    internal static int RaiseUpdate(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolHooks.RaiseUpdate", Number2, $"PoolHooks.RaiseUpdate(v={v})");
        }

        Action<LiquidVolume> h = VolumeUpdate;
        if (h == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolHooks.RaiseUpdate:132", Number2,
                    $"PoolHooks.RaiseUpdate: returns 0 (line 132) - inputs (v={v})");
            }

            return 0;
        }

        h(v);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolHooks.RaiseUpdate:136", Number2,
                $"PoolHooks.RaiseUpdate: returns 1 (line 136) - inputs (v={v})");
        }

        return 1;
    }

    internal static int RaiseDestroyed(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolHooks.RaiseDestroyed", Number2, $"PoolHooks.RaiseDestroyed(v={v})");
        }

        Action<LiquidVolume> h = VolumeDestroyed;
        if (h == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PoolHooks.RaiseDestroyed:149", Number2,
                    $"PoolHooks.RaiseDestroyed: returns 0 (line 149) - inputs (v={v})");
            }

            return 0;
        }

        h(v);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PoolHooks.RaiseDestroyed:153", Number2,
                $"PoolHooks.RaiseDestroyed: returns 1 (line 153) - inputs (v={v})");
        }

        return 1;
    }
}
