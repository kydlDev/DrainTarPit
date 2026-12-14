using System;
using System.Reflection;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// <summary>Small helpers of the hand pump (split out of PumpController, release gate G04).</summary>
internal static class PumpUtil
{
    private static readonly MethodInfo MTakeInput = AccessTools.Method(typeof(Player), "TakeInput");

    internal static bool InputAllowed(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpUtil.InputAllowed", 2d, $"PumpUtil.InputAllowed(p={p})");
        }

        if (p == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpUtil.InputAllowed:266", 2d,
                    $"PumpUtil.InputAllowed: returns false (line 266) - inputs (p={p})");
            }

            return false;
        }

        if (MTakeInput == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpUtil.InputAllowed:267", 2d,
                    $"PumpUtil.InputAllowed: returns true (line 267) - inputs (p={p})");
            }

            return true;
        }

        try
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpUtil.InputAllowed:46", 2d,
                    $"PumpUtil.InputAllowed: returns (bool)MTakeInput.Invoke(p, null) (line 46) - inputs (p={p})");
            }

            return (bool)MTakeInput.Invoke(p, null);
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"PumpUtil.InputAllowed: returns true (line 268) - {ex.GetType().FullName}: {ex.Message} while " +
                $"asking the player for input permission");
            return true;
        }
    }

    internal static Transform FindDeep(Transform root, string n)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpUtil.FindDeep(root={root}, n={n})");
        }

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == n)
            {
                Transform findDeep = t;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"PumpUtil.FindDeep: returns {findDeep} (line 445)");
                }

                return findDeep;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PumpUtil.FindDeep: returns null (line 446) - inputs (root={root}, n={n})");
            }

            return null;
        }
    }
}
