using System.Text;
using DrainTarPit.Building;
using DrainTarPit.Effects;
using KydlCore.Common;
using UnityEngine;
using DrainTarPit.Core;

namespace DrainTarPit.Drain;

internal sealed class StrokeResult
{
    public bool Valid;           // hose chains + liquid check passed (the stroke counts: animation, stamina)
    public bool Dry;             // valid, but nothing within reach of the strainer (tar only: water never runs dry)
    public bool SlugStarted;     // the slug of this stroke is already shown (TarFlow.Stroke was called by DrainService.Stroke)
    public float Volume;         // m3 requested from the source (estimate of what the owner removes)
    public string Message;       // player-facing reason when !Valid or Dry
    public Vector3 NozzleTip;
    public PumpLiquid Liquid;    // what this stroke moves (the liquid the strainer is locked to)
}

/// Validates the pump's hose chains and performs the actual drain for one pump stroke.
/// The liquid is decided by the strainer: it is locked to tar or water when it is built (DtpPiece.Liquid) and the pipe system only ever moves that.
internal static class DrainService
{
    sealed class Check
    {
        public ChainResult Intake, Outlet;
        public LiquidVolume Pit; public float Depth, Surface;
        public Vector3 Tip, Nozzle, Center;
        public DtpPiece Strainer;
        public PumpLiquid Liquid;       // what the strainer is locked to - or, for a strainer that is not locked yet, what it sits in now
        public bool NeedsLock;          // not locked yet: the first real stroke locks it (Stroke, never the hover text)
        public string Problem;          // null = all good
    }

    static Check Evaluate(DtpPiece pump)
    {
        if (RuleLog.IsOn()) ModLog.Every("Check.Evaluate", 2d, $"Check.Evaluate(pump={pump})");
        var c = new Check();
        c.Intake = HoseNetwork.Trace(pump, "intake", DtpKind.Strainer);
        c.Outlet = HoseNetwork.Trace(pump, "outlet", DtpKind.Nozzle);
        if (!c.Intake.Ok) { c.Problem = c.Intake.Reason; { var returnedAt42 = c; if (RuleLog.IsOn()) ModLog.Every("Check.Evaluate:42", 2d, $"Check.Evaluate: returns {returnedAt42} (line 42)"); return returnedAt42; } }
        if (!c.Outlet.Ok) { c.Problem = c.Outlet.Reason; { var returnedAt43 = c; if (RuleLog.IsOn()) ModLog.Every("Check.Evaluate:43", 2d, $"Check.Evaluate: returns {returnedAt43} (line 43)"); return returnedAt43; } }

        c.Strainer = c.Intake.Terminal;
        c.Tip = c.Strainer.StrainerTip;
        c.Nozzle = c.Outlet.Terminal.NozzleTip;

        c.Liquid = c.Strainer.Liquid;
        if (c.Liquid == PumpLiquid.None)
        {
            c.Liquid = Liquids.Detect(c.Tip);
            c.NeedsLock = c.Liquid != PumpLiquid.None;
        }
        if (c.Liquid == PumpLiquid.None) { c.Problem = Loc.T("dtp_err_not_in_liquid"); { var returnedAt55 = c; if (RuleLog.IsOn()) ModLog.Every("Check.Evaluate:55", 2d, $"Check.Evaluate: returns {returnedAt55} (line 55)"); return returnedAt55; } }
        { var returnedAt56 = c.Liquid == PumpLiquid.Water ? CheckWater(c) : CheckTar(c); if (RuleLog.IsOn()) ModLog.Every("Check.Evaluate:56", 2d, $"Check.Evaluate: returns {returnedAt56} (line 56)"); return returnedAt56; }
    }

    static Check CheckTar(Check c)
    {
        if (RuleLog.IsOn()) ModLog.Every("Check.CheckTar", 2d, $"Check.CheckTar(c={c})");
        Vector3 at;
        if (!TarPits.TrySampleNear(c.Tip, ModSettings.StrainerSearchRadius.Value, out c.Pit, out c.Depth, out c.Surface, out at) || c.Depth < ModSettings.MinTarDepth.Value)
        { c.Problem = Loc.T("dtp_err_not_in_tar"); { var returnedAt64 = c; if (RuleLog.IsOn()) ModLog.Every("Check.CheckTar:64", 2d, $"Check.CheckTar: returns {returnedAt64} (line 64)"); return returnedAt64; } }
        if (c.Tip.y > c.Surface + ModSettings.StrainerReach.Value) { c.Problem = Loc.T("dtp_err_above_tar"); { var returnedAt65 = c; if (RuleLog.IsOn()) ModLog.Every("Check.CheckTar:65", 2d, $"Check.CheckTar: returns {returnedAt65} (line 65)"); return returnedAt65; } }
        c.Center = new Vector3(at.x, c.Tip.y, at.z);        // pull from the deepest tar next to the tip

        LiquidVolume np; float nd, ns;
        // only when the tip is really BELOW the tar surface: a nozzle hanging above / beside a pit (the grid is a 2D area, depth is read
        // straight under the tip) is not in the tar
        if (TarPits.TrySample(c.Nozzle, out np, out nd, out ns) && nd >= ModSettings.MinTarDepth.Value && c.Nozzle.y <= ns + 0.05f)
        { c.Problem = Loc.T("dtp_err_nozzle_in_tar"); { var returnedAt72 = c; if (RuleLog.IsOn()) ModLog.Every("Check.CheckTar:72", 2d, $"Check.CheckTar: returns {returnedAt72} (line 72)"); return returnedAt72; } }
        { var returnedAt73 = c; if (RuleLog.IsOn()) ModLog.Every("Check.CheckTar:73", 2d, $"Check.CheckTar: returns {returnedAt73} (line 73)"); return returnedAt73; }
    }

    // Water comes from a water pool (a finite LiquidVolume this mod filled: c.Pit is set and the stroke is a normal drain) or, when the tip is not in a pool, from the
    // world's water plane, which cannot be lowered or emptied and only has to be under the tip.
    static Check CheckWater(Check c)
    {
        if (RuleLog.IsOn()) ModLog.Every("Check.CheckWater", 2d, $"Check.CheckWater(c={c})");
        if (!ModSettings.AllowWater.Value) { c.Problem = Loc.T("dtp_err_water_off"); { var returnedAt81 = c; if (RuleLog.IsOn()) ModLog.Every("Check.CheckWater:81", 2d, $"Check.CheckWater: returns {returnedAt81} (line 81)"); return returnedAt81; } }
        Vector3 at;
        if (TarPits.TrySampleNear(c.Tip, ModSettings.StrainerSearchRadius.Value, out c.Pit, out c.Depth, out c.Surface, out at, LiquidType.Water)
            && c.Depth >= ModSettings.MinTarDepth.Value && c.Tip.y <= c.Surface + ModSettings.StrainerReach.Value)
        {
            c.Center = new Vector3(at.x, c.Tip.y, at.z);        // pull from the deepest water next to the tip
            LiquidVolume wp; float wd, ws;
            if (TarPits.TrySample(c.Nozzle, out wp, out wd, out ws, LiquidType.Water) && wd >= ModSettings.MinTarDepth.Value && c.Nozzle.y <= ws + 0.05f)
            { c.Problem = Loc.T("dtp_err_nozzle_in_water"); { var returnedAt89 = c; if (RuleLog.IsOn()) ModLog.Every("Check.CheckWater:89", 2d, $"Check.CheckWater: returns {returnedAt89} (line 89)"); return returnedAt89; } }
            float gd, gs;
            if (Liquids.WaterDepthAt(c.Nozzle, out gd, out gs) && c.Nozzle.y <= gs + 0.05f) { c.Problem = Loc.T("dtp_err_nozzle_in_water"); { var returnedAt91 = c; if (RuleLog.IsOn()) ModLog.Every("Check.CheckWater:91", 2d, $"Check.CheckWater: returns {returnedAt91} (line 91)"); return returnedAt91; } }
            { var returnedAt92 = c; if (RuleLog.IsOn()) ModLog.Every("Check.CheckWater:92", 2d, $"Check.CheckWater: returns {returnedAt92} (line 92)"); return returnedAt92; }
        }
        c.Pit = null;

        float depth, surface;
        if (!Liquids.WaterDepthAt(c.Tip, out depth, out surface)) { c.Problem = Loc.T("dtp_err_not_in_water"); { var returnedAt97 = c; if (RuleLog.IsOn()) ModLog.Every("Check.CheckWater:97", 2d, $"Check.CheckWater: returns {returnedAt97} (line 97)"); return returnedAt97; } }
        if (c.Tip.y > surface + ModSettings.StrainerReach.Value) { c.Problem = Loc.T("dtp_err_above_water"); { var returnedAt98 = c; if (RuleLog.IsOn()) ModLog.Every("Check.CheckWater:98", 2d, $"Check.CheckWater: returns {returnedAt98} (line 98)"); return returnedAt98; } }
        c.Depth = depth; c.Surface = surface;
        c.Center = c.Tip;

        float nd, ns;
        if (Liquids.WaterDepthAt(c.Nozzle, out nd, out ns) && c.Nozzle.y <= ns + 0.05f)
        { c.Problem = Loc.T("dtp_err_nozzle_in_water"); { var returnedAt104 = c; if (RuleLog.IsOn()) ModLog.Every("Check.CheckWater:104", 2d, $"Check.CheckWater: returns {returnedAt104} (line 104)"); return returnedAt104; } }
        { var returnedAt105 = c; if (RuleLog.IsOn()) ModLog.Every("Check.CheckWater:105", 2d, $"Check.CheckWater: returns {returnedAt105} (line 105)"); return returnedAt105; }
    }

    /// Multi-line status shown in the pump hover text.
    public static string Describe(DtpPiece pump)
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"Check.Describe(pump={pump})");
        var c = Evaluate(pump);
        var sb = new StringBuilder();
        sb.Append(c.Intake.Ok ? "<color=#9be28b>" + Loc.T("dtp_intake_ok") + "</color>" : "<color=#e8a05a>" + Loc.T("dtp_intake_bad", c.Intake.Reason) + "</color>");
        sb.Append('\n');
        sb.Append(c.Outlet.Ok ? "<color=#9be28b>" + Loc.T("dtp_outlet_ok") + "</color>" : "<color=#e8a05a>" + Loc.T("dtp_outlet_bad", c.Outlet.Reason) + "</color>");
        if (c.Intake.Ok && c.Outlet.Ok)
        {
            sb.Append('\n');
            sb.Append(c.Problem == null
                ? "<color=#9be28b>" + Loc.T("dtp_ready_liquid", Liquids.Name(c.Liquid)) + "</color>"
                : "<color=#e8a05a>" + c.Problem + "</color>");
        }
        { var returnedAt124 = sb.ToString(); if (RuleLog.IsOn()) ModLog.Verbose($"Check.Describe: returns {returnedAt124} (line 124)"); return returnedAt124; }
    }

    public static StrokeResult Stroke(DtpPiece pump, ZNetView pumpView)
    {
        var r = new StrokeResult();
        if (!ModSettings.DrainOn) { r.Message = Loc.T(ModSettings.On ? "dtp_drain_off" : "dtp_mod_off"); ModLog.Verbose("Stroke refused: " + (ModSettings.On ? "[Drain] Enable is off" : "[General] Enable Mod is off")); return r; }   // T-068: inert
        var c = Evaluate(pump);
        if (c.Problem != null) { r.Message = c.Problem; { var returnedAt132 = r; if (RuleLog.IsOn()) ModLog.Every("Check.Stroke:132", 2d, $"Check.Stroke: returns {returnedAt132} (line 132)"); return returnedAt132; } }
        r.Valid = true;
        r.NozzleTip = c.Nozzle;
        r.Liquid = c.Liquid;

        if (c.NeedsLock && c.Strainer != null) c.Strainer.LockLiquid(c.Liquid);      // the first real stroke fixes what this pipe system moves
        MarkLiquid(pumpView, c.Liquid);                                              // other clients tint the slug / pour with it
        if (c.Liquid == PumpLiquid.Water && c.Pit == null) { var returnedAt139 = StrokeWater(pump, pumpView, c, r); if (RuleLog.IsOn()) ModLog.Every("Check.Stroke:139", 2d, $"Check.Stroke: returns {returnedAt139} (line 139)"); return returnedAt139; }     // the sea: no pit to ask

        float radius = ModSettings.DrainRadius.Value;
        float avail = TarPitDrain.Available(c.Pit, c.Center, radius);
        if (avail < 0.01f) { r.Dry = true; r.Message = Loc.T("dtp_err_air"); { var returnedAt143 = r; if (RuleLog.IsOn()) ModLog.Every("Check.Stroke:143", 2d, $"Check.Stroke: returns {returnedAt143} (line 143)"); return returnedAt143; } }

        r.Volume = Mathf.Min(ModSettings.VolumePerStroke.Value, avail);
        var pumpId = pumpView != null && pumpView.IsValid() ? pumpView.GetZDO().m_uid : ZDOID.None;
        // The slug of this stroke has to exist BEFORE the request goes out: when this machine also owns the pit (single player, host) the
        // owner's answer - Poured - comes back inside RequestDrain, and Poured lines the nozzle effects up with this slug (TarFlow.ClaimArrival).
        TarFlow.Stroke(pump, true, c.Liquid);
        r.SlugStarted = true;
        TarPitDrain.RequestDrain(c.Pit, c.Center, radius, r.Volume, c.Nozzle, pumpId);   // the pit owner answers -> TarPitDrain.OnDrained -> Poured
        { var returnedAt152 = r; if (RuleLog.IsOn()) ModLog.Every("Check.Stroke:152", 2d, $"Check.Stroke: returns {returnedAt152} (line 152)"); return returnedAt152; }
    }

    // The sea has no pit to ask: the source is the world's water plane and never runs dry, so the stroke pours its full volume at once (the pour itself
    // still waits for the slug to reach the nozzle, see Poured).
    static StrokeResult StrokeWater(DtpPiece pump, ZNetView pumpView, Check c, StrokeResult r)
    {
        if (RuleLog.IsOn()) ModLog.Every("Check.StrokeWater", 2d, $"Check.StrokeWater(pump={pump}, pumpView={pumpView}, c={c}, r={r})");
        r.Volume = ModSettings.VolumePerStroke.Value;
        TarFlow.Stroke(pump, true, PumpLiquid.Water);
        r.SlugStarted = true;
        Poured(pumpView, c.Nozzle, r.Volume, PumpLiquid.Water);
        { var returnedAt164 = r; if (RuleLog.IsOn()) ModLog.Every("Check.StrokeWater:164", 2d, $"Check.StrokeWater: returns {returnedAt164} (line 164)"); return returnedAt164; }
    }

    /// The pump's ZDO carries what the pump is moving, so every client that sees the pump colours the slug and the pour the same way.
    static void MarkLiquid(ZNetView pumpView, PumpLiquid liquid)
    {
        if (RuleLog.IsOn()) ModLog.Every("Check.MarkLiquid", 2d, $"Check.MarkLiquid(pumpView={pumpView}, liquid={liquid})");
        if (pumpView == null || !pumpView.IsValid() || !pumpView.IsOwner()) { if (RuleLog.IsOn()) ModLog.Every("Check.MarkLiquid:171", 2d, $"Check.MarkLiquid: returns (line 171) - inputs (pumpView={pumpView}, liquid={liquid})"); return; }
        var zdo = pumpView.GetZDO();
        if (zdo != null && zdo.GetInt(Pump.PumpZdo.Liquid, 0) != (int)liquid) zdo.Set(Pump.PumpZdo.Liquid, (int)liquid);
    }

    /// Called on the pumping client with the volume that really came out of the source. The pump only moves the LIQUID - Tar items, meat or anything
    /// else lying in the pit is never touched. The liquid pours out of the outlet pipe / nozzle (stream, splashes, puddle, sound) and, for tar, is
    /// deposited where the stream lands NOT now but when the slug of this stroke has travelled through the hoses and reaches the nozzle
    /// (PumpFx.PourWhenArrives); the pit owner's answer only says how much came out. The pour is also written to the pump's ZDO (counter +
    /// position + volume) right away, so every other client that has the pump loaded shows it too, lined up with its own copy of the slug
    /// (PumpObserver.Update). With WaterAndTarPools the liquid is deposited into a real pool where the stream lands (PoolHooks.Deposit).
    public static void Poured(ZNetView pumpView, Vector3 nozzleTip, float volume, PumpLiquid liquid = PumpLiquid.Tar)
    {
        if (volume <= 0f) { if (RuleLog.IsOn()) ModLog.Every("Check.Poured:184", 2d, $"Check.Poured: returns (line 184) - inputs (pumpView={pumpView}, nozzleTip={nozzleTip}, volume={volume}, liquid={liquid})"); return; }
        Vector3 dir = Vector3.down;                              // fallback when the nozzle cannot be found
        var piece = pumpView != null && pumpView.IsValid() ? pumpView.GetComponent<DtpPiece>() : null;
        if (piece != null)
        {
            var outlet = HoseNetwork.Trace(piece, "outlet", DtpKind.Nozzle);
            if (outlet.Ok && outlet.Terminal != null) dir = outlet.Terminal.NozzleDir;
        }
        var at = nozzleTip + dir * 0.2f;                         // start the spurt in FRONT of the nozzle's open end (the stretched droplets trail back along the stream)
        // the liquid lands where the stream lands and fills the hole / basin / moat there
        // T-069: only with WaterAndTarPools (PoolHooks.Deposit); without it the liquid just pours out visually
        System.Action deposit = null;
        if (PoolHooks.Deposit != null && (liquid == PumpLiquid.Tar || liquid == PumpLiquid.Water)) deposit = () => PoolHooks.Deposit(at, dir, volume, liquid);
        else ModLog.Verbose("Pour: " + volume.ToString("0.00") + " m3 of " + liquid + " pours out visually only (" + (PoolHooks.Deposit == null ? "WaterAndTarPools not installed" : "nothing to deposit") + ")");
        PumpFx.PourWhenArrives(piece, at, dir, volume, deposit, liquid);
        if (pumpView == null || !pumpView.IsValid()) { if (RuleLog.IsOn()) ModLog.Every("Check.Poured:199", 2d, $"Check.Poured: returns (line 199) - inputs (pumpView={pumpView}, nozzleTip={nozzleTip}, volume={volume}, liquid={liquid})"); return; }
        if (!pumpView.IsOwner()) { if (RuleLog.IsOn()) ModLog.Every("Check.Poured:200", 2d, $"Check.Poured: returns (line 200) - inputs (pumpView={pumpView}, nozzleTip={nozzleTip}, volume={volume}, liquid={liquid})"); return; }                        // someone else took over the pump meanwhile; they cannot hear this stroke
        var zdo = pumpView.GetZDO();
        zdo.Set(Pump.PumpZdo.Liquid, (int)liquid);
        zdo.Set(Pump.PumpZdo.Nozzle, at);
        zdo.Set(Pump.PumpZdo.NozzleDir, dir);
        zdo.Set(Pump.PumpZdo.SplashVol, volume);
        zdo.Set(Pump.PumpZdo.SplashSeq, zdo.GetInt(Pump.PumpZdo.SplashSeq, 0) + 1);
    }
}
