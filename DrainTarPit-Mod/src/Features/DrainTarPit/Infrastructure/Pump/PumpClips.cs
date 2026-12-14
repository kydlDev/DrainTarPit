// PumpClips.cs - / Which player clip belongs to a pump phase (the lower-case names PlayerPumpAnimations ...

using System;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Core;
using DrainTarPit.Effects;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// Which player clip belongs to a pump phase (the lower-case names PlayerPumpAnimations knows) and how long one stroke
/// takes.
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static class PumpClips
{
    private const float Number0p052 = 0.05f;

    private const double Number2 = 2d;
    private const float Number0p2 = 0.2f;
    private const float Number0p05 = 0.05f;
    private const float Number0p1 = 0.1f;

    // When the piston moves (for the stroke sounds, PumpFx.StrokeTiming). Read from the pump's clips in Unity
    // (PistonRod local y, 2026-10-20): Push 0.5 s = piston from its lowest to its highest point, Pull 0.633 s = back
    // down; in the 1.2 s Cycle loop the top is reached at about 42 % of the loop, the bottom at its end. The player's
    // clips have the same lengths; those lengths are used when the clips are found.
    private const float FallbackPush = 0.5f, FallbackPull = 0.633f, CycleTopAt = 0.42f;

    internal static string ClipOf(PumpPhase p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpClips.ClipOf", Number2, $"PumpClips.ClipOf(p={p})");
        }

        switch (p)
        {
            case PumpPhase.Enter:
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpClips.ClipOf:15", Number2,
                        $"PumpClips.ClipOf: returns \"pumpenter\" (line 32) - inputs (p={p})");
                }

                return "pumpenter";
            }
            case PumpPhase.Idle:
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpClips.ClipOf:16", Number2,
                        $"PumpClips.ClipOf: returns \"pumpidle\" (line 42) - inputs (p={p})");
                }

                return "pumpidle";
            }
            case PumpPhase.Push:
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpClips.ClipOf:17", Number2,
                        $"PumpClips.ClipOf: returns \"pumppush\" (line 52) - inputs (p={p})");
                }

                return "pumppush";
            }
            case PumpPhase.Pull:
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpClips.ClipOf:18", Number2,
                        $"PumpClips.ClipOf: returns \"pumppull\" (line 62) - inputs (p={p})");
                }

                return "pumppull";
            }
            case PumpPhase.Cycle:
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpClips.ClipOf:19", Number2,
                        $"PumpClips.ClipOf: returns \"pumpcycle\" (line 72) - inputs (p={p})");
                }

                return "pumpcycle";
            }
            case PumpPhase.Exit:
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpClips.ClipOf:20", Number2,
                        $"PumpClips.ClipOf: returns \"pumpexit\" (line 82) - inputs (p={p})");
                }

                return "pumpexit";
            }
            default:
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PumpClips.ClipOf:92", Number2,
                        $"PumpClips.ClipOf: returns null (line 92) - inputs (p={p})");
                }

                return null;
            }
        }
    }

    internal static float StrokeLength()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpClips.StrokeLength(): tick={Environment.TickCount}");
        }

        return Mathf.Max(Number0p1, PlayerPumpAnimations.Length("pumppush") + PlayerPumpAnimations.Length("pumppull"));
    }

    /// A single stroke (tap): Push then Pull, starting now.
    internal static PumpFx.StrokeTiming TapTiming()
    {
        float push = PlayerPumpAnimations.Length("pumppush"), pull = PlayerPumpAnimations.Length("pumppull");
        if (push <= Number0p05 || pull <= Number0p052)
        {
            ModLog.Verbose("Pump timing: player clips not found (push " + push.ToString("0.00") + " s, pull " +
                           pull.ToString("0.00") + " s), the pump clip lengths are used");
        }

        var strokeA = new PumpFx.StrokeTiming();
        strokeA.StartIn = 0f;
        strokeA.Up = push > Number0p05 ? push : FallbackPush;
        strokeA.Down = pull > Number0p05 ? pull : FallbackPull;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpClips.TapTiming:124", Number2, $"PumpClips.TapTiming: returns {strokeA} (line 124)");
        }

        return strokeA;
    }

    /// One Cycle loop that starts `startIn` seconds from now (the decision to go on is taken shortly before the running
    /// loop ends).
    internal static PumpFx.StrokeTiming CycleTiming(float startIn)
    {
        float len = PlayerPumpAnimations.Length("pumpcycle");
        if (len < Number0p2)
        {
            ModLog.Verbose("Pump timing: player cycle clip not found, [Pump] CycleStrokeSeconds " +
                           ModSettings.CycleStrokeSeconds.Value.ToString("0.00") + " s used");
            len = ModSettings.CycleStrokeSeconds.Value;
        }

        var strokeB = new PumpFx.StrokeTiming();
        strokeB.StartIn = Mathf.Max(0f, startIn);
        strokeB.Up = len * CycleTopAt;
        strokeB.Down = len * (1f - CycleTopAt);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpClips.CycleTiming:143", Number2,
                $"PumpClips.CycleTiming: returns {strokeB} (line 143) - inputs (startIn={startIn})");
        }

        return strokeB;
    }
}
