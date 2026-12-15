// PumpStroke.cs - One pump stroke (split out of PumpController, release gate G04): stamina, hose + pit ...

using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Drain;
using DrainTarPit.Effects;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Pump;

/// <summary>
///     One pump stroke (split out of PumpController, release gate G04): stamina, hose + pit check, the tar request, the
///     counter and the effects.
/// </summary>
internal static class PumpStroke
{
    /// <summary>
    ///     false = nothing happened (no stamina / invalid setup, the reason is shown); lastDry is set by the stroke
    ///     that was made.
    /// </summary>
    internal static bool Try(DtpPiece piece, ZNetView nview, Transform fxPoint, Humanoid user,
        PumpFx.StrokeTiming soundTiming, ref bool lastDry)
    {
        bool usable = SetupUsable(piece, nview);
        if (!usable)
        {
            ModLog.Verbose($"Pump: stroke not validated (piece={piece != null}, view={nview != null})");
            return !usable;
        } // nothing to validate (should not happen): goes ahead

        var player = user as Player;
        float cost = ModSettings.StaminaPerStroke.Value;
        if (TooTired(player, cost))
        {
            PumpController.Tell(user, Loc.T("dtp_msg_tired"));
            ModLog.Verbose($"Pump: stroke refused, not enough stamina (cost={cost})");
            return player.HaveStamina(cost);
        }

        if (!nview.IsOwner())
        {
            nview.ClaimOwnership(); // the stroke counter + nozzle pour live in the pump's ZDO
        }

        StrokeResult r = DrainService.Stroke(piece, nview);
        lastDry = false;
        if (!r.Valid)
        {
            PumpController.Tell(user, r.Message);
            ModLog.Verbose("Pump: stroke refused: " + r.Message);
            return r.Valid;
        }

        CountStroke(piece, nview, fxPoint, user, soundTiming, r);
        lastDry = r.Dry;
        ModLog.Verbose("Pump: stroke counted (" + (r.Dry ? "dry" : "takes liquid") + "), sound " + soundTiming);
        return r.Valid;
    }

    private static bool SetupUsable(DtpPiece piece, ZNetView nview)
    {
        bool usable = piece != null && nview != null && nview.IsValid();
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpStroke.SetupUsable: returns {usable} (piece={piece != null}, view={nview != null})");
        }

        return usable;
    }

    private static bool TooTired(Player player, float cost)
    {
        bool tired = player != null && cost > 0f && !player.HaveStamina(cost);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpStroke.TooTired: returns {tired} (player={player != null}, cost={cost})");
        }

        return tired;
    }

    /// A stroke that went through: stamina is paid, the counter is raised, the sound and slug are shown.
    private static void CountStroke(DtpPiece piece, ZNetView nview, Transform fxPoint, Humanoid user,
        PumpFx.StrokeTiming soundTiming, StrokeResult r)
    {
        var player = user as Player;
        float cost = ModSettings.StaminaPerStroke.Value;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PumpStroke.CountStroke: cost={cost}, dry={r.Dry}, slug started={r.SlugStarted}");
        }

        if (player != null && cost > 0f)
        {
            player.UseStamina(cost);
        }

        ZDO zdo = nview.GetZDO();
        if (zdo != null)
        {
            zdo.Set(PumpZdo.Strokes, zdo.GetInt(PumpZdo.Strokes) + 1);
        }

        PumpFx.Stroke(fxPoint, soundTiming);
        if (!r.SlugStarted)
        {
            // dry stroke: the slug is shown, no pour follows it (a stroke that takes tar started its slug in
            // DrainService.Stroke)
            TarFlow.Stroke(piece, false);
        }

        if (r.Dry)
        {
            PumpController.Tell(user, r.Message);
        }
    }
}
