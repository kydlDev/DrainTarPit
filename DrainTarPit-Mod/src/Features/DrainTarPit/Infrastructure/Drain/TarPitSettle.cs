// TarPitSettle.cs - Things that settle around a pool: items woken when liquid goes away, floating items ...

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using static DrainTarPit.Drain.TarPits;

namespace DrainTarPit.Drain;

/// <summary>
///     Things that settle around a pool: items woken when liquid goes away, floating items with a stale level, thin
///     films that run off.
/// </summary>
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
internal static class TarPitSettle
{
    private const float Number0p35 = 0.35f;
    private const float Number0p3 = 0.3f;
    private const float Number1p5 = 1.5f;

    // --- floating items --------------------------------------------------------------------------------------------
    // Tar items (and anything else with a Floating component) that lie on the pit are held up by
    // Floating.CustomFixedUpdate, which pushes the body up towards the liquid level it was last given (m_tarLevel).
    // When the liquid goes away (drained, or the pit flows away from under the item) that level can stay stale - and
    // the body is asleep, so it keeps hanging in the air instead of dropping to the ground. WakeItems only wakes items
    // near the strainer, but the whole pit flows. So every second every floating item that is inside a tar volume's
    // grid and hangs above its surface is given the real (low) level and woken.
    private static readonly FieldInfo FFloatTar = AccessTools.Field(typeof(Floating), "m_tarLevel");
    private static readonly FieldInfo FFloatWater = AccessTools.Field(typeof(Floating), "m_waterLevel");
    internal static readonly Dictionary<LiquidVolume, float> SettleTimers = new();

    /// Items (Tar, meat, ...) that lie in the pit are NOT touched by the pump; they stay where they are. They only get
    /// woken up so they settle on the ground as the liquid under them goes away instead of hanging on a sleeping body.
    internal static void WakeItems(Vector3 center, float radius)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitSettle.WakeItems: centre={center}, radius={radius}");
        }

        try
        {
            foreach (Collider col in Physics.OverlapSphere(center, radius + Number1p5, ~0,
                         QueryTriggerInteraction.Ignore))
            {
                if (col == null)
                {
                    continue;
                }

                ItemDrop item = col.GetComponentInParent<ItemDrop>();
                Rigidbody rb = item != null ? item.GetComponent<Rigidbody>() : null;
                if (rb != null && !rb.isKinematic)
                {
                    rb.WakeUp();
                }
            }
        }
        catch (Exception e)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn("WakeItems: " + e.Message);
            }
        }
    }

    internal static void SettleFloaters(LiquidVolume v)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitSettle.SettleFloaters: volume={v}");
        }

        try
        {
            foreach (IMonoUpdater mu in Floating.Instances)
            {
                var f = mu as Floating; // Instances is a list of IMonoUpdater in current game versions
                if (f == null)
                {
                    continue;
                }

                Vector3 pos = f.transform.position;
                if (!InGrid(v, ToGrid(v, pos)))
                {
                    continue;
                }

                Rigidbody rb = f.GetComponent<Rigidbody>();
                if (rb == null || rb.isKinematic)
                {
                    continue;
                }

                float surf = v.GetSurface(pos);
                if (pos.y <= surf + Number0p3)
                {
                    continue; // in / on the liquid: Floating handles it
                }

                FieldInfo
                    lvl = v.m_liquidType == LiquidType.Water
                        ? FFloatWater
                        : FFloatTar; // the level the item was last given by this kind of liquid
                bool stale = lvl != null && (float)lvl.GetValue(f) > surf + 0.02f;
                if (!stale && !(rb.IsSleeping() &&
                                !Physics.Raycast(pos, Vector3.down, Number0p35, ~0, QueryTriggerInteraction.Ignore)))
                {
                    continue; // lying on something: leave it alone
                }

                if (stale)
                {
                    lvl.SetValue(f, surf);
                }

                rb.WakeUp();
            }
        }
        catch (Exception e)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Warn("SettleFloaters: " + e.Message);
            }
        }
    }
}
