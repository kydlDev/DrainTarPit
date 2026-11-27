using System.Collections.Generic;
using DrainTarPit.Drain;
using DrainTarPit.Visuals;
using KydlCore.Common;
using UnityEngine;
using DrainTarPit.Core;

namespace DrainTarPit.Building;

public enum DtpKind { Other, Pump, Strainer, Nozzle, Hose, Elbow }

/// <summary>
/// Marks a placed bundle piece and keeps a registry of all placed pieces, so the hose chain can be derived from
/// snap point positions (nothing needs to be stored: positions/rotations are already saved with every piece).
/// Placement ghosts have no valid ZNetView and are never registered.
/// </summary>
public class DtpPiece : MonoBehaviour
{
    public static readonly List<DtpPiece> All = new();

    /// Local Z distance from the strainer origin (hose side) to the end that sits in the tar.
    public const float StrainerLength = 0.9f;
    /// Local Z distance from the nozzle origin to the opening.
    public const float NozzleLength = 0.46f;   // the nozzle model ends at local z = -0.46 (measured in the Unity prefab)

    public DtpKind Kind { get; private set; }
    public readonly List<Transform> Snaps = new();

    void Awake()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"DtpPiece.Awake: piece {name}");
        Kind = KindOf(name);
        foreach (Transform t in transform)
            if (t.name.StartsWith("snappoint")) Snaps.Add(t);
    }

    /// ZDO key on a strainer: the liquid it was locked to (PumpLiquid as int, 0 = not locked yet).
    public const string ZLiquid = "DTP_liquid", ZLiquidOld = "TPD_liquid";      // old key: worlds saved before the rename (ZdoKeys)

    /// ZDO keys on a hose / elbow: the look it was built with (HoseStyleOption as int, HoseOpacity). Absent = not stamped yet.
    public const string ZHoseStyle = "DTP_hoseStyle";
    public const string ZHoseOpacity = "DTP_hoseOpacity";

    void Start()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"DtpPiece.Start: piece {name}, kind={Kind}");
        var nv = GetComponent<ZNetView>();
        if (nv != null && nv.IsValid() && !All.Contains(this))
        {
            All.Add(this);
            if (Kind == DtpKind.Strainer) LockAtBuild(nv);
            else if (Kind == DtpKind.Hose || Kind == DtpKind.Elbow) KeepHoseLook(nv);
        }
    }

    // [Build Time Hose Visuals] Build Hose Style / Opacity decide the look of hoses built from now on. A hose is created from the prefab, which always
    // has the CURRENT build look, so the builder's client (the owner of a new piece) stamps that look into the ZDO once - the stamp is never written
    // again by anything (user, 2026-10-20). Every load of the piece (restart, other clients) and every change of [World Hose Visuals] then shows it
    // through ShowHoseLook. A piece without a stamp that this client does not own keeps the prefab look until its owner stamps it.
    void KeepHoseLook(ZNetView nv)
    {
        try
        {
            var z = nv.GetZDO();
            if (z == null) { ModLog.Verbose("Hose " + name + ": no ZDO, look not stamped"); return; }
            if (z.GetInt(ZHoseStyle, -1) < 0 && nv.IsOwner())
            {
                z.Set(ZHoseStyle, (int)ModSettings.EffBuildStyle);
                z.Set(ZHoseOpacity, ModSettings.EffBuildOpacity);
                ModLog.Verbose("Hose " + name + ": built with " + ModSettings.EffBuildStyle + " / opacity " + ModSettings.EffBuildOpacity.ToString("0.00") + " (stored for good)");
            }
            ShowHoseLook();
        }
        catch (System.Exception e) { if (global::DrainTarPit.Core.RuleLog.IsOn()) ModLog.Warn("KeepHoseLook: " + e.Message); }
    }

    /// Shows this hose as [World Hose Visuals] says: Default = the look stored at build time, Transparent / Solid = that for every hose (World Hose
    /// Opacity). Reads the stamp only, never writes it. Expected outcome: the look that was asked for was resolved (false = nothing to show yet).
    internal bool ShowHoseLook()
    {
        if (Kind != DtpKind.Hose && Kind != DtpKind.Elbow) { var returnedAt81 = Kind == DtpKind.Hose || Kind == DtpKind.Elbow; if (RuleLog.IsOn()) ModLog.Every("DtpPiece.ShowHoseLook:81", 2d, $"DtpPiece.ShowHoseLook: returns {returnedAt81} (line 81)"); return returnedAt81; }
        var nv = GetComponent<ZNetView>();
        var z = nv != null && nv.IsValid() ? nv.GetZDO() : null;
        int stamped = z != null ? z.GetInt(ZHoseStyle, -1) : -1;
        var world = ModSettings.EffWorldStyle;
        HoseStyleOption style; float opacity; string why;
        if (world == WorldHoseStyleOption.Transparent) { style = HoseStyleOption.Transparent; opacity = ModSettings.WorldHoseOpacity.Value; why = "World Hose Style Transparent"; }
        else if (world == WorldHoseStyleOption.Solid) { style = HoseStyleOption.Solid; opacity = 1f; why = "World Hose Style Solid"; }
        else if (stamped >= 0) { style = (HoseStyleOption)stamped; opacity = z.GetFloat(ZHoseOpacity, ModSettings.EffBuildOpacity); why = "its own build look"; }
        else
        {   // not stamped yet (its owner stamps it): show what the prefab gives, i.e. the current build look (also undoes an earlier World override)
            style = ModSettings.EffBuildStyle; opacity = ModSettings.EffBuildOpacity; why = "no build look stored yet, current build look";
        }
        int changed = MaterialFixer.ApplyLook(gameObject, style, opacity);
        ModLog.Verbose("Hose " + name + ": shown " + style + (style == HoseStyleOption.Transparent ? " " + opacity.ToString("0.00") : "") + " (" + why + ", " + changed + " renderer(s) changed)");
        return changed >= 0;
    }

    /// [World Hose Visuals] changed: every loaded hose is shown again. Returns how many hoses were shown.
    internal static int ShowAllHoseLooks()
    {
        int n = 0;
        foreach (var p in All.ToArray())
        {
            if (p == null || (p.Kind != DtpKind.Hose && p.Kind != DtpKind.Elbow)) continue;
            try { if (p.ShowHoseLook()) n++; }
            catch (System.Exception e) { if (global::DrainTarPit.Core.RuleLog.IsOn()) ModLog.Warn("ShowHoseLook " + p.name + ": " + e.Message); }
        }
        { var returnedAt109 = n; if (RuleLog.IsOn()) ModLog.Every("DtpPiece.ShowAllHoseLooks:109", 2d, $"DtpPiece.ShowAllHoseLooks: returns {returnedAt109} (line 109)"); return returnedAt109; }
    }

    /// The liquid this strainer is locked to (strainers only). None = not locked yet: it was built on dry ground / before the water update.
    public PumpLiquid Liquid
    {
        get
        {
            var nv = GetComponent<ZNetView>();
            var z = nv != null && nv.IsValid() ? nv.GetZDO() : null;
            return z != null ? (PumpLiquid)ZdoKeys.Int(z, ZLiquid, ZLiquidOld) : PumpLiquid.None;
        }
    }

    /// Locks the strainer to `liquid` for good (the first lock wins; later calls do nothing). Writes the owner's ZDO, so ownership is taken when needed.
    public bool LockLiquid(PumpLiquid liquid)
    {
        if (liquid == PumpLiquid.None) { if (RuleLog.IsOn()) ModLog.Every("DtpPiece.LockLiquid:126", 2d, $"DtpPiece.LockLiquid: returns false (line 126) - inputs (liquid={liquid})"); return false; }
        var nv = GetComponent<ZNetView>();
        if (nv == null || !nv.IsValid()) { if (RuleLog.IsOn()) ModLog.Every("DtpPiece.LockLiquid:128", 2d, $"DtpPiece.LockLiquid: returns false (line 128) - inputs (liquid={liquid})"); return false; }
        if (!nv.IsOwner()) nv.ClaimOwnership();
        var z = nv.GetZDO();
        if (z == null || ZdoKeys.Int(z, ZLiquid, ZLiquidOld) != 0) { if (RuleLog.IsOn()) ModLog.Every("DtpPiece.LockLiquid:131", 2d, $"DtpPiece.LockLiquid: returns false (line 131) - inputs (liquid={liquid})"); return false; }
        z.Set(ZLiquid, (int)liquid);
        ModLog.Verbose("Strainer " + name + " locked to " + liquid);
        return true;
    }

    // A freshly placed strainer is owned by the player who built it and its ZDO has no lock yet: what its tip sits in right now is what its whole
    // pipe system will move. When the tip is in neither (dry ground), or the pit is not loaded yet (a strainer from an older world), it stays unlocked
    // and locks on its first real stroke (DrainService.Stroke).
    void LockAtBuild(ZNetView nv)
    {
        try
        {
            if (!nv.IsOwner()) { if (RuleLog.IsOn()) ModLog.Verbose($"DtpPiece.LockAtBuild: returns (line 144) - inputs (nv={nv})"); return; }
            var z = nv.GetZDO();
            if (z == null || ZdoKeys.Int(z, ZLiquid, ZLiquidOld) != 0) { if (RuleLog.IsOn()) ModLog.Verbose($"DtpPiece.LockAtBuild: returns (line 146) - inputs (nv={nv})"); return; }
            var found = Liquids.Detect(StrainerTip);
            if (found != PumpLiquid.None) LockLiquid(found);
        }
        catch (System.Exception e) { if (global::DrainTarPit.Core.RuleLog.IsOn()) ModLog.Warn("LockAtBuild: " + e.Message); }
    }

    void OnDestroy() { All.Remove(this); }

    public static DtpKind KindOf(string n)
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"DtpPiece.KindOf(n={n})");
        if (n.Contains("Pump")) { var returnedAt158 = DtpKind.Pump; if (RuleLog.IsOn()) ModLog.Verbose($"DtpPiece.KindOf: returns {returnedAt158} (line 158)"); return returnedAt158; }
        if (n.Contains("IntakeStrainer")) { var returnedAt159 = DtpKind.Strainer; if (RuleLog.IsOn()) ModLog.Verbose($"DtpPiece.KindOf: returns {returnedAt159} (line 159)"); return returnedAt159; }
        if (n.Contains("OutletNozzle")) { var returnedAt160 = DtpKind.Nozzle; if (RuleLog.IsOn()) ModLog.Verbose($"DtpPiece.KindOf: returns {returnedAt160} (line 160)"); return returnedAt160; }
        if (n.Contains("Elbow")) { var returnedAt161 = DtpKind.Elbow; if (RuleLog.IsOn()) ModLog.Verbose($"DtpPiece.KindOf: returns {returnedAt161} (line 161)"); return returnedAt161; }
        if (n.Contains("Hose")) { var returnedAt162 = DtpKind.Hose; if (RuleLog.IsOn()) ModLog.Verbose($"DtpPiece.KindOf: returns {returnedAt162} (line 162)"); return returnedAt162; }
        { var returnedAt163 = DtpKind.Other; if (RuleLog.IsOn()) ModLog.Verbose($"DtpPiece.KindOf: returns {returnedAt163} (line 163)"); return returnedAt163; }
    }

    /// World position of the end of the strainer that has to be under the tar.
    public Vector3 StrainerTip { get { return transform.TransformPoint(0f, 0f, -StrainerLength); } }
    /// World position of the nozzle opening.
    public Vector3 NozzleTip { get { return transform.TransformPoint(0f, 0f, -NozzleLength); } }
    /// World direction the liquid leaves the nozzle (the tip is at local -Z).
    public Vector3 NozzleDir { get { return -transform.forward; } }
}
