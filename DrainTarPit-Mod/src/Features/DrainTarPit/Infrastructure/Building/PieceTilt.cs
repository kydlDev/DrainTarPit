using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using DrainTarPit.Core;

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
/// Gamepad: the TiltPad / RollPad / TiltResetPad combos do the same as the keys.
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
        if (RuleLog.IsOn()) ModLog.Verbose($"PieceTilt.IsDtpGhost(p={p})");
        var ghost = GhostField.GetValue(p) as GameObject;
        { var returnedAt38 = ghost != null && ghost.name.StartsWith("DTP_"); if (RuleLog.IsOn()) ModLog.Verbose($"PieceTilt.IsDtpGhost: returns {returnedAt38} (line 38)"); return returnedAt38; }
    }

    public static int GetPlaceRotation(Player p) { return (int)PlaceRotField.GetValue(p); }

    /// Replacement for Quaternion.Euler(x, y, z) inside UpdatePlacementGhost.
    public static Quaternion Euler(float x, float y, float z)
    {
        if (RuleLog.IsOn()) ModLog.Every("PieceTilt.Euler", 2d, $"PieceTilt.Euler(x={x}, y={y}, z={z})");
        if (!GhostIsDtp) { var returnedAt47 = Quaternion.Euler(x, y, z); if (RuleLog.IsOn()) ModLog.Every("PieceTilt.Euler:47", 2d, $"PieceTilt.Euler: returns {returnedAt47} (line 47)"); return returnedAt47; }
        { var returnedAt48 = Quaternion.Euler(x + Pitch, y, z + Roll); if (RuleLog.IsOn()) ModLog.Every("PieceTilt.Euler:48", 2d, $"PieceTilt.Euler: returns {returnedAt48} (line 48)"); return returnedAt48; }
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

        if (input.GetKeyDown(ModSettings.TiltResetKey.Value) || ModSettings.TiltResetPad.Down())
        {
            Pitch = 0f; Roll = 0f;
            Show(p);
            { if (RuleLog.IsOn()) ModLog.Verbose($"PieceTilt.HandleInput: returns (line 65) - inputs (p={p}, takeInput={takeInput}, rotationBefore={rotationBefore})"); return; }
        }
        if (!input.GetKey(ModSettings.TiltKey.Value) && !ModSettings.TiltPad.Held()) { if (RuleLog.IsOn()) ModLog.Verbose($"PieceTilt.HandleInput: returns (line 67) - inputs (p={p}, takeInput={takeInput}, rotationBefore={rotationBefore})"); return; }

        int now = GetPlaceRotation(p);
        if (now == rotationBefore) { if (RuleLog.IsOn()) ModLog.Verbose($"PieceTilt.HandleInput: returns (line 70) - inputs (p={p}, takeInput={takeInput}, rotationBefore={rotationBefore})"); return; }
        PlaceRotField.SetValue(p, rotationBefore);                 // undo vanilla's yaw step
        int dir = now > rotationBefore ? 1 : -1;
        float step = ModSettings.TiltStep.Value;

        if (input.GetKey(ModSettings.RollKey.Value) || ModSettings.RollPad.Held()) Roll = Mathf.Repeat(Roll + dir * step, 360f);
        else Pitch = Mathf.Repeat(Pitch + dir * step, 360f);
        Show(p);
    }

    static void Show(Player p)
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"PieceTilt.Show(p={p})");
        p.Message(MessageHud.MessageType.TopLeft, Loc.T("dtp_tilt_hud", Mathf.RoundToInt(Pitch).ToString(), Mathf.RoundToInt(Roll).ToString()));
    }

    static GameObject _lastGhost;
    /// Tilt belongs to the piece being placed: it is cleared when the ghost changes (other piece, hammer put away).
    public static void TrackGhost(Player p)
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"PieceTilt.TrackGhost(p={p})");
        var g = GhostField.GetValue(p) as GameObject;
        if (g == _lastGhost) { if (RuleLog.IsOn()) ModLog.Verbose($"PieceTilt.TrackGhost: returns (line 92) - inputs (p={p})"); return; }
        _lastGhost = g;
        Pitch = 0f; Roll = 0f;
    }

    public static string HelpText()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"PieceTilt.HelpText: tilt key={ModSettings.TiltKey.Value}");
        { var returnedAt100 = "\n\n" + Loc.Token("dtp_tilt_help"); if (RuleLog.IsOn()) ModLog.Verbose($"PieceTilt.HelpText: returns {returnedAt100} (line 100)"); return returnedAt100; }     // key names are filled in when the tokens are registered (Loc.Register)
    }
}
