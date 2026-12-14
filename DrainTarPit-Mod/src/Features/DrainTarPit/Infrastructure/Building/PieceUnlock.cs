// PieceUnlock.cs - When the character learns the pieces (user, 2026-11-04): the pipes (hoses, elbow, ...

using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Building;

/// <summary>
///     When the character learns the pieces (user, 2026-11-04): the pipes (hoses, elbow, strainer, nozzle) once TAR has
///     been collected, the pump once IRON (ingots) has been collected. Until then they are not in the build menu; then
///     the game's own "new piece" popup shows (KydlCore PieceLearning). The game's default rule (all requirement
///     materials known) is replaced for these pieces. The rules themselves are <see cref="PieceUnlockRules" />
///     (unit-tested); this class feeds them with the game's state.
/// </summary>
internal static class PieceUnlock
{
    private const double Number2 = 2d;
    private const float Number22 = 2f;

    private static float _next;

    /// Is this one of the six pieces of the mod (prefab name as registered)? Expected outcome: true for a registered
    /// piece.
    internal static bool IsOurs(string prefabName)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PieceUnlock.IsOurs", Number2, $"PieceUnlock.IsOurs(prefabName={prefabName})");
        }

        {
            bool isOurs = PieceUnlockRules.IsOurs(PieceRegistrar.Registered, prefabName);
            if (RuleLog.IsOn())
            {
                ModLog.Every("PieceUnlock.IsOurs:21", Number2, $"PieceUnlock.IsOurs: returns {isOurs} (line 21)");
            }

            return isOurs;
        }
    }

    /// May this character see / learn the piece yet? Expected outcome: true once the unlocking item has been
    /// discovered.
    internal static bool Open(Player p, string prefabName)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PieceUnlock.Open", Number2, $"PieceUnlock.Open(p={p}, prefabName={prefabName})");
        }

        {
            bool knowsMaterial =
                PieceLearning.KnowsMaterial(p, PieceUnlockRules.Needs(PieceUnlockRules.Clean(prefabName)));
            if (RuleLog.IsOn())
            {
                ModLog.Every("PieceUnlock.Open:28", Number2, $"PieceUnlock.Open: returns {knowsMaterial} (line 28)");
            }

            return knowsMaterial;
        }
    }

    /// Plugin.Update, every 2 s: learns every piece whose unlocking item is known, with the game's popup. Expected
    /// outcome: the number of pieces learned now.
    internal static int Tick()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PieceUnlock.Tick", Number2,
                $"PieceUnlock.Tick: time={Time.time:0.0}, next check at {_next:0.0}");
        }

        if (Time.time < _next)
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PieceUnlock.Tick:37", Number2,
                        $"PieceUnlock.Tick: returns 0 (line 37) - next check at {_next:0.0}, time={Time.time:0.0}");
                }

                return 0;
            }
        }

        _next = Time.time + Number22;
        Player p = Player.m_localPlayer;
        if (p == null || !ModSettings.On)
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PieceUnlock.Tick:44", Number2,
                        $"PieceUnlock.Tick: returns 0 (line 44) - next check at {_next:0.0}, time={Time.time:0.0}");
                }

                return 0;
            }
        }

        {
            int tick = LearnOpenPieces(p);
            if (RuleLog.IsOn())
            {
                ModLog.Every("PieceUnlock.Tick:47", Number2, $"PieceUnlock.Tick: returns {tick} (line 47)");
            }

            return tick;
        }
    }

    /// Learns every registered piece whose unlocking item is known (also used by the in-game test). Expected outcome:
    /// the number learned now.
    internal static int LearnOpenPieces(Player p)
    {
        int learned = 0;
        foreach (string name in PieceRegistrar.Registered)
        {
            if (Open(p, name) && PieceLearning.Learn(p, name))
            {
                learned++;
                ModLog.Info("PieceUnlock: " + name + " learned (" + PieceUnlockRules.Needs(name) +
                            " has been collected)");
            }
        }

        {
            int learnOpenPieces = learned;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PieceUnlock.LearnOpenPieces:63", Number2,
                    $"PieceUnlock.LearnOpenPieces: returns {learnOpenPieces} (line 63)");
            }

            return learnOpenPieces;
        }
    }
}
