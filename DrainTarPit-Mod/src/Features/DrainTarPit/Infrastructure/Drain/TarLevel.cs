using System.Runtime.CompilerServices;
using KydlCore.Common;
using HarmonyLib;
using UnityEngine;

namespace DrainTarPit.Drain
{
    /// <summary>
    /// Why a player standing 4 m under the surface of a tar volume was not tarred (log: tarLevel=-10000, waterLevel=30, 'tracks you' on four volumes):
    /// every LiquidSurface that still tracks a character calls Character.SetLiquidLevel(surface, Tar) from its FixedUpdate, and the call just ASSIGNS
    /// m_tarLevel. With several tar volumes tracking the same player (overlapping vanilla pits, pump pools whose trigger still holds the player 18 m away),
    /// whichever surface updates LAST wins: a pool that has no tar there (TarPitHooks.Patch_GetSurface answers -10000 outside its grid, a drained pit answers
    /// its ground height) overwrote the real level of the pit the player was in. m_tarLevel stayed below the water level -> InTar = false, never Tared.
    ///
    /// Fix: within one physics step the highest tar level written by a surface UPDATE wins (a character is in the deepest tar around it).
    ///
    /// Exits are not updates: OnTriggerExit / OnDestroy (and TarPitTracking.PurgeStale, which replays them) send -10000 once the LAST tar volume let go of the
    /// character. Those always go through. (0.6.8 filtered them as well; the exit callback runs in the same physics step as the FixedUpdate that wrote the
    /// last level, so the reset was swallowed and m_tarLevel stayed on the old surface height after leaving the pit.) The two are told apart by a flag that
    /// is set while LiquidSurface.UpdateFloaters runs.
    /// </summary>
    internal static partial class TarLevel
    {
        sealed class Stamp { public float Time = -1f, WaterTime = -1f; public float Level = -10000f, WaterLevel = -10000f; }
        static readonly ConditionalWeakTable<Character, Stamp> Stamps = new();

        const float ExitLevel = -9999f;
        static bool _inUpdate;      // true while LiquidSurface.UpdateFloaters runs (its SetLiquidLevel calls are surface updates, not exits)
    }
}
