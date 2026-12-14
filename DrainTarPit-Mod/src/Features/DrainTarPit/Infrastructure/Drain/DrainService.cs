// DrainService.cs - Stroke Result

using System;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Effects;
using DrainTarPit.Pump;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Drain;

internal sealed class StrokeResult
{
    internal bool Dry; // valid, but nothing within reach of the strainer (tar only: water never runs dry)
    internal PumpLiquid Liquid; // what this stroke moves (the liquid the strainer is locked to)
    internal string Message; // player-facing reason when !Valid or Dry
    internal Vector3 NozzleTip;

    internal bool
        SlugStarted; // the slug of this stroke is already shown (TarFlow.Stroke was called by DrainService.Stroke)

    internal bool Valid; // hose chains + liquid check passed (the stroke counts: animation, stamina)
    internal float Volume; // m3 requested from the source (estimate of what the owner removes)
}

/// Validates the pump's hose chains and performs the actual drain for one pump stroke. The liquid is decided by the
/// strainer: it is locked to tar or water when it is built (DtpPiece.Liquid) and the pipe system only ever moves that.
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S138:Functions should not have too many lines of code",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static class DrainService
{
    private const double Number2 = 2d;
    private const float Number0p01 = 0.01f;
    private const float Number0p05 = 0.05f;

    private static Check Evaluate(DtpPiece pump)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.Evaluate", Number2, $"Check.Evaluate(pump={pump})");
        }

        var c = new Check();
        c.Intake = HoseNetwork.Trace(pump, "intake", DtpKind.Strainer);
        c.Outlet = HoseNetwork.Trace(pump, "outlet", DtpKind.Nozzle);
        if (!c.Intake.Ok)
        {
            c.Problem = c.Intake.Reason;
            {
                Check evaluate = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.Evaluate:42", Number2, $"Check.Evaluate: returns {evaluate} (line 42)");
                }

                return evaluate;
            }
        }

        if (!c.Outlet.Ok)
        {
            c.Problem = c.Outlet.Reason;
            {
                Check evaluateResult = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.Evaluate:43", Number2, $"Check.Evaluate: returns {evaluateResult} (line 43)");
                }

                return evaluateResult;
            }
        }

        c.Strainer = c.Intake.Terminal;
        c.Tip = c.Strainer.StrainerTip;
        c.Nozzle = c.Outlet.Terminal.NozzleTip;

        c.Liquid = c.Strainer.Liquid;
        if (c.Liquid == PumpLiquid.None)
        {
            c.Liquid = Liquids.Detect(c.Tip);
            c.NeedsLock = c.Liquid != PumpLiquid.None;
        }

        if (c.Liquid == PumpLiquid.None)
        {
            c.Problem = Loc.T("dtp_err_not_in_liquid");
            {
                Check evaluateValue = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.Evaluate:55", Number2, $"Check.Evaluate: returns {evaluateValue} (line 55)");
                }

                return evaluateValue;
            }
        }

        {
            Check evaluate2 = c.Liquid == PumpLiquid.Water ? CheckWater(c) : CheckTar(c);
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.Evaluate:56", Number2, $"Check.Evaluate: returns {evaluate2} (line 56)");
            }

            return evaluate2;
        }
    }

    private static Check CheckTar(Check c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.CheckTar", Number2, $"Check.CheckTar(c={c})");
        }

        Vector3 at;
        if (!TarPits.TrySampleNear(c.Tip, ModSettings.StrainerSearchRadius.Value, out c.Pit, out c.Depth, out c.Surface,
                out at) || c.Depth < ModSettings.MinTarDepth.Value)
        {
            c.Problem = Loc.T("dtp_err_not_in_tar");
            {
                Check checkTar = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.CheckTar:64", Number2, $"Check.CheckTar: returns {checkTar} (line 64)");
                }

                return checkTar;
            }
        }

        if (c.Tip.y > c.Surface + ModSettings.StrainerReach.Value)
        {
            c.Problem = Loc.T("dtp_err_above_tar");
            {
                Check checkTarResult = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.CheckTar:65", Number2, $"Check.CheckTar: returns {checkTarResult} (line 65)");
                }

                return checkTarResult;
            }
        }

        c.Center = new Vector3(at.x, c.Tip.y, at.z); // pull from the deepest tar next to the tip

        LiquidVolume np;
        float nd, ns;
        // only when the tip is really BELOW the tar surface: a nozzle hanging above / beside a pit (the grid is a 2D
        // area, depth is read straight under the tip) is not in the tar
        if (TarPits.TrySample(c.Nozzle, out np, out nd, out ns) && nd >= ModSettings.MinTarDepth.Value &&
            c.Nozzle.y <= ns + Number0p05)
        {
            c.Problem = Loc.T("dtp_err_nozzle_in_tar");
            {
                Check checkTarValue = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.CheckTar:72", Number2, $"Check.CheckTar: returns {checkTarValue} (line 72)");
                }

                return checkTarValue;
            }
        }

        {
            Check checkTar2 = c;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.CheckTar:73", Number2, $"Check.CheckTar: returns {checkTar2} (line 73)");
            }

            return checkTar2;
        }
    }

    // Water comes from a water pool (a finite LiquidVolume this mod filled: c.Pit is set and the stroke is a normal
    // drain) or, when the tip is not in a pool, from the world's water plane, which cannot be lowered or emptied and
    // only has to be under the tip.
    private static Check CheckWater(Check c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.CheckWater", Number2, $"Check.CheckWater(c={c})");
        }

        if (!ModSettings.AllowWater.Value)
        {
            c.Problem = Loc.T("dtp_err_water_off");
            {
                Check checkWater = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.CheckWater:81", Number2, $"Check.CheckWater: returns {checkWater} (line 81)");
                }

                return checkWater;
            }
        }

        Vector3 at;
        if (TarPits.TrySampleNear(c.Tip, ModSettings.StrainerSearchRadius.Value, out c.Pit, out c.Depth, out c.Surface,
                out at, LiquidType.Water)
            && c.Depth >= ModSettings.MinTarDepth.Value && c.Tip.y <= c.Surface + ModSettings.StrainerReach.Value)
        {
            c.Center = new Vector3(at.x, c.Tip.y, at.z); // pull from the deepest water next to the tip
            LiquidVolume wp;
            float wd, ws;
            if (TarPits.TrySample(c.Nozzle, out wp, out wd, out ws, LiquidType.Water) &&
                wd >= ModSettings.MinTarDepth.Value && c.Nozzle.y <= ws + Number0p05)
            {
                c.Problem = Loc.T("dtp_err_nozzle_in_water");
                {
                    Check checkWaterResult = c;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Check.CheckWater:89", Number2,
                            $"Check.CheckWater: returns {checkWaterResult} (line 89)");
                    }

                    return checkWaterResult;
                }
            }

            float gd, gs;
            if (Liquids.WaterDepthAt(c.Nozzle, out gd, out gs) && c.Nozzle.y <= gs + Number0p05)
            {
                c.Problem = Loc.T("dtp_err_nozzle_in_water");
                {
                    Check checkWaterValue = c;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Check.CheckWater:91", Number2,
                            $"Check.CheckWater: returns {checkWaterValue} (line 91)");
                    }

                    return checkWaterValue;
                }
            }

            {
                Check checkWater2 = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.CheckWater:92", Number2, $"Check.CheckWater: returns {checkWater2} (line 92)");
                }

                return checkWater2;
            }
        }

        c.Pit = null;

        float depth, surface;
        if (!Liquids.WaterDepthAt(c.Tip, out depth, out surface))
        {
            c.Problem = Loc.T("dtp_err_not_in_water");
            {
                Check checkWater3 = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.CheckWater:97", Number2, $"Check.CheckWater: returns {checkWater3} (line 97)");
                }

                return checkWater3;
            }
        }

        if (c.Tip.y > surface + ModSettings.StrainerReach.Value)
        {
            c.Problem = Loc.T("dtp_err_above_water");
            {
                Check checkWater4 = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.CheckWater:98", Number2, $"Check.CheckWater: returns {checkWater4} (line 98)");
                }

                return checkWater4;
            }
        }

        c.Depth = depth;
        c.Surface = surface;
        c.Center = c.Tip;

        float nd, ns;
        if (Liquids.WaterDepthAt(c.Nozzle, out nd, out ns) && c.Nozzle.y <= ns + Number0p05)
        {
            c.Problem = Loc.T("dtp_err_nozzle_in_water");
            {
                Check checkWater5 = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.CheckWater:104", Number2,
                        $"Check.CheckWater: returns {checkWater5} (line 104)");
                }

                return checkWater5;
            }
        }

        {
            Check checkWater6 = c;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.CheckWater:105", Number2, $"Check.CheckWater: returns {checkWater6} (line 105)");
            }

            return checkWater6;
        }
    }

    /// Multi-line status shown in the pump hover text.
    internal static string Describe(DtpPiece pump)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Check.Describe(pump={pump})");
        }

        Check c = Evaluate(pump);
        var sb = new StringBuilder();
        sb.Append(c.Intake.Ok
            ? "<color=#9be28b>" + Loc.T("dtp_intake_ok") + "</color>"
            : "<color=#e8a05a>" + Loc.T("dtp_intake_bad", c.Intake.Reason) + "</color>");
        sb.Append('\n');
        sb.Append(c.Outlet.Ok
            ? "<color=#9be28b>" + Loc.T("dtp_outlet_ok") + "</color>"
            : "<color=#e8a05a>" + Loc.T("dtp_outlet_bad", c.Outlet.Reason) + "</color>");
        if (c.Intake.Ok && c.Outlet.Ok)
        {
            sb.Append('\n');
            sb.Append(c.Problem == null
                ? "<color=#9be28b>" + Loc.T("dtp_ready_liquid", Liquids.Name(c.Liquid)) + "</color>"
                : "<color=#e8a05a>" + c.Problem + "</color>");
        }

        {
            string toString = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Check.Describe: returns {toString} (line 124)");
            }

            return toString;
        }
    }

    internal static StrokeResult Stroke(DtpPiece pump, ZNetView pumpView)
    {
        var r = new StrokeResult();
        if (!ModSettings.DrainOn)
        {
            r.Message = Loc.T(ModSettings.On ? "dtp_drain_off" : "dtp_mod_off");
            ModLog.Verbose("Stroke refused: " +
                           (ModSettings.On ? "[Drain] Enable is off" : "[General] Enable Mod is off"));
            return r;
        } // T-068: inert

        Check c = Evaluate(pump);
        if (c.Problem != null)
        {
            r.Message = c.Problem;
            {
                StrokeResult strokeResult = r;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.Stroke:132", Number2, $"Check.Stroke: returns {strokeResult} (line 132)");
                }

                return strokeResult;
            }
        }

        r.Valid = true;
        r.NozzleTip = c.Nozzle;
        r.Liquid = c.Liquid;

        if (c.NeedsLock && c.Strainer != null)
        {
            c.Strainer.LockLiquid(c.Liquid); // the first real stroke fixes what this pipe system moves
        }

        MarkLiquid(pumpView, c.Liquid); // other clients tint the slug / pour with it
        if (c.Liquid == PumpLiquid.Water && c.Pit == null)
        {
            StrokeResult strokeValue = StrokeWater(pump, pumpView, c, r);
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.Stroke:139", Number2, $"Check.Stroke: returns {strokeValue} (line 139)");
            }

            return strokeValue;
        } // the sea: no pit to ask

        float radius = ModSettings.DrainRadius.Value;
        float avail = TarPitDrain.Available(c.Pit, c.Center, radius);
        if (avail < Number0p01)
        {
            r.Dry = true;
            r.Message = Loc.T("dtp_err_air");
            {
                StrokeResult stroke2 = r;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.Stroke:143", Number2, $"Check.Stroke: returns {stroke2} (line 143)");
                }

                return stroke2;
            }
        }

        r.Volume = Mathf.Min(ModSettings.VolumePerStroke.Value, avail);
        ZDOID pumpId = pumpView != null && pumpView.IsValid() ? pumpView.GetZDO().m_uid : ZDOID.None;
        // The slug of this stroke has to exist BEFORE the request goes out: when this machine also owns the pit (single
        // player, host) the owner's answer - Poured - comes back inside RequestDrain, and Poured lines the nozzle
        // effects up with this slug (TarFlow.ClaimArrival).
        TarFlow.Stroke(pump, true, c.Liquid);
        r.SlugStarted = true;
        TarPitDrain.RequestDrain(c.Pit, c.Center, radius, r.Volume, c.Nozzle,
            pumpId); // the pit owner answers -> TarPitDrain.OnDrained -> Poured
        {
            StrokeResult stroke3 = r;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.Stroke:152", Number2, $"Check.Stroke: returns {stroke3} (line 152)");
            }

            return stroke3;
        }
    }

    // The sea has no pit to ask: the source is the world's water plane and never runs dry, so the stroke pours its full
    // volume at once (the pour itself still waits for the slug to reach the nozzle, see Poured).
    private static StrokeResult StrokeWater(DtpPiece pump, ZNetView pumpView, Check c, StrokeResult r)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.StrokeWater", Number2,
                $"Check.StrokeWater(pump={pump}, pumpView={pumpView}, c={c}, r={r})");
        }

        r.Volume = ModSettings.VolumePerStroke.Value;
        TarFlow.Stroke(pump, true, PumpLiquid.Water);
        r.SlugStarted = true;
        Poured(pumpView, c.Nozzle, r.Volume, PumpLiquid.Water);
        {
            StrokeResult strokeWater = r;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.StrokeWater:164", Number2, $"Check.StrokeWater: returns {strokeWater} (line 164)");
            }

            return strokeWater;
        }
    }

    /// The pump's ZDO carries what the pump is moving, so every client that sees the pump colours the slug and the pour
    /// the same way.
    private static void MarkLiquid(ZNetView pumpView, PumpLiquid liquid)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.MarkLiquid", Number2, $"Check.MarkLiquid(pumpView={pumpView}, liquid={liquid})");
        }

        if (pumpView == null || !pumpView.IsValid() || !pumpView.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.MarkLiquid:171", Number2,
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
                ModLog.Every("Check.Poured:184", Number2,
                    $"Check.Poured: returns (line 184) - inputs (pumpView={pumpView}, nozzleTip={nozzleTip}, " +
                    $"volume={volume}, liquid={liquid})");
            }

            return;
        }

        Vector3 dir = Vector3.down; // fallback when the nozzle cannot be found
        DtpPiece piece = pumpView != null && pumpView.IsValid() ? pumpView.GetComponent<DtpPiece>() : null;
        if (piece != null)
        {
            ChainResult outlet = HoseNetwork.Trace(piece, "outlet", DtpKind.Nozzle);
            if (outlet.Ok && outlet.Terminal != null)
            {
                dir = outlet.Terminal.NozzleDir;
            }
        }

        // start the spurt in FRONT of the nozzle's open end (the stretched droplets trail back along the stream)
        Vector3 at = nozzleTip + dir * 0.2f;
        // the liquid lands where the stream lands and fills the hole / basin / moat there T-069: only with
        // WaterAndTarPools (PoolHooks.Deposit); without it the liquid just pours out visually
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

        PumpFx.PourWhenArrives(piece, at, dir, volume, deposit, liquid);
        if (pumpView == null || !pumpView.IsValid())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.Poured:199", Number2,
                    $"Check.Poured: returns (line 199) - inputs (pumpView={pumpView}, nozzleTip={nozzleTip}, " +
                    $"volume={volume}, liquid={liquid})");
            }

            return;
        }

        if (!pumpView.IsOwner())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.Poured:200", Number2,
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

    private sealed class Check
    {
        internal float Depth, Surface;
        internal ChainResult Intake, Outlet;

        internal PumpLiquid
            Liquid; // what the strainer is locked to - or, for a strainer that is not locked yet, what it sits in now

        internal bool NeedsLock; // not locked yet: the first real stroke locks it (Stroke, never the hover text)
        internal LiquidVolume Pit;
        internal string Problem; // null = all good
        internal DtpPiece Strainer;
        internal Vector3 Tip, Nozzle, Center;
    }
}
