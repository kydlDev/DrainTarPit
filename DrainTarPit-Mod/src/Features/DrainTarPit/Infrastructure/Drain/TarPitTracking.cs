// TarPitTracking.cs - Stale liquid tracking: objects that left a pool's grid without an exit event are ...

using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using static DrainTarPit.Drain.TarPits;

namespace DrainTarPit.Drain;

/// <summary>
///     Stale liquid tracking: objects that left a pool's grid without an exit event are dropped from the LiquidSurface
///     again (see the comments).
/// </summary>
internal static partial class TarPitTracking
{
    private const double Number2 = 2d;
    private const float Number10000 = 10000f;

    private const float StaleMargin = 1.5f; // m outside the grid before a tracked object counts as gone
    private static readonly FieldInfo FInWater = AccessTools.Field(typeof(LiquidSurface), "m_inWater");

    // --- stale liquid tracking
    // ------------------------------------------------------------------------------------------ A LiquidSurface keeps
    // every character / floating item it saw enter in m_inWater and drops it only from OnTriggerExit. A tar volume
    // rebuilds (and empties) its trigger mesh while it is pumped, and Unity sends no exit for a collider whose shape
    // was replaced: the entry stays, the player walks 18-20 m away, UpdateFloaters keeps running for him every physics
    // step and his liquid counter never drops back to 0. Entries outside the grid (+ margin) are removed here with the
    // game's own exit (LiquidSurface.OnTriggerExit, read from its IL): Decrement -> if the count is 0,
    // SetLiquidLevel(-10000) -> remove from m_inWater.
    private static readonly FieldInfo FLiquid = AccessTools.Field(typeof(LiquidSurface), "m_liquid");

    // --- the game's liquid counter (read from the IL of the AssetRipper copy, 2026-10-20)
    // ------------------------------------ Character / Floating / Fish keep m_liquids[type], a plain int.
    // LiquidSurface.OnTriggerEnter increments it on EVERY enter (and adds the object to m_inWater once); OnTriggerExit
    // and OnDestroy decrement it and reset the level to -10000 only when the result is EXACTLY 0. One exit too many
    // leaves the counter at -1, and from then on no exit ever hits 0: the level of the last liquid stays on the
    // character (T-16b, 'swimming in invisible water'; T-17R: the player's Tar counter stood at -2). Two sources of
    // unbalanced calls are closed here:
    //  - Unity re-reports an enter after the trigger mesh is rebuilt (no exit in between): skipped when that collider
    //  is already inside;
    //  - PurgeStale / ReleaseAll replay the exit, and Unity may still send the real exit later: skipped when that
    //  collider is no longer inside.
    // So the counter = the number of this object's colliders inside the liquid triggers, as the game intends.
    private static readonly Dictionary<LiquidSurface, Dictionary<IWaterInteractable, HashSet<Collider>>> Inside = new();

    // --- characters deep under the surface (user, 2026-10-20: not swimming 5 m deep in the 6 m pump pool)
    // -------------------------------- The game's trigger is NOT the volume of the liquid: PrebuildMesh builds the
    // MeshCollider from CalcVertex(..., true) over every 2nd grid point, i.e. a SHEET at the surface (m_physicsOffset
    // -1 m below it), read from the IL of the AssetRipper copy. OnTriggerEnter fires only while the character's capsule
    // touches that sheet; a character standing on the floor of a pool deeper than about 3 m never touches it (or leaves
    // it when he sinks): not counted, not tracked, no water level -> he walks on the floor. Vanilla tar pits are
    // shallow, so the game never needed more. For pump pools a character inside the grid whose feet are under the
    // surface is entered here with the game's own enter (Increment + m_inWater), counted on his capsule collider like a
    // real enter, so the later real enter / exit stay balanced.
    private static readonly FieldInfo FCharCollider = AccessTools.Field(typeof(Character), "m_collider");

    private static readonly FieldInfo FWaterLevel = AccessTools.Field(typeof(Character), "m_waterLevel");
    private static readonly FieldInfo FTarLevel = AccessTools.Field(typeof(Character), "m_tarLevel");

    private static readonly FieldInfo
        FLiquids = AccessTools.Field(typeof(Character),
            "m_liquids"); // int[] per LiquidType: the game's enter / exit counter

    /// true when this volume's LiquidSurface(s) currently track `who` (a Character) as being inside it
    internal static bool Tracks(LiquidVolume v, object who)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TarPitTracking.Tracks(v={v}, who={who})");
        }

        if (v == null || FInWater == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitTracking.Tracks: returns false (line 75) - inputs (v={v}, who={who})");
            }

            return false;
        }

        foreach (LiquidSurface ls in v.GetComponentsInChildren<LiquidSurface>(true))
        {
            var list = FInWater.GetValue(ls) as IEnumerable;
            if (list == null)
            {
                continue;
            }

            foreach (object o in list)
            {
                if (ReferenceEquals(o, who))
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Verbose($"TarPitTracking.Tracks: returns true (line 95) - inputs (v={v}, who={who})");
                    }

                    return true;
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"TarPitTracking.Tracks: returns false (line 106) - inputs (v={v}, who={who})");
            }

            return false;
        }
    }

    private static bool NearGrid(LiquidVolume v, Vector3 p, float margin)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.NearGrid", Number2, $"TarPitTracking.NearGrid(v={v}, p={p}, margin={margin})");
        }

        Vector2 g = ToGrid(v, p);
        float m = margin / v.m_scale;
        {
            bool nearGrid = g.x >= -m && g.y >= -m && g.x <= v.m_width + m && g.y <= v.m_width + m;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.NearGrid:45", Number2,
                    $"TarPitTracking.NearGrid: returns {nearGrid} (line 127)");
            }

            return nearGrid;
        }
    }

    private static IWaterInteractable Of(Collider col)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.Of", Number2, $"TarPitTracking.Of(col={col})");
        }

        Rigidbody rb = col != null ? col.attachedRigidbody : null;
        {
            IWaterInteractable ofResult = rb != null ? rb.GetComponent<IWaterInteractable>() : null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.Of:146", Number2, $"TarPitTracking.Of: returns {ofResult} (line 146)");
            }

            return ofResult;
        }
    }

    private static bool Ours(LiquidSurface ls)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.Ours", Number2, $"TarPitTracking.Ours(ls={ls})");
        }

        return ls != null && FLiquid != null && IsLiquid(FLiquid.GetValue(ls) as LiquidVolume);
    }

    /// OnTriggerEnter prefix: false = skip the game's enter (this collider is already counted).
    internal static bool AllowEnter(LiquidSurface ls, Collider col)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.AllowEnter", Number2, $"TarPitTracking.AllowEnter(ls={ls}, col={col})");
        }

        if (!Ours(ls))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.AllowEnter:72", Number2,
                    $"TarPitTracking.AllowEnter: returns true (line 172) - inputs (ls={ls}, col={col})");
            }

            return true;
        }

        IWaterInteractable w = Of(col);
        if (w == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.AllowEnter:74", Number2,
                    $"TarPitTracking.AllowEnter: returns true (line 184) - inputs (ls={ls}, col={col})");
            }

            return true;
        }

        Dictionary<IWaterInteractable, HashSet<Collider>> map;
        if (!Inside.TryGetValue(ls, out map))
        {
            Inside[ls] = map = new Dictionary<IWaterInteractable, HashSet<Collider>>();
        }

        HashSet<Collider> cols;
        if (!map.TryGetValue(w, out cols))
        {
            map[w] = cols = new HashSet<Collider>();
        }

        {
            bool add = cols.Add(col);
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.AllowEnter:206", Number2,
                    $"TarPitTracking.AllowEnter: returns {add} (line 206)");
            }

            return add;
        }
    }

    /// OnTriggerExit prefix: false = skip the game's exit (this collider was never counted or was already released).
    internal static bool AllowExit(LiquidSurface ls, Collider col)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.AllowExit", Number2, $"TarPitTracking.AllowExit(ls={ls}, col={col})");
        }

        if (!Ours(ls))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.AllowExit:86", Number2,
                    $"TarPitTracking.AllowExit: returns true (line 226) - inputs (ls={ls}, col={col})");
            }

            return true;
        }

        IWaterInteractable w = Of(col);
        if (w == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.AllowExit:88", Number2,
                    $"TarPitTracking.AllowExit: returns true (line 238) - inputs (ls={ls}, col={col})");
            }

            return true;
        }

        Dictionary<IWaterInteractable, HashSet<Collider>> map;
        HashSet<Collider> cols;
        if (!Inside.TryGetValue(ls, out map) || !map.TryGetValue(w, out cols) || !cols.Remove(col))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.AllowExit:90", Number2,
                    $"TarPitTracking.AllowExit: returns false (line 251) - inputs (ls={ls}, col={col})");
            }

            return false;
        }

        if (cols.Count == 0)
        {
            map.Remove(w);
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.AllowExit:92", Number2,
                    $"TarPitTracking.AllowExit: returns true (line 266) - inputs (ls={ls}, col={col})");
            }

            return true;
        }
    }

    /// The game's exit for `w` once per collider it has inside `ls`; the counter is brought back to 0 if it was already
    /// below (an earlier session's imbalance). Returns the counter after the exit.
    private static int Release(LiquidSurface ls, IWaterInteractable w, LiquidType type)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.Release", Number2, $"TarPitTracking.Release(ls={ls}, w={w}, type={type})");
        }

        int n = 1;
        Dictionary<IWaterInteractable, HashSet<Collider>> map;
        HashSet<Collider> cols;
        if (Inside.TryGetValue(ls, out map) && map.TryGetValue(w, out cols))
        {
            n = Mathf.Max(1, cols.Count);
            map.Remove(w);
        }

        int left = 0;
        for (int i = 0; i < n; i++)
        {
            left = w.Decrement(type);
        }

        while (left < 0)
        {
            left = w.Increment(type);
        }

        if (left == 0)
        {
            w.SetLiquidLevel(-Number10000, type, ls);
        }

        {
            int release = left;
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.Release:311", Number2,
                    $"TarPitTracking.Release: returns {release} (line 311)");
            }

            return release;
        }
    }

    /// LiquidSurface.OnDestroy prefix: the bookkeeping of a destroyed surface goes with it (the game's own OnDestroy
    /// does the exits).
    internal static void Forget(LiquidSurface ls)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.Forget", Number2, $"TarPitTracking.Forget(ls={ls})");
        }

        if (ls != null)
        {
            Inside.Remove(ls);
        }
    }

    internal static void AdoptSubmerged(LiquidSurface ls)
    {
        if (!Ours(ls) || FInWater == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.AdoptSubmerged:124", Number2,
                    $"TarPitTracking.AdoptSubmerged: returns (line 336) - inputs (ls={ls})");
            }

            return;
        }

        var v = FLiquid.GetValue(ls) as LiquidVolume;
        if (!IsPumpPool(v))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.AdoptSubmerged:126", Number2,
                    $"TarPitTracking.AdoptSubmerged: returns (line 348) - inputs (ls={ls})");
            }

            return;
        }

        var list = FInWater.GetValue(ls) as List<IWaterInteractable>;
        if (list == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.AdoptSubmerged:128", Number2,
                    $"TarPitTracking.AdoptSubmerged: returns (line 360) - inputs (ls={ls})");
            }

            return;
        }

        foreach (Character c in Character.GetAllCharacters())
        {
            AdoptCharacter(ls, v, list, c);
        }
    }

    private static void AdoptCharacter(LiquidSurface ls, LiquidVolume v, List<IWaterInteractable> list, Character c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.AdoptCharacter", Number2,
                $"TarPitTracking.AdoptCharacter(c={c}, pool={v})");
        }

        if (c == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.AdoptCharacter:null", Number2,
                    $"TarPitTracking.AdoptCharacter: returns (no character) - inputs (pool={v})");
            }

            return;
        }

        Vector3 p = c.transform.position;
        bool submerged = NearGrid(v, p, 0f) && !list.Contains(c) && v.GetSurface(p) > p.y;
        Collider col = submerged ? CharacterCollider(c) : null;
        if (col == null || !AllowEnter(ls, col))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.AdoptCharacter:skip", Number2,
                    $"TarPitTracking.AdoptCharacter: returns (not submerged or refused) - " +
                    $"inputs (c={c}, submerged={submerged})");
            }

            return;
        }

        ((IWaterInteractable)c).Increment(v.m_liquidType);
        list.Add(c);
        if (ModSettings.DebugLog.Value)
        {
            ModLog.Info("Pit " + v.name + ": " + c.name +
                        " is under the surface (below the trigger sheet) - entered");
        }
    }

    private static Collider CharacterCollider(Character c)
    {
        Collider col = (FCharCollider != null ? FCharCollider.GetValue(c) as Collider : null) ??
                       c.GetComponent<Collider>();
        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.CharacterCollider", Number2,
                $"TarPitTracking.CharacterCollider: returns collider={col} (c={c})");
        }

        return col;
    }

    internal static void PurgeStale(LiquidSurface ls)
    {
        if (ls == null || FInWater == null || FLiquid == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.PurgeStale:145", Number2,
                    $"TarPitTracking.PurgeStale: returns (line 408) - inputs (ls={ls})");
            }

            return;
        }

        var list = FInWater.GetValue(ls) as List<IWaterInteractable>;
        if (list == null || list.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.PurgeStale:147", Number2,
                    $"TarPitTracking.PurgeStale: returns (line 420) - inputs (ls={ls})");
            }

            return;
        }

        var v = FLiquid.GetValue(ls) as LiquidVolume;
        if (!IsLiquid(v))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("TarPitTracking.PurgeStale:149", Number2,
                    $"TarPitTracking.PurgeStale: returns (line 432) - inputs (ls={ls})");
            }

            return;
        }

        int purged = 0;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (PurgeOne(ls, v, list, i))
            {
                purged++;
            }
        }

        if (purged > 0 && ModSettings.DebugLog.Value)
        {
            ModLog.Info("Pit " + v.name + ": dropped " + purged + " stale tracked object(s) outside its grid");
        }
    }

    private static bool PurgeOne(LiquidSurface ls, LiquidVolume v, List<IWaterInteractable> list, int i)
    {
        IWaterInteractable w = list[i];
        var c = w as Component;
        bool stale = c != null && !NearGrid(v, c.transform.position, StaleMargin); // null: the game's loop drops it
        if (stale)
        {
            Release(ls, w, v.m_liquidType);
            list.RemoveAt(i);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("TarPitTracking.PurgeOne", Number2,
                $"TarPitTracking.PurgeOne: returns stale={stale} (index={i}, object={c})");
        }

        return stale;
    }
}
