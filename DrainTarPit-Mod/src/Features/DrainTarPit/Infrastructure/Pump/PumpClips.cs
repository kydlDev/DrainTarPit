// PumpClips.cs - / Which player clip belongs to a pump phase (the lower-case names PlayerPumpAnimations ...

using System;
using DrainTarPit.Core;
using DrainTarPit.Effects;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// Which player clip belongs to a pump phase (the lower-case names PlayerPumpAnimations knows) and how long one stroke
/// takes.
internal static class PumpClips
{
    private const float MinClipSeconds = 0.05f;

    private const double LogSeconds = 2d;
    private const float MinCycleSeconds = 0.2f;
    private const float MinStrokeSeconds = 0.1f;

    // When the piston moves (for the stroke sounds, PumpFx.StrokeTiming). Read from the pump's clips in Unity
    // (PistonRod local y, 2026-10-20): Push 0.5 s = piston from its lowest to its highest point, Pull 0.633 s = back
    // down; in the 1.2 s Cycle loop the top is reached at about 42 % of the loop, the bottom at its end. The player's
    // clips have the same lengths; those lengths are used when the clips are found.
    private const float FallbackPush = 0.5f, FallbackPull = 0.633f, CycleTopAt = 0.42f;

    internal static string ClipOf(PumpPhase p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpClips.ClipOf", LogSeconds, $"PumpClips.ClipOf(p={p})");
        }

        string clip;
        switch (p)
        {
            case PumpPhase.Enter:
                clip = "pumpenter";
                break;
            case PumpPhase.Idle:
                clip = "pumpidle";
                break;
            case PumpPhase.Push:
                clip = "pumppush";
                break;
            case PumpPhase.Pull:
                clip = "pumppull";
                break;
            case PumpPhase.Cycle:
                clip = "pumpcycle";
                break;
            case PumpPhase.Exit:
                clip = "pumpexit";
                break;
            default:
                clip = null; // PumpPhase.None has no clip
                break;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpClips.ClipOf:done", LogSeconds, $"PumpClips.ClipOf: returns '{clip}' (p={p})");
        }

        return clip;
    }

    internal static float StrokeLength()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpClips.StrokeLength(): tick={Environment.TickCount}");
        }

        return Mathf.Max(MinStrokeSeconds, PlayerPumpAnimations.Length("pumppush") + PlayerPumpAnimations.Length("pum" +
            "ppull"));
    }

    /// A single stroke (tap): Push then Pull, starting now.
    internal static PumpFx.StrokeTiming TapTiming()
    {
        float push = PlayerPumpAnimations.Length("pumppush"), pull = PlayerPumpAnimations.Length("pumppull");
        if (push <= MinClipSeconds || pull <= MinClipSeconds)
        {
            ModLog.Verbose("Pump timing: player clips not found (push " + push.ToString("0.00") + " s, pull " +
                           pull.ToString("0.00") + " s), the pump clip lengths are used");
        }

        var strokeA = new PumpFx.StrokeTiming();
        strokeA.StartIn = 0f;
        strokeA.Up = push > MinClipSeconds ? push : FallbackPush;
        strokeA.Down = pull > MinClipSeconds ? pull : FallbackPull;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpClips.TapTiming:124", LogSeconds, $"PumpClips.TapTiming: returns {strokeA} (line 124)");
        }

        return strokeA;
    }

    /// One Cycle loop that starts `startIn` seconds from now (the decision to go on is taken shortly before the running
    /// loop ends).
    internal static PumpFx.StrokeTiming CycleTiming(float startIn)
    {
        float len = PlayerPumpAnimations.Length("pumpcycle");
        if (len < MinCycleSeconds)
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
            ModLog.Every("PumpClips.CycleTiming:143", LogSeconds,
                $"PumpClips.CycleTiming: returns {strokeB} (line 143) - inputs (startIn={startIn})");
        }

        return strokeB;
    }
}
