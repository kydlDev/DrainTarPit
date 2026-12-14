// PieceSetup.cs - / Turns raw bundle prefabs into something Valheim accepts as a buildable piece

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DrainTarPit.Building;

/// Turns raw bundle prefabs into something Valheim accepts as a buildable piece.
[SuppressMessage("Major Code Smell", "S1200:Classes should not be coupled to too many other classes",
    Justification = "Composition root of the feature; splitting would only move the same dependencies")]
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static class PieceSetup
{
    private const float QuarterTurnDegrees = 90f;

    private const float Number20 = 20f;
    private const float Number45 = 45f;
    private const int Number2 = 2;
    private const float Number22 = 2f;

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

        ReplaceMeshColliders(prefab);
        AddWear(prefab);

        // Valheim only looks at DIRECT children of the piece root for snap points (Piece.GetSnapPoints), but the bundle
        // keeps them under "model". Move them to the root, keeping world positions.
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

        int pieceLayer = LayerMask.NameToLayer("piece");
        foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = pieceLayer; // needed for placement raycasts / hover
            if (t.name.StartsWith("snappoint"))
            {
                t.tag = "snappoint"; // Valheim snap system looks for this tag
            }
        }

        if (ModSettings.DebugLog.Value)
        {
            ModLog.Info("Prepared " + prefab.name + ": " + snaps.Count + " snappoints, " +
                        prefab.GetComponentsInChildren<Renderer>(true).Length + " renderers, " +
                        prefab.GetComponentsInChildren<Collider>(true).Length + " colliders");
        }
    }

    /// Health + destruction: pieces can be hit and broken, drop their building materials when destroyed (WearNTear),
    /// and are refunded when removed with the hammer (the requirements are registered with Recover = true). They never
    /// collapse from missing support, rain or fire. m_supports MUST stay true: Player.UpdatePlacementGhost marks a
    /// placement Invalid (red ghost) when the cursor is over a WearNTear that has m_supports == false, which made hoses
    /// unplaceable while aiming at the pump / other hoses. m_noSupportWear / m_noRoofWear are the "WEAR WHEN ..."
    /// switches (true = the piece takes damage without support / without a roof; WearNTear.UpdateWear deals 100 damage
    /// per tick when m_noSupportWear is set and support is short). They must be FALSE here: with true, a hose hanging
    /// off the pump's top outlet (no ground / no neighbour support) broke the moment it was placed.
    private static void AddWear(GameObject prefab)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PieceSetup.AddWear(prefab={prefab})");
        }

        if (prefab.GetComponent<WearNTear>() != null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PieceSetup.AddWear: returns (line 55) - inputs (prefab={prefab})");
            }

            return;
        }

        WearNTear w = prefab.AddComponent<WearNTear>();
        w.m_health = ModSettings.PieceHealth.Value * (prefab.name.Contains("Pump") ? Number22 : 1f);
        w.m_materialType = WearNTear.MaterialType.Wood;
        w.m_supports = true;
        w.m_noSupportWear = false;
        w.m_noRoofWear = false;
        w.m_burnable = false;
        w.m_autoCreateFragments = false;
        w.m_hitEffect = Fx("vfx_SawDust", "sfx_wood_hit");
        w.m_destroyedEffect = Fx("vfx_SawDust", "sfx_wood_break");
        Piece piece = prefab.GetComponent<Piece>();
        if (piece != null)
        {
            piece.m_placeEffect = Fx("sfx_build_hammer_wood");
        }
    }

    /// Effect list from the vanilla prefabs that exist (unknown names are skipped, nothing breaks).
    private static EffectList Fx(params string[] names)
    {
        var list = new List<EffectList.EffectData>();
        foreach (string n in names)
        {
            GameObject p = KyPrefabs.Get(n);
            if (p != null)
            {
                list.Add(new EffectList.EffectData { m_prefab = p });
            }
            else
            {
                ModLog.Verbose("Vanilla effect prefab '" + n + "' not found - skipped.");
            }
        }

        {
            var fxResult = new EffectList { m_effectPrefabs = list.ToArray() };
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PieceSetup.Fx: returns {fxResult} (line 77)");
            }

            return fxResult;
        }
    }

    /// The bundle's MeshColliders use non-readable, un-baked meshes, which do not work at runtime (no collision, and
    /// the piece could not be placed/hovered). Swap them for primitives sized from the mesh bounds.
    private static void ReplaceMeshColliders(GameObject prefab)
    {
        foreach (MeshCollider mc in prefab.GetComponentsInChildren<MeshCollider>(true))
        {
            GameObject go = mc.gameObject;
            Mesh mesh = mc.sharedMesh;
            if (mesh == null)
            {
                mc.enabled = false;
                continue;
            }

            Bounds b = mesh.bounds;
            if (prefab.name.Contains("Elbow"))
            {
                BoxCollider box = go.AddComponent<BoxCollider>();
                box.center = b.center;
                box.size = b.size;
            }
            else
            {
                CapsuleCollider cap = go.AddComponent<CapsuleCollider>();
                cap.direction = Number2; // Z axis: hoses run along Z
                cap.center = b.center;
                cap.radius = Mathf.Max(b.extents.x, b.extents.y);
                cap.height = b.size.z;
            }

            try
            {
                Object.DestroyImmediate(mc, true);
            }
            catch (Exception ex)
            {
                mc.enabled = false;
                ModLog.Verbose(
                    $"PieceSetup: {ex.GetType().FullName}: {ex.Message} while destroying a MeshCollider " +
                    $"on {prefab.name} - disabled it instead");
            }

            ModLog.Verbose("Replaced MeshCollider on " + prefab.name + " with a " +
                           "primitive collider.");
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
