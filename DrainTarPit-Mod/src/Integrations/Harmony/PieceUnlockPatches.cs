using HarmonyLib;

namespace DrainTarPit.Building;

/// <summary>Build menu visibility of the mod's pieces: tar unlocks the pipes, iron the pump (see <see cref="PieceUnlock" />).</summary>
[HarmonyPatch(typeof(Player), nameof(Player.HaveRequirements), typeof(Piece), typeof(Player.RequirementMode))]
internal static class Player_HaveRequirements_Unlock
{
    private static void Postfix(Player __instance, Piece piece, Player.RequirementMode mode, ref bool __result)
    {
        if (mode != Player.RequirementMode.IsKnown || piece == null)
        {
            return;
        }

        string name = piece.gameObject.name;
        bool ours = PieceUnlock.IsOurs(name);
        __result = PieceUnlockRules.KnownAnswer(__result, ModSettings.On, ours, ours && PieceUnlock.Open(__instance, name));
    }
}
