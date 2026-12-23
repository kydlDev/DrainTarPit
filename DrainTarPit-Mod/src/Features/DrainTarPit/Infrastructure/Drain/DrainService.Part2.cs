// DrainService.Part2.cs - more members of DrainService (class split: no class over 500 lines)

using System;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Effects;
using DrainTarPit.Pump;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Drain;

internal static partial class DrainService
{
    /// The pump's ZDO carries what the pump is moving, so every client that sees the pump colours the slug and the pour
    /// the same way.
    private static void MarkLiquid(ZNetView pumpView, PumpLiquid liquid)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.MarkLiquid", LogSeconds, $"Check.MarkLiquid(pumpView={pumpView}, liquid={liquid})");
        }

        if (pumpView == null || !pumpView.IsValid() || !pumpView.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.MarkLiquid:171", LogSeconds,
                    $"Check.MarkLiquid: returns (line 171) - inputs (pumpView={pumpView}, liquid={liquid})");
            }

            return;
        }

        ZDO zdo = pumpView.GetZDO();
        if (zdo != null && zdo.GetInt(PumpZdo.Liquid) != (int)liquid)
        {
            zdo.Set(PumpZdo.Liquid, (int)liquid);
        }
    }

    /// Called on the pumping client with the volume that really came out of the source. The pump only moves the LIQUID
    /// - Tar items, meat or anything else lying in the pit is never touched. The liquid pours out of the outlet pipe /
    /// nozzle (stream, splashes, puddle, sound) and, for tar, is deposited where the stream lands NOT now but when the
    /// slug of this stroke has travelled through the hoses and reaches the nozzle (PumpFx.PourWhenArrives); the pit
    /// owner's answer only says how much came out. The pour is also written to the pump's ZDO (counter + position +
    /// volume) right away, so every other client that has the pump loaded shows it too, lined up with its own copy of
    /// the slug (PumpObserver.Update). With WaterAndTarPools the liquid is deposited into a real pool where the stream
    /// lands (PoolHooks.Deposit).
    internal static void Poured(ZNetView pumpView, Vector3 nozzleTip, float volume, PumpLiquid liquid = PumpLiquid.Tar)
    {
        if (volume <= 0f)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.Poured:184", LogSeconds,
                    $"Check.Poured: returns (line 184) - inputs (pumpView={pumpView}, nozzleTip={nozzleTip}, " +
                    $"volume={volume}, liquid={liquid})");
            }

            return;
        }

        DtpPiece piece = pumpView != null && pumpView.IsValid() ? pumpView.GetComponent<DtpPiece>() : null;
        Vector3 dir = NozzleDirection(piece);

        // start the spurt in FRONT of the nozzle's open end (the stretched droplets trail back along the stream)
        Vector3 at = nozzleTip + dir * 0.2f;
        PumpFx.PourWhenArrives(piece, at, dir, volume, DepositAction(at, dir, volume, liquid), liquid);
        if (pumpView == null || !pumpView.IsValid())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.Poured:199", LogSeconds,
                    $"Check.Poured: returns (line 199) - inputs (pumpView={pumpView}, nozzleTip={nozzleTip}, " +
                    $"volume={volume}, liquid={liquid})");
            }

            return;
        }

        if (!pumpView.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.Poured:200", LogSeconds,
                    $"Check.Poured: returns (line 200) - inputs (pumpView={pumpView}, nozzleTip={nozzleTip}, " +
                    $"volume={volume}, liquid={liquid})");
            }

            return;
        } // someone else took over the pump meanwhile; they cannot hear this stroke

        ZDO zdo = pumpView.GetZDO();
        zdo.Set(PumpZdo.Liquid, (int)liquid);
        zdo.Set(PumpZdo.Nozzle, at);
        zdo.Set(PumpZdo.NozzleDir, dir);
        zdo.Set(PumpZdo.SplashVol, volume);
        zdo.Set(PumpZdo.SplashSeq, zdo.GetInt(PumpZdo.SplashSeq) + 1);
    }

    /// The direction the nozzle at the end of the pump's outlet chain points (down when it cannot be found).
    private static Vector3 NozzleDirection(DtpPiece piece)
    {
        Vector3 dir = Vector3.down; // fallback when the nozzle cannot be found
        if (piece != null)
        {
            ChainResult outlet = HoseNetwork.Trace(piece, "outlet", DtpKind.Nozzle);
            if (outlet.Ok && outlet.Terminal != null)
            {
                dir = outlet.Terminal.NozzleDir;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.NozzleDirection", LogSeconds, $"Check.NozzleDirection: returns {dir} (piece={piece})");
        }

        return dir;
    }

    /// The liquid lands where the stream lands and fills the hole / basin / moat there (T-069: only with
    /// WaterAndTarPools, PoolHooks.Deposit); without it the liquid just pours out visually (null).
    private static Action DepositAction(Vector3 at, Vector3 dir, float volume, PumpLiquid liquid)
    {
        Action deposit = null;
        if (PoolHooks.Deposit != null && (liquid == PumpLiquid.Tar || liquid == PumpLiquid.Water))
        {
            deposit = () => PoolHooks.Deposit(at, dir, volume, liquid);
        }
        else
        {
            ModLog.Verbose("Pour: " + volume.ToString("0.00") + " m3 of " + liquid + " pours out visually only (" +
                           (PoolHooks.Deposit == null ? "WaterAndTarPools not installed" : "nothing to deposit") + ")");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.DepositAction", LogSeconds,
                $"Check.DepositAction: returns {(deposit == null ? "none" : "deposit")} (volume={volume}, " +
                $"liquid={liquid})");
        }

        return deposit;
    }
}
