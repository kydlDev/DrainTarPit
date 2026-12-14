// PieceUnlockPatches.cs - Build menu visibility of the mod's pieces: tar unlocks the pipes, iron the pump (see

using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Core;
using HarmonyLib;
using KydlCore.Common;

namespace DrainTarPit.Building;

/// <summary>
///     Build menu visibility of the mod's pieces: tar unlocks the pipes, iron the pump (see
///     <see cref="PieceUnlock" />).
/// </summary>
[HarmonyPatch(typeof(Player), nameof(Player.HaveRequirements), typeof(Piece), typeof(Player.RequirementMode))]
[SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed",
    Justification = "Harmony patch methods and Unity messages are found by name or attribute at runtime")]
internal static class Player_HaveRequirements_Unlock
{
    private const double Number2 = 2d;

    private static void Postfix(Player __instance, Piece piece, Player.RequirementMode mode, ref bool __result)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Player_HaveRequirements_Unlock.Postfix", Number2,
                $"Player_HaveRequirements_Unlock.Postfix(__instance={__instance}, piece={piece}, mode={mode}, " +
                $"__result={__result})");
        }

        if (mode != Player.RequirementMode.IsKnown || piece == null)
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Player_HaveRequirements_Unlock.Postfix:16", Number2,
                        $"Player_HaveRequirements_Unlock.Postfix: returns (line 16) - inputs " +
                        $"(__instance={__instance}, piece={piece}, mode={mode}, __result={__result})");
                }

                return;
            }
        }

        string name = piece.gameObject.name;
        bool ours = PieceUnlock.IsOurs(name);
        __result = PieceUnlockRules.KnownAnswer(__result, ModSettings.On, ours,
            ours && PieceUnlock.Open(__instance, name));
    }
}
