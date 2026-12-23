// TarPitFlow.cs - Flow boost: raises the viscosity of a pool while it is poured into so the liquid ...

using System.Collections.Generic;
using System.Reflection;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Drain;

/// <summary>
///     Flow boost: raises the viscosity of a pool while it is poured into so the liquid spreads quickly, and the live
///     base-viscosity setting.
/// </summary>
internal static class TarPitFlow
{
    private const double LogSeconds = 2d;
    private const float NoSpeedUp = 1.001f;

    // --- flow boost
    // --------------------------------------------------------------------------------------------------- The pit
    // simulation moves tar between neighbouring cells with min(sqrt(height difference * m_viscocity), difference / 2)
    // per step, so a bigger m_viscocity makes the rest of the pit run towards the hole faster. While a pit is being
    // pumped (and for PitFlowBoostSeconds after) the value is multiplied by [Drain] PitFlowBoost; afterwards the
    // original is put back.
    private static readonly FieldInfo FVisc = AccessTools.Field(typeof(LiquidVolume), "m_viscocity");

    internal static readonly Dictionary<LiquidVolume, float[]>
        Boosted = new(); // pit -> { original viscosity, boost ends at (Time.time) }

    /// Live tuning (editor): sets the base viscosity (the pool's own flow value without the pouring boost). A boost
    /// that is running keeps its factor.
    internal static void SetBaseViscosity(LiquidVolume v, float value)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitFlow.SetBaseViscosity(v={v}, value={value})");
        }

        if (v == null || FVisc == null || value <= 0f)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitFlow.SetBaseViscosity: returns (line 20) - inputs (v={v}, value={value})");
            }

            return;
        }

        float[] b;
        if (Boosted.TryGetValue(v, out b))
        {
            b[0] = value;
            FVisc.SetValue(v, value * Mathf.Max(1f, ModSettings.PitFlowBoost.Value));
        }
        else
        {
            FVisc.SetValue(v, value);
        }
    }

    internal static void BoostFlow(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitFlow.BoostFlow", LogSeconds, $"TarPitFlow.BoostFlow(v={v})");
        }

        float k = ModSettings.PitFlowBoost.Value, secs = ModSettings.PitFlowBoostSeconds.Value;
        if (FVisc == null || k <= NoSpeedUp || secs <= 0f)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitFlow.BoostFlow:37", LogSeconds,
                    $"TarPitFlow.BoostFlow: returns (line 37) - inputs (v={v})");
            }

            return;
        }

        float[] b;
        if (!Boosted.TryGetValue(v, out b))
        {
            float orig = (float)FVisc.GetValue(v);
            if (orig <= 0f)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("TarPitFlow.BoostFlow:42", LogSeconds,
                        $"TarPitFlow.BoostFlow: returns (line 42) - inputs (v={v})");
                }

                return;
            }

            Boosted[v] = b = new[] { orig, 0f };
            FVisc.SetValue(v, orig * k);
        }

        b[1] = Time.time + secs;
    }

    internal static void UnboostIfDone(LiquidVolume v, bool force)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitFlow.UnboostIfDone", LogSeconds, $"TarPitFlow.UnboostIfDone(v={v}, force={force})");
        }

        float[] b;
        if (!Boosted.TryGetValue(v, out b) || (!force && Time.time < b[1]))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitFlow.UnboostIfDone:53", LogSeconds,
                    $"TarPitFlow.UnboostIfDone: returns (line 53) - inputs (v={v}, force={force})");
            }

            return;
        }

        if (v != null && FVisc != null)
        {
            FVisc.SetValue(v, b[0]);
        }

        Boosted.Remove(v);
    }
}
