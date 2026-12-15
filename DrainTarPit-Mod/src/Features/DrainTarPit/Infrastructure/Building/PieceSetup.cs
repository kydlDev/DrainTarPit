// PieceSetup.cs - / Turns raw bundle prefabs into something Valheim accepts as a buildable piece

using System;
using System.Collections.Generic;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DrainTarPit.Building;

/// Turns raw bundle prefabs into something Valheim accepts as a buildable piece.
internal static class PieceSetup
{
    private const float QuarterTurnDegrees = 90f;

    private const float Number20 = 20f;
    private const float Number45 = 45f;

    /// No renderer / audio on a dedicated server or with -nographics.
    internal static bool Headless => SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;

    internal static void Prepare(GameObject prefab)
    {
        // ZNetView so it persists and can be placed/removed in multiplayer
        ZNetView nv = prefab.GetComponent<ZNetView>();
        if (nv == null)
        {
            nv = prefab.AddComponent<ZNetView>();
        }

        nv.m_persistent = true;

        // Piece component (the name, description and requirements are filled in by PieceRegistrar / KydlCore's
        // KyItems.Contribute)
        if (prefab.GetComponent<Piece>() == null)
        {
            prefab.AddComponent<Piece>();
        }

        prefab.GetComponent<Piece>().m_canRotate = true; // scroll yaw + tilt (PieceTilt) need this
        if (prefab.GetComponent<DtpPiece>() == null)
        {
            prefab.AddComponent<DtpPiece>(); // kind + snap registry
        }

        PieceParts.ReplaceMeshColliders(prefab);
        PieceParts.AddWear(prefab);

        int snaps = HoistSnapPoints(prefab);
        AssignPieceLayer(prefab);

        if (ModSettings.DebugLog.Value)
        {
            ModLog.Info("Prepared " + prefab.name + ": " + snaps + " snappoints, " +
                        prefab.GetComponentsInChildren<Renderer>(true).Length + " renderers, " +
                        prefab.GetComponentsInChildren<Collider>(true).Length + " colliders");
        }
    }

    /// Valheim only looks at DIRECT children of the piece root for snap points (Piece.GetSnapPoints), but the bundle
    /// keeps them under "model". Moves them to the root, keeping world positions. Expected outcome: every snappoint
    /// is a direct child of the root; returns how many were moved.
    private static int HoistSnapPoints(GameObject prefab)
    {
        var snaps = new List<Transform>();
        foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
        {
            if (t != prefab.transform && t.name.StartsWith("snappoint"))
            {
                snaps.Add(t);
            }
        }

        foreach (Transform t in snaps)
        {
            t.SetParent(prefab.transform, true);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PieceSetup.HoistSnapPoints: returns {snaps.Count} (prefab={prefab})");
        }

        return snaps.Count;
    }

    /// Puts every transform on the piece layer (placement raycasts / hover) and tags the snap points. Expected
    /// outcome: all children are on layer "piece"; the snappoints carry the tag Valheim's snap system looks for.
    private static void AssignPieceLayer(GameObject prefab)
    {
        int pieceLayer = LayerMask.NameToLayer("piece");
        foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = pieceLayer;
            if (t.name.StartsWith("snappoint"))
            {
                t.tag = "snappoint";
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PieceSetup.AssignPieceLayer: layer {pieceLayer} (prefab={prefab})");
        }
    }

    // --- icon view
    // ------------------------------------------------------------------------------------------------------- The
    // renderer looks along the piece's Z axis, and every hose / strainer / nozzle runs along Z, so the icons were all
    // the end of a pipe (a ring) and looked alike. The pipe pieces are turned to be seen from the SIDE, tilted a little
    // so the pipe runs diagonally through the square icon and the shape of each piece shows: straight pipe, strainer,
    // nozzle, elbow. The pump keeps the default view. T-200 (user, 2026-11-03): the icons are NOT drawn to scale
    // against each other. Every piece fills its own icon box (the renderer frames the piece by its own size,
    // DistanceMultiplier stays 1), so a short nozzle is as clearly visible as the 2 m hose. Rotation angles: edit the
    // two Quaternion.Euler lines below (pitch, yaw, roll in degrees).
    private static void ApplyIconView(GameObject prefab, KyIconRequest req)
    {
        DtpKind kind = DtpPiece.KindOf(prefab.name);
        if (kind == DtpKind.Pump || kind == DtpKind.Other)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PieceSetup.ApplyIconView: returns (line 122) - inputs (prefab={prefab}, req={req})");
            }

            return;
        }

        req.Rotation = kind == DtpKind.Elbow
            ? Quaternion.Euler(Number45, 0f, 0f) // both legs of the bend visible
            : Quaternion.Euler(Number20, QuarterTurnDegrees, 0f); // straight pieces side-on
        req.DistanceMultiplier = 1f;
        ModLog.Verbose("Icon view " + prefab.name + ": fills its own icon box");
    }

    /// A piece shows a placeholder icon until the real one is rendered (the build menu needs an m_icon from the start).
    internal static Sprite Placeholder()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PieceSetup.Placeholder: creating the 64x64 placeholder icon (headless={Headless})");
        }

        var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        var px = new Color32[64 * 64];
        for (int i = 0; i < px.Length; i++)
        {
            px[i] = new Color32(70, 55, 40, 255);
        }

        tex.SetPixels32(px);
        tex.Apply();
        {
            var create = Sprite.Create(tex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PieceSetup.Placeholder: returns {create} (line 138)");
            }

            return create;
        }
    }

    /// Renders the real icon. Called a few seconds after a world is entered (textures resident, lighting ready);
    /// rendering during startup produced all-white icons.
    internal static Sprite RenderIcon(GameObject prefab)
    {
        try
        {
            var req = new KyIconRequest(prefab) { Width = 128, Height = 128 };
            ApplyIconView(prefab, req);
            Sprite sprite = KyIcons.Render(req);
            if (sprite == null)
            {
                ModLog.Warn("Icon render returned null for " + prefab.name);
            }

            return sprite;
        }
        catch (Exception e)
        {
            ModLog.Warn("Icon render failed for " + prefab.name + ": " + e.Message);
            return null;
        }
    }
}
