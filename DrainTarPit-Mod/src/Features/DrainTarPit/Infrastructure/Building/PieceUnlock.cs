using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Building;

/// <summary>
/// When the character learns the pieces (user, 2026-11-04): the pipes (hoses, elbow, strainer, nozzle) once TAR has been collected,
/// the pump once IRON (ingots) has been collected. Until then they are not in the build menu; then the game's own "new piece"
/// popup shows (KydlCore PieceLearning). The game's default rule (all requirement materials known) is replaced for these pieces.
/// The rules themselves are <see cref="PieceUnlockRules" /> (unit-tested); this class feeds them with the game's state.
/// </summary>
internal static class PieceUnlock
{
    private static float _next;

    /// Is this one of the six pieces of the mod (prefab name as registered)? Expected outcome: true for a registered piece.
    internal static bool IsOurs(string prefabName)
    {
        return PieceUnlockRules.IsOurs(PieceRegistrar.Registered, prefabName);
    }

    /// May this character see / learn the piece yet? Expected outcome: true once the unlocking item has been discovered.
    internal static bool Open(Player p, string prefabName)
    {
        return PieceLearning.KnowsMaterial(p, PieceUnlockRules.Needs(PieceUnlockRules.Clean(prefabName)));
    }

    /// Plugin.Update, every 2 s: learns every piece whose unlocking item is known, with the game's popup. Expected outcome: the number of pieces learned now.
    internal static int Tick()
    {
        if (Time.time < _next)
        {
            return 0;
        }

        _next = Time.time + 2f;
        Player p = Player.m_localPlayer;
        if (p == null || !ModSettings.On)
        {
            return 0;
        }

        return LearnOpenPieces(p);
    }

    /// Learns every registered piece whose unlocking item is known (also used by the in-game test). Expected outcome: the number learned now.
    internal static int LearnOpenPieces(Player p)
    {
        int learned = 0;
        foreach (string name in PieceRegistrar.Registered)
        {
            if (Open(p, name) && PieceLearning.Learn(p, name))
            {
                learned++;
                ModLog.Info("PieceUnlock: " + name + " learned (" + PieceUnlockRules.Needs(name) + " has been collected)");
            }
        }

        return learned;
    }
}
