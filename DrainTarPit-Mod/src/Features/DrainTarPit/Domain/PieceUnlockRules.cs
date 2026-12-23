// PieceUnlockRules.cs - The pure rules of when the build menu shows the pipes and the pump (user, 2026-11-04: ...

using System;
using System.Collections.Generic;
using DrainTarPit.Core;

namespace DrainTarPit.Building;

/// <summary>
///     The pure rules of when the build menu shows the pipes and the pump (user, 2026-11-04: pipes only after tar has
///     been collected, the pump only after iron ingots). No game types, so unit tests prove them;
///     <see cref="PieceUnlock" /> feeds them with the game's state.
/// </summary>
internal static class PieceUnlockRules
{
    private const double LogSeconds = 2d;

    internal const string PipeMaterial = "Tar", PumpMaterial = "Iron";

    /// Unity's instance suffix removed. Expected outcome: "DTP_Pump_Manual" for "DTP_Pump_Manual(Clone)".
    internal static string Clean(string name)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("PieceUnlockRules.Clean", LogSeconds, $"PieceUnlockRules.Clean(name={name})");
        }

        {
            string cleanResult = name != null && name.EndsWith("(Clone)", StringComparison.Ordinal)
                ? name.Substring(0, name.Length - 7)
                : name;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("PieceUnlockRules.Clean:19", LogSeconds,
                    $"PieceUnlockRules.Clean: returns {cleanResult} (line 19)");
            }

            return cleanResult;
        }
    }

    /// Is this one of the registered pieces (prefab name, with or without "(Clone)")? Expected outcome: true for a
    /// registered piece.
    internal static bool IsOurs(IEnumerable<string> registered, string prefabName)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("PieceUnlockRules.IsOurs", LogSeconds,
                $"PieceUnlockRules.IsOurs(registered={registered}, prefabName={prefabName})");
        }

        if (registered == null || prefabName == null)
        {
            {
                if (RuleLog.IsOn())
                {
                    RuleLog.Every("PieceUnlockRules.IsOurs:28", LogSeconds,
                        $"PieceUnlockRules.IsOurs: returns false (line 28) - inputs (registered={registered}, " +
                        $"prefabName={prefabName})");
                }

                return false;
            }
        }

        string clean = Clean(prefabName);
        foreach (string r in registered)
        {
            if (string.Equals(r, clean, StringComparison.Ordinal))
            {
                {
                    if (RuleLog.IsOn())
                    {
                        RuleLog.Every("PieceUnlockRules.IsOurs:36", LogSeconds,
                            $"PieceUnlockRules.IsOurs: returns true (line 36) - inputs (registered={registered}, " +
                            $"prefabName={prefabName})");
                    }

                    return true;
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                RuleLog.Every("PieceUnlockRules.IsOurs:40", LogSeconds,
                    $"PieceUnlockRules.IsOurs: returns false (line 40) - inputs (registered={registered}, " +
                    $"prefabName={prefabName})");
            }

            return false;
        }
    }

    /// The item that unlocks a piece: the pump needs iron ingots, everything else tar. Expected outcome: "Iron" for the
    /// pump, else "Tar".
    internal static string Needs(string prefabName)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("PieceUnlockRules.Needs", LogSeconds, $"PieceUnlockRules.Needs(prefabName={prefabName})");
        }

        // Stryker disable once all : IndexOf and LastIndexOf are both >= 0 exactly when the text occurs (equivalent
        // mutant)
        return prefabName != null && prefabName.IndexOf("pump", StringComparison.OrdinalIgnoreCase) >= 0
            ? PumpMaterial
            : PipeMaterial;
    }

    /// The game asks "does the character know this piece?" (Player.HaveRequirements, IsKnown): the answer for one
    /// piece. Expected outcome: the game's own answer for foreign pieces or when the mod is off; for ours exactly "the
    /// unlocking item has been collected".
    internal static bool KnownAnswer(bool gameAnswer, bool modOn, bool isOurs, bool unlockItemCollected)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("PieceUnlockRules.KnownAnswer", LogSeconds,
                $"PieceUnlockRules.KnownAnswer(gameAnswer={gameAnswer}, modOn={modOn}, isOurs={isOurs}, " +
                $"unlockItemCollected={unlockItemCollected})");
        }

        if (!modOn || !isOurs)
        {
            {
                bool knownAnswer = gameAnswer;
                if (RuleLog.IsOn())
                {
                    RuleLog.Every("PieceUnlockRules.KnownAnswer:60", LogSeconds,
                        $"PieceUnlockRules.KnownAnswer: returns {knownAnswer} (line 60)");
                }

                return knownAnswer;
            }
        }

        {
            bool knownAnswerResult = unlockItemCollected;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("PieceUnlockRules.KnownAnswer:63", LogSeconds,
                    $"PieceUnlockRules.KnownAnswer: returns {knownAnswerResult} (line 63)");
            }

            return knownAnswerResult;
        }
    }
}
