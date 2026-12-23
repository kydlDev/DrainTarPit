// HoseCheck.cs - Console `dtp hosecheck` (T-44, user: World Hose Style = Solid but the hoses still look ...

using System.Text;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Visuals;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Debug;

/// <summary>
///     Console `dtp hosecheck` (T-44, user: World Hose Style = Solid but the hoses still look transparent; the log said
///     every hose was set Solid). Dumps what is really on the hose you look at: its stored build look, the world
///     setting, and for every renderer every material (name, shader, blend mode, render queue, colour alpha, whether it
///     is one of our see-through copies) plus the colour in the renderer's property block (the game's MaterialMan
///     writes colours there, e.g. the hammer highlight). That shows whether the transparency comes from our material or
///     elsewhere.
/// </summary>
internal static class HoseCheck
{
    private const double LogSeconds = 2d;

    private const float LookDistance = 50f;

    private const float Reach = 12f;

    private static bool IsHose(DtpPiece d)
    {
        bool hose = d != null && (d.Kind == DtpKind.Hose || d.Kind == DtpKind.Elbow);
        if (RuleLog.IsOn())
        {
            ModLog.Every("HoseCheck.IsHose", LogSeconds, $"HoseCheck.IsHose: returns {hose} (piece={d})");
        }

        return hose;
    }

    /// The hose under the crosshair, else the nearest one within Reach of the player (how says which).
    private static DtpPiece FindHose(Player p, out string how)
    {
        DtpPiece piece = null;
        Transform cam = GameCamera.instance.transform;
        RaycastHit hit;
        if (Physics.Raycast(cam.position, cam.forward, out hit, LookDistance, ~0, QueryTriggerInteraction.Ignore) &&
            hit.collider != null)
        {
            piece = hit.collider.GetComponentInParent<DtpPiece>();
        }

        how = "at the crosshair";
        if (!IsHose(piece))
        {
            piece = Nearest(p);
            how = "nearest to you";
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HoseCheck.FindHose: returns {piece} ({how})");
        }

        return piece;
    }

    private static DtpPiece Nearest(Player p)
    {
        DtpPiece nearest = null;
        float best = Reach;
        foreach (DtpPiece d in DtpPiece.All)
        {
            if (!IsHose(d))
            {
                continue;
            }

            float dist = Vector3.Distance(d.transform.position, p.transform.position);
            if (dist < best)
            {
                best = dist;
                nearest = d;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HoseCheck.Nearest: returns {nearest} (best distance {best})");
        }

        return nearest;
    }

    /// The build look stamped on the hose (style and opacity), "none" when nothing was stamped.
    private static string StoredLook(DtpPiece piece)
    {
        ZNetView nv = piece.GetComponent<ZNetView>();
        ZDO z = nv != null && nv.IsValid() ? nv.GetZDO() : null;
        string look = "none";
        if (z == null)
        {
            look = "no ZDO";
        }
        else if (z.GetInt(DtpPiece.ZHoseStyle, -1) >= 0)
        {
            look = (HoseStyleOption)z.GetInt(DtpPiece.ZHoseStyle, -1) + " " +
                   z.GetFloat(DtpPiece.ZHoseOpacity, -1f).ToString("0.00");
        }
        else
        {
            // a negative stored style means no look was stamped: it stays "none"
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HoseCheck.StoredLook: returns {look} (piece={piece})");
        }

        return look;
    }

    private static void AppendRenderer(StringBuilder sb, Renderer r, MaterialPropertyBlock block, int n)
    {
        sb.Append("\n  renderer " + n + " '" + r.name + "' enabled " + r.enabled + ", visible " + r.isVisible);
        bool hasBlock = r.HasPropertyBlock();
        if (hasBlock)
        {
            r.GetPropertyBlock(block);
            sb.Append(", property block _Color " +
                      (block.HasColor("_Color") ? block.GetColor("_Color").ToString() : "not set"));
        }
        else
        {
            sb.Append(", no property block");
        }

        Material[] mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            AppendMaterial(sb, i, mats[i]);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HoseCheck.AppendRenderer: renderer {n} '{r.name}', property block={hasBlock}, " +
                           $"materials={mats.Length}");
        }
    }

    private static void AppendMaterial(StringBuilder sb, int i, Material m)
    {
        if (m == null)
        {
            sb.Append("\n    [" + i + "] null");
        }
        else
        {
            sb.Append("\n    [" + i + "] " + m.name + " shader " + (m.shader != null ? m.shader.name : "none") +
                      ", mode " + (m.HasProperty("_Mode") ? m.GetFloat("_Mode").ToString("0") : "-") +
                      ", queue " + m.renderQueue + ", colour alpha " +
                      (m.HasProperty("_Color") ? m.color.a.ToString("0.00") : "-") + ", ALPHABLEND " +
                      m.IsKeywordEnabled("_ALPHABLEND_ON") +
                      ", our see-through copy " + MaterialFixer.IsClearCopy(m));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"HoseCheck.AppendMaterial: slot {i} material={m}");
        }
    }

    /// Expected outcome: a report about one hose (the returned text says which), or why none was found.
    internal static string Run()
    {
        Player p = Player.m_localPlayer;
        if (p == null || GameCamera.instance == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"HoseCheck.Run: returns \"hosecheck: no local player / camera\" (line 24) - player={p != null}, " +
                    $"camera={GameCamera.instance != null}");
            }

            return "hosecheck: no local player / camera";
        }

        string how;
        DtpPiece piece = FindHose(p, out how);
        if (piece == null)
        {
            string run = "hosecheck: no hose at the crosshair or within " + Reach + " m";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"HoseCheck.Run: returns {run} (line 41)");
            }

            return run;
        }

        var sb = new StringBuilder();
        sb.Append("hosecheck " + piece.name + " (" + how + ") @ " + piece.transform.position.ToString("0.0") +
                  ": stored build look " + StoredLook(piece) +
                  ", World Hose Style " + ModSettings.WorldHoseStyle.Value + " " +
                  ModSettings.WorldHoseOpacity.Value.ToString("0.00") +
                  ", Build Hose Style " + ModSettings.BuildHoseStyle.Value + ", LODGroup " +
                  (piece.GetComponentInChildren<LODGroup>(true) != null));
        var block = new MaterialPropertyBlock();
        int n = 0;
        foreach (Renderer r in piece.GetComponentsInChildren<Renderer>(true))
        {
            n++;
            AppendRenderer(sb, r, block, n);
        }

        if (n == 0)
        {
            sb.Append("\n  no renderer");
        }

        string text = sb.ToString();
        ModLog.Info(text);
        return text;
    }
}
