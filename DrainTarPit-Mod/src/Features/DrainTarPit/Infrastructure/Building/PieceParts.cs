// PieceParts.cs - / Wear, effects and colliders of a freshly prepared bundle piece

using System;
using System.Collections.Generic;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DrainTarPit.Building;

/// Health / destruction, build effects and primitive colliders of a bundle piece (split out of PieceSetup, which keeps
/// the ZNetView / Piece / snap point / icon work).
internal static class PieceParts
{
    private const int Number2 = 2;
    private const float Number22 = 2f;

    /// Health + destruction: pieces can be hit and broken, drop their building materials when destroyed (WearNTear),
    /// and are refunded when removed with the hammer (the requirements are registered with Recover = true). They never
    /// collapse from missing support, rain or fire. m_supports MUST stay true: Player.UpdatePlacementGhost marks a
    /// placement Invalid (red ghost) when the cursor is over a WearNTear that has m_supports == false, which made hoses
    /// unplaceable while aiming at the pump / other hoses. m_noSupportWear / m_noRoofWear are the "WEAR WHEN ..."
    /// switches (true = the piece takes damage without support / without a roof; WearNTear.UpdateWear deals 100 damage
    /// per tick when m_noSupportWear is set and support is short). They must be FALSE here: with true, a hose hanging
    /// off the pump's top outlet (no ground / no neighbour support) broke the moment it was placed.
    internal static void AddWear(GameObject prefab)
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
    internal static void ReplaceMeshColliders(GameObject prefab)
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
}
