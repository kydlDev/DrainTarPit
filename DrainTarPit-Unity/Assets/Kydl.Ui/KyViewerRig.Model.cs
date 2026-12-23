// KyViewerRig.Model.cs - Puts a model in front of the shared 3D viewer's camera: its layer, its size and how it lies

using UnityEngine;
using UnityEngine.Rendering;

namespace KydlCore.Ui;

/// <summary>Puts a model in front of the shared 3D viewer's camera: its layer, its size and how it lies.</summary>
internal sealed partial class KyViewerRig
{
    private (Quaternion Rotation, string Axis) LayAcross(Vector3 local)
    {
        if (_upright)
        {
            return (Quaternion.Euler(0f, HalfTurn, 0f), "none, upright and facing the camera");
        }

        if (local.y >= local.x && local.y >= local.z)
        {
            return (Quaternion.Euler(0f, 0f, -F90), "Y");
        }

        if (local.z >= local.x && local.z >= local.y)
        {
            return (Quaternion.Euler(0f, F90, 0f), "Z");
        }

        return (Quaternion.identity, "X");
    }

    // Puts every part on the viewer layer, without shadows; physics and scripts of a game copy must not run (S5 makes
    // the copy inert too).
    private int Prepare(GameObject model)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.Prepare(model={model})");
        }

        int renderers = 0, colliders = 0;
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = _layer;
        }

        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var skinned = r as SkinnedMeshRenderer;
            if (skinned != null)
            {
                skinned.updateWhenOffscreen = true; // bounds follow the bones, the rig is never on the game's screen
            }

            renderers++;
        }

        foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
        {
            c.enabled = false;
            colliders++;
        }

        Log("KyViewerRig: prepared model '" + model.name + "': " + renderers + " renderer(s) on layer " + _layer +
            ", " + colliders + " collider(s) off");
        int prepare = renderers;
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.Prepare: returns {prepare}");
        }

        return prepare;
    }

    private static Bounds WorldBounds(GameObject go)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.WorldBounds(go={go})");
        }

        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0)
        {
            var worldBounds = new Bounds(go.transform.position, Vector3.zero);
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewerRig.WorldBounds: returns {worldBounds}");
            }

            return worldBounds;
        }

        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++)
        {
            b.Encapsulate(rs[i].bounds);
        }

        Bounds worldBoundsResult = b;
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.WorldBounds: returns {worldBoundsResult}");
        }

        return worldBoundsResult;
    }
}
