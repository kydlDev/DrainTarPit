// TarPitSettle.cs - Things that settle around a pool: items woken when liquid goes away, floating items ...

using System;
using System.Collections.Generic;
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
internal static class TarPitSettle
{
    private const double LogSeconds = 2d;

    private const float GroundReach = 0.35f;
    private const float WakeHeight = 0.3f;
    private const float WakeMargin = 1.5f;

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
            foreach (Collider col in Physics.OverlapSphere(center, radius + WakeMargin, ~0,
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

    /// One floating item next to the volume: woken when it hangs in the air over a level it was given earlier, or
    /// sleeps without anything under it.
    private static void SettleOne(LiquidVolume v, Floating f)
    {
        Vector3 pos = f.transform.position;
        Rigidbody rb = InGrid(v, ToGrid(v, pos)) ? f.GetComponent<Rigidbody>() : null;
        bool woke = rb != null && !rb.isKinematic && WakeIfStranded(v, f, rb, pos);
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitSettle.SettleOne", LogSeconds,
                $"TarPitSettle.SettleOne: item={f}, volume={v}, in grid={rb != null}, woke={woke}");
        }
    }

    /// An item above the surface (in / on the liquid Floating handles it) is woken when the level it was last given is
    /// stale, or when it sleeps with nothing under it (lying on something: left alone). Returns true when woken.
    private static bool WakeIfStranded(LiquidVolume v, Floating f, Rigidbody rb, Vector3 pos)
    {
        float surf = v.GetSurface(pos);
        bool wake = pos.y > surf + WakeHeight;
        if (wake)
        {
            // the level the item was last given by this kind of liquid
            FieldInfo lvl = v.m_liquidType == LiquidType.Water ? FFloatWater : FFloatTar;
            bool stale = lvl != null && (float)lvl.GetValue(f) > surf + 0.02f;
            wake = stale || (rb.IsSleeping() &&
                             !Physics.Raycast(pos, Vector3.down, GroundReach, ~0, QueryTriggerInteraction.Ignore));
            if (stale)
            {
                lvl.SetValue(f, surf);
            }

            if (wake)
            {
                rb.WakeUp();
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitSettle.WakeIfStranded", LogSeconds,
                $"TarPitSettle.WakeIfStranded: returns {wake} (item={f}, y={pos.y}, surface={surf})");
        }

        return wake;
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

                SettleOne(v, f);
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
