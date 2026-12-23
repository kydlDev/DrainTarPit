// DrainService.cs - Stroke Result

using System.Text;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Effects;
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
internal static partial class DrainService
{
    private const double LogSeconds = 2d;
    private const float MinVolume = 0.01f;
    private const float SurfaceSlack = 0.05f;

    private static Check Evaluate(DtpPiece pump)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.Evaluate", LogSeconds, $"Check.Evaluate(pump={pump})");
        }

        var c = new Check();
        c.Intake = HoseNetwork.Trace(pump, "intake", DtpKind.Strainer);
        c.Outlet = HoseNetwork.Trace(pump, "outlet", DtpKind.Nozzle);
        string traceProblem = TraceProblem(c);
        if (traceProblem != null)
        {
            c.Problem = traceProblem;
            {
                Check evaluate = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.Evaluate:42", LogSeconds, $"Check.Evaluate: returns {evaluate} (line 42)");
                }

                return evaluate;
            }
        }

        c.Strainer = c.Intake.Terminal;
        c.Tip = c.Strainer.StrainerTip;
        c.Nozzle = c.Outlet.Terminal.NozzleTip;

        DetectLiquid(c);
        if (c.Liquid == PumpLiquid.None)
        {
            c.Problem = Loc.T("dtp_err_not_in_liquid");
            {
                Check evaluateValue = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.Evaluate:55", LogSeconds, $"Check.Evaluate: returns {evaluateValue} (line 55)");
                }

                return evaluateValue;
            }
        }

        {
            Check evaluate2 = c.Liquid == PumpLiquid.Water ? CheckWater(c) : CheckTar(c);
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.Evaluate:56", LogSeconds, $"Check.Evaluate: returns {evaluate2} (line 56)");
            }

            return evaluate2;
        }
    }

    /// Why the hose network cannot work (the intake first, then the outlet), or null when both traces are fine.
    private static string TraceProblem(Check c)
    {
        string problem = null;
        if (!c.Intake.Ok)
        {
            problem = c.Intake.Reason;
        }
        else if (!c.Outlet.Ok)
        {
            problem = c.Outlet.Reason;
        }
        else
        {
            // both traces are fine
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.TraceProblem", LogSeconds, $"Check.TraceProblem: returns {problem ?? "none"}");
        }

        return problem;
    }

    /// The liquid under the tip: the strainer's own (locked) liquid, else what the tip is sitting in (then the pump
    /// locks to it).
    private static void DetectLiquid(Check c)
    {
        c.Liquid = c.Strainer.Liquid;
        if (c.Liquid == PumpLiquid.None)
        {
            c.Liquid = Liquids.Detect(c.Tip);
            c.NeedsLock = c.Liquid != PumpLiquid.None;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.DetectLiquid", LogSeconds,
                $"Check.DetectLiquid: liquid={c.Liquid}, needsLock={c.NeedsLock}");
        }
    }

    /// Expected outcome: true when the tip is within reach of a tar pit deep enough to pump (fills Pit, Depth, Surface
    /// and the sampled point).
    private static bool TipInTar(Check c, out Vector3 at)
    {
        bool inTar = TarPits.TrySampleNear(c.Tip, ModSettings.StrainerSearchRadius.Value, out c.Pit, out c.Depth,
            out c.Surface, out at);
        bool deepEnough = inTar && c.Depth >= ModSettings.MinTarDepth.Value;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.TipInTar", LogSeconds, $"Check.TipInTar: returns {deepEnough} (depth={c.Depth})");
        }

        return deepEnough;
    }

    /// Expected outcome: true when the nozzle hangs BELOW the tar surface of a deep enough pit (it would pump tar back
    /// into the tar).
    private static bool NozzleInTar(Check c)
    {
        LiquidVolume np;
        float nd, ns;
        bool inTar = TarPits.TrySample(c.Nozzle, out np, out nd, out ns) && nd >= ModSettings.MinTarDepth.Value &&
                     c.Nozzle.y <= ns + SurfaceSlack;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.NozzleInTar", LogSeconds, $"Check.NozzleInTar: returns {inTar} (nozzle={c.Nozzle})");
        }

        return inTar;
    }

    private static Check CheckTar(Check c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.CheckTar", LogSeconds, $"Check.CheckTar(c={c})");
        }

        Vector3 at;
        if (!TipInTar(c, out at))
        {
            c.Problem = Loc.T("dtp_err_not_in_tar");
            {
                Check checkTar = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.CheckTar:64", LogSeconds, $"Check.CheckTar: returns {checkTar} (line 64)");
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
                    ModLog.Every("Check.CheckTar:65", LogSeconds, $"Check.CheckTar: returns {checkTarResult} (line " +
                                                                  $"65)");
                }

                return checkTarResult;
            }
        }

        c.Center = new Vector3(at.x, c.Tip.y, at.z); // pull from the deepest tar next to the tip

        // only when the tip is really BELOW the tar surface: a nozzle hanging above / beside a pit (the grid is a 2D
        // area, depth is read straight under the tip) is not in the tar
        if (NozzleInTar(c))
        {
            c.Problem = Loc.T("dtp_err_nozzle_in_tar");
            {
                Check checkTarValue = c;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Check.CheckTar:72", LogSeconds, $"Check.CheckTar: returns {checkTarValue} (line 72)");
                }

                return checkTarValue;
            }
        }

        {
            Check checkTar2 = c;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Check.CheckTar:73", LogSeconds, $"Check.CheckTar: returns {checkTar2} (line 73)");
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
            ModLog.Every("Check.CheckWater", LogSeconds, $"Check.CheckWater(c={c})");
        }

        if (!ModSettings.AllowWater.Value)
        {
            c.Problem = Loc.T("dtp_err_water_off");
        }
        else if (TipInWaterPool(c))
        {
            if (NozzleInPoolWater(c) || NozzleInWorldWater(c))
            {
                c.Problem = Loc.T("dtp_err_nozzle_in_water");
            }
        }
        else
        {
            CheckWorldWater(c);
        }

        Check checkWater = c;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.CheckWater:81", LogSeconds,
                $"Check.CheckWater: returns {checkWater} (problem={c.Problem}, pool={c.Pit})");
        }

        return checkWater;
    }

    /// The tip is in a water pool this mod filled and near enough to its surface: pull from its deepest water.
    private static bool TipInWaterPool(Check c)
    {
        Vector3 at;
        bool inPool = TarPits.TrySampleNear(c.Tip, ModSettings.StrainerSearchRadius.Value, out c.Pit, out c.Depth,
                          out c.Surface, out at, LiquidType.Water)
                      && c.Depth >= ModSettings.MinTarDepth.Value &&
                      c.Tip.y <= c.Surface + ModSettings.StrainerReach.Value;
        if (inPool)
        {
            c.Center = new Vector3(at.x, c.Tip.y, at.z);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.TipInWaterPool", LogSeconds,
                $"Check.TipInWaterPool: returns {inPool} (tip={c.Tip}, depth={c.Depth}, surface={c.Surface})");
        }

        return inPool;
    }

    private static bool NozzleInPoolWater(Check c)
    {
        LiquidVolume wp;
        float wd, ws;
        bool inWater = TarPits.TrySample(c.Nozzle, out wp, out wd, out ws, LiquidType.Water) &&
                       wd >= ModSettings.MinTarDepth.Value && c.Nozzle.y <= ws + SurfaceSlack;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.NozzleInPoolWater", LogSeconds,
                $"Check.NozzleInPoolWater: returns {inWater} (nozzle={c.Nozzle}, depth={wd}, surface={ws})");
        }

        return inWater;
    }

    private static bool NozzleInWorldWater(Check c)
    {
        float gd, gs;
        bool inWater = Liquids.WaterDepthAt(c.Nozzle, out gd, out gs) && c.Nozzle.y <= gs + SurfaceSlack;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.NozzleInWorldWater", LogSeconds,
                $"Check.NozzleInWorldWater: returns {inWater} (nozzle={c.Nozzle}, depth={gd}, surface={gs})");
        }

        return inWater;
    }

    /// The tip is not in a pool: the world's water plane has to be under it (and the nozzle must not be in water).
    private static void CheckWorldWater(Check c)
    {
        c.Pit = null;
        float depth, surface;
        if (!Liquids.WaterDepthAt(c.Tip, out depth, out surface))
        {
            c.Problem = Loc.T("dtp_err_not_in_water");
        }
        else if (c.Tip.y > surface + ModSettings.StrainerReach.Value)
        {
            c.Problem = Loc.T("dtp_err_above_water");
        }
        else
        {
            c.Depth = depth;
            c.Surface = surface;
            c.Center = c.Tip;
            if (NozzleInWorldWater(c))
            {
                c.Problem = Loc.T("dtp_err_nozzle_in_water");
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.CheckWorldWater", LogSeconds,
                $"Check.CheckWorldWater: problem={c.Problem}, tip={c.Tip}, depth={depth}, surface={surface}");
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
        Check c = null;
        if (!ModSettings.DrainOn)
        {
            r.Message = Loc.T(ModSettings.On ? "dtp_drain_off" : "dtp_mod_off");
            ModLog.Verbose("Stroke refused: " +
                           (ModSettings.On ? "[Drain] Enable is off" : "[General] Enable Mod is off"));
        } // T-068: inert
        else
        {
            c = Evaluate(pump);
            if (c.Problem != null)
            {
                r.Message = c.Problem;
            }
        }

        StrokeResult result = c != null && c.Problem == null ? StrokeChecked(pump, pumpView, c, r) : r;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.Stroke:result", LogSeconds,
                $"Check.Stroke: returns {result} (valid={result.Valid}, message={result.Message})");
        }

        return result;
    }

    /// A stroke whose pipe system checked out: locks the liquid, then pours the sea at once or asks the pit's owner.
    private static StrokeResult StrokeChecked(DtpPiece pump, ZNetView pumpView, Check c, StrokeResult r)
    {
        r.Valid = true;
        r.NozzleTip = c.Nozzle;
        r.Liquid = c.Liquid;

        if (c.NeedsLock && c.Strainer != null)
        {
            c.Strainer.LockLiquid(c.Liquid); // the first real stroke fixes what this pipe system moves
        }

        MarkLiquid(pumpView, c.Liquid); // other clients tint the slug / pour with it
        StrokeResult result = r;
        if (c.Liquid == PumpLiquid.Water && c.Pit == null)
        {
            result = StrokeWater(pump, pumpView, c, r); // the sea: no pit to ask
        }
        else
        {
            float radius = ModSettings.DrainRadius.Value;
            float avail = TarPitDrain.Available(c.Pit, c.Center, radius);
            if (avail < MinVolume)
            {
                r.Dry = true;
                r.Message = Loc.T("dtp_err_air");
            }
            else
            {
                r.Volume = Mathf.Min(ModSettings.VolumePerStroke.Value, avail);
                ZDOID pumpId = pumpView != null && pumpView.IsValid() ? pumpView.GetZDO().m_uid : ZDOID.None;
                // The slug of this stroke has to exist BEFORE the request goes out: when this machine also owns the pit
                // (single player, host) the owner's answer - Poured - comes back inside RequestDrain, and Poured lines
                // the nozzle effects up with this slug (TarFlow.ClaimArrival).
                TarFlow.Stroke(pump, true, c.Liquid);
                r.SlugStarted = true;
                TarPitDrain.RequestDrain(c.Pit, c.Center, radius, r.Volume, c.Nozzle,
                    pumpId); // the pit owner answers -> TarPitDrain.OnDrained -> Poured
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.StrokeChecked", LogSeconds,
                $"Check.StrokeChecked: returns {result} (dry={r.Dry}, volume={r.Volume}, liquid={c.Liquid})");
        }

        return result;
    }

    // The sea has no pit to ask: the source is the world's water plane and never runs dry, so the stroke pours its full
    // volume at once (the pour itself still waits for the slug to reach the nozzle, see Poured).
    private static StrokeResult StrokeWater(DtpPiece pump, ZNetView pumpView, Check c, StrokeResult r)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Check.StrokeWater", LogSeconds,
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
                ModLog.Every("Check.StrokeWater:164", LogSeconds, $"Check.StrokeWater: returns {strokeWater} (line " +
                                                                  $"164)");
            }

            return strokeWater;
        }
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
