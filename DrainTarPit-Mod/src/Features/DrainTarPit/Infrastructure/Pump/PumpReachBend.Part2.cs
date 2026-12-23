// PumpReachBend.Part2.cs - more members of PumpReachBend (class split: no class over 500 lines)

using System.Collections.Generic;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

internal static partial class PumpReachBend
{
    private static void Prune<T>(Dictionary<Animator, T> map, Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("HipRefState.Prune", LogSeconds, $"HipRefState.Prune(map={map}, p={p})");
        }

        if (map.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("HipRefState.Prune:209", LogSeconds,
                    $"HipRefState.Prune: returns (line 209) - inputs (map={map}, p={p})");
            }

            return;
        }

        var dead = new List<Animator>();
        foreach (KeyValuePair<Animator, T> kv in map)
        {
            if (kv.Key == null || (p != null && kv.Key.transform.IsChildOf(p.transform)))
            {
                dead.Add(kv.Key);
            }
        }

        foreach (Animator k in dead)
        {
            map.Remove(k);
        }
    }
}
