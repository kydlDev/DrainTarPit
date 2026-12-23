// PumpUtil.cs - Small helpers of the hand pump (split out of PumpController, release gate G04)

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
    private const double LogSeconds = 2d;

    private static readonly MethodInfo MTakeInput = AccessTools.Method(typeof(Player), "TakeInput");

    private static readonly FieldInfo FAttachPoint = AccessTools.Field(typeof(Player), "m_attachPoint");

    internal static bool InputAllowed(Player p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpUtil.InputAllowed", LogSeconds, $"PumpUtil.InputAllowed(p={p})");
        }

        if (p == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpUtil.InputAllowed:266", LogSeconds,
                    $"PumpUtil.InputAllowed: returns false (line 266) - inputs (p={p})");
            }

            return false;
        }

        if (MTakeInput == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpUtil.InputAllowed:267", LogSeconds,
                    $"PumpUtil.InputAllowed: returns true (line 267) - inputs (p={p})");
            }

            return true;
        }

        try
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpUtil.InputAllowed:46", LogSeconds,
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

    /// Shows a centre message to the player (nothing for no player or an empty text).
    internal static void Tell(Humanoid user, string msg)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpUtil.Tell", LogSeconds, $"PumpUtil.Tell(user={user}, msg={msg})");
        }

        if (user != null && !string.IsNullOrEmpty(msg))
        {
            user.Message(MessageHud.MessageType.Center, msg);
        }
    }

    /// The transform the player is attached to (the game's private m_attachPoint), null when there is none.
    internal static Transform AttachPointOf(Player p)
    {
        var point = FAttachPoint.GetValue(p) as Transform;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpUtil.AttachPointOf", LogSeconds, $"PumpUtil.AttachPointOf: p={p}, returns {point}");
        }

        return point;
    }

    /// Moves the player's hands onto the lever handle with the given weight; returns how far the arms fall short.
    internal static float ApplyIk(Player who, Transform handle, float weight)
    {
        float need = PumpHandIK.Apply(who, handle, weight);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpUtil.ApplyIk", LogSeconds,
                $"PumpUtil.ApplyIk: who={who}, handle={handle}, weight={weight}, returns {need}");
        }

        return need;
    }

    /// Gives the player's fingers and arms back to the animation.
    internal static void ReleaseIk(Player who)
    {
        PumpHandIK.Release(who);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpUtil.ReleaseIk", LogSeconds, $"PumpUtil.ReleaseIk: who={who}");
        }
    }

    internal static bool TryFindDeep(Transform root, string n, out Transform found)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpUtil.TryFindDeep(root={root}, n={n})");
        }

        found = null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == n)
            {
                found = t;
                break;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpUtil.TryFindDeep: returns {found != null} (found={found}, root={root}, n={n})");
        }

        return found != null;
    }
}
