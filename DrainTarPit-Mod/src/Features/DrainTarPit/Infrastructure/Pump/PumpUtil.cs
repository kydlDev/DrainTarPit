// PumpUtil.cs - Small helpers of the hand pump (split out of PumpController, release gate G04)

using System;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// <summary>Small helpers of the hand pump (split out of PumpController, release gate G04).</summary>
[SuppressMessage("Major Code Smell", "S1168:Empty arrays and collections should be returned instead of null",
    Justification =
        "null means \"no value\" here and every caller tests for it; an empty array would hide the difference")]
internal static class PumpUtil
{
    private const double Number2 = 2d;

    private static readonly MethodInfo MTakeInput = AccessTools.Method(typeof(Player), "TakeInput");

    internal static bool InputAllowed(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpUtil.InputAllowed", Number2, $"PumpUtil.InputAllowed(p={p})");
        }

        if (p == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpUtil.InputAllowed:266", Number2,
                    $"PumpUtil.InputAllowed: returns false (line 266) - inputs (p={p})");
            }

            return false;
        }

        if (MTakeInput == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpUtil.InputAllowed:267", Number2,
                    $"PumpUtil.InputAllowed: returns true (line 267) - inputs (p={p})");
            }

            return true;
        }

        try
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpUtil.InputAllowed:46", Number2,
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
