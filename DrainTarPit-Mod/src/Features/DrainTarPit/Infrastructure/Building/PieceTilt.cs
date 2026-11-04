using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Building;

/// <summary>
/// Vertical rotation for DTP build pieces. Vanilla only yaws the placement ghost:
///   Player.UpdatePlacementGhost: rot = Quaternion.Euler(0, m_placeRotationDegrees * m_placeRotation, 0)
/// That single quaternion drives the ghost transform, the manual snap offsets and (via TryPlacePiece, which reads
/// the ghost's transform) the final placement, and the full quaternion is stored in the ZDO.
///
///  - Transpiler: that Euler call becomes PieceTilt.Euler(), which adds pitch (X) and roll (Z) while a DTP_ piece
///    is the held ghost. Quaternion.Euler order is Y*X*Z, so pitch tilts the piece up/down relative to its facing
///    and roll spins it around its own forward (hose) axis.
///  - UpdatePlacement postfix: while the tilt modifier is held, the scroll step vanilla applied to yaw is undone
///    and applied to pitch (or roll with the extra modifier) instead.
/// Keyboard/mouse only; gamepad keeps yaw rotation.
/// </summary>
internal static class PieceTilt
{
    public static float Pitch;
    public static float Roll;
    public static bool GhostIsDtp;

    static readonly FieldInfo GhostField = AccessTools.Field(typeof(Player), "m_placementGhost");
    static readonly FieldInfo PlaceRotField = AccessTools.Field(typeof(Player), "m_placeRotation");

    public static bool IsDtpGhost(Player p)
    {
        var ghost = GhostField.GetValue(p) as GameObject;
        return ghost != null && ghost.name.StartsWith("DTP_");
    }

    public static int GetPlaceRotation(Player p) { return (int)PlaceRotField.GetValue(p); }

    /// Replacement for Quaternion.Euler(x, y, z) inside UpdatePlacementGhost.
    public static Quaternion Euler(float x, float y, float z)
    {
        if (!GhostIsDtp) return Quaternion.Euler(x, y, z);
        return Quaternion.Euler(x + Pitch, y, z + Roll);
    }

    public static void HandleInput(Player p, bool takeInput, int rotationBefore)
    {
        var input = UnityInput.Current;
        if (!takeInput || !ModSettings.BuildingOn || !IsDtpGhost(p))
        {
            if (input.GetKeyDown(ModSettings.TiltResetKey.Value) || input.GetKeyDown(ModSettings.RollKey.Value))
                ModLog.Verbose("PieceTilt: " + ModSettings.TiltResetKey.Value + " / " + ModSettings.RollKey.Value + " pressed, ignored (no DTP piece is being placed)");
            return;
        }

        if (input.GetKeyDown(ModSettings.TiltResetKey.Value))
        {
            Pitch = 0f; Roll = 0f;
            Show(p);
            return;
        }
        if (!input.GetKey(ModSettings.TiltKey.Value)) return;

        int now = GetPlaceRotation(p);
        if (now == rotationBefore) return;
        PlaceRotField.SetValue(p, rotationBefore);                 // undo vanilla's yaw step
        int dir = now > rotationBefore ? 1 : -1;
        float step = ModSettings.TiltStep.Value;

        if (input.GetKey(ModSettings.RollKey.Value)) Roll = Mathf.Repeat(Roll + dir * step, 360f);
        else Pitch = Mathf.Repeat(Pitch + dir * step, 360f);
        Show(p);
    }

    static void Show(Player p)
    {
        p.Message(MessageHud.MessageType.TopLeft, Loc.T("dtp_tilt_hud", Mathf.RoundToInt(Pitch).ToString(), Mathf.RoundToInt(Roll).ToString()));
    }

    static GameObject _lastGhost;
    /// Tilt belongs to the piece being placed: it is cleared when the ghost changes (other piece, hammer put away).
    public static void TrackGhost(Player p)
    {
        var g = GhostField.GetValue(p) as GameObject;
        if (g == _lastGhost) return;
        _lastGhost = g;
        Pitch = 0f; Roll = 0f;
    }

    public static string HelpText()
    {
        return "\n\n" + Loc.Token("dtp_tilt_help");     // key names are filled in when the tokens are registered (Loc.Register)
    }
}
