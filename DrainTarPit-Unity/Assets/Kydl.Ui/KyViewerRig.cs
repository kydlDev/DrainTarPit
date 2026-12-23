// KyViewerRig.cs - The scene of the shared 3D viewer: one camera, two lights and the model, on a layer of their own ...

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KydlCore.Ui;

/// <summary>
///     The scene of the shared 3D viewer (KyViewer): one camera that only sees its own layer, two lights that only
///     light that layer (switched on for each render only), and the model, parked straight below the world origin
///     (float precision: never far sideways). The camera renders on demand into a RenderTexture the viewport shows. The
///     model comes from `makeModel(modelId)`. Its longest side is laid across the view, then the whole model is fitted
///     (KyViewerMath.FitDistance). Unity types only, no Valheim types (compiled into the mod and used by the Unity
///     preview).
/// </summary>
internal sealed partial class KyViewerRig : IDisposable
{
    private const float NearRadiusFactor = 1.2f;
    private const float MaxNearClip = 0.5f;
    private const float AmbientBlue = 0.9f;
    private const float FillYaw = 45f;
    private const int Layer31 = 31;
    private const float NearClipPlane0_02 = 0.02f;
    private const float FarClipPlane200 = 200f;
    private const float Vector310 = 10f;
    private const float F90 = 90f;
    private const float HalfTurn = 180f; // characters face +Z, the camera starts at -Z
    private const int AntiAliasing4 = 4;
    private const float F0_01 = 0.01f;
    private const float Ambient0_95 = 0.95f;
    private const float _lastLightLog2 = 2f;

    internal const float FieldOfView = 30f;
    private const float LogEverySeconds = 0.5f;

    /// Two viewers that are open at the same time stand this far from each other.
    private const float SlotMetres = 500f;

    /// Where the rig stands: straight BELOW the world origin, under the sea floor (D-079). It used to stand 21 km away
    /// (-15000, 300, -15000); a float32 position that far from the origin is only exact to ~1 mm (2 mm at 20 km), the
    /// grip wrap lies only 1.6 mm over the wood core, so the two surfaces z-fought and the wood showed through the
    /// black wrap (user test 2026-10-24, F-3). At |y| = 1500 m the step is 0.12 mm. The game's main camera (deferred,
    /// far clip 20000 m) can see the layer, but a 1 m model 1500 m under the sea floor is hidden by the terrain and
    /// smaller than a pixel.
    internal static readonly Vector3 Park = new(0f, -1500f, 0f);

    private readonly int _layer;
    private readonly List<Light> _lights = new(); // switched on only while the viewer camera renders (F-1 / F-2, D-077)
    private readonly Action<string> _log;

    private readonly Func<string, GameObject> _makeModel;
    private readonly Vector3 _park;
    private readonly GameObject _pivot;
    private readonly string _rigName;
    private readonly KyViewerSettings _settings;
    private readonly bool _upright;
    private Camera _camera;
    private float _halfWidth, _halfHeight, _radius;
    private float _lastLog = -100f, _lastLightLog = -100f;
    private string _modelId;
    private int _renders;
    private GameObject _root, _model;
    private RenderTexture _texture;

    /// `layer` 0..31: the layer only this rig uses (the game's cameras must not draw it, S5). `background` = the clear
    /// colour of the view.
    internal KyViewerRig(Func<string, GameObject> makeModel, int layer, KyViewerSettings settings, Color background,
        Action<string> log, KyViewerOptions options)
    {
        _makeModel = makeModel;
        _settings = settings ?? new KyViewerSettings();
        _log = log;
        _layer = Mathf.Clamp(layer, 0, Layer31);
        _rigName = "Kydl_ViewerRig" + options.Slot;
        _upright = options.Upright;
        _park = Park + Vector3.right * SlotMetres * options.Slot;
        if (_layer != layer)
        {
            Log("KyViewerRig: layer " + layer + " is outside 0..31, using " + _layer);
        }

        _root = new GameObject(_rigName);
        _root.transform.position = _park;
        _pivot = new GameObject("Pivot");
        _pivot.transform.SetParent(_root.transform, false);

        var camGo = new GameObject("Camera");
        camGo.transform.SetParent(_root.transform, false);
        _camera = camGo.AddComponent<Camera>();
        _camera.enabled = false; // rendered on demand (Render)
        _camera.cullingMask = 1 << _layer;
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = background;
        _camera.fieldOfView = FieldOfView;
        _camera.nearClipPlane = NearClipPlane0_02;
        _camera.farClipPlane = FarClipPlane200;
        _camera.allowHDR = false;
        _camera.useOcclusionCulling = false;
        _camera.renderingPath =
            RenderingPath.Forward; // light culling masks + MSAA only work in forward (the game may run deferred)

        AddLight(camGo.transform, "KeyLight", new Vector3(25f, 30f, 0f),
            _settings.KeyLight); // from up-left behind the camera
        AddLight(camGo.transform, "FillLight", new Vector3(-Vector310, -FillYaw, 0f),
            _settings.FillLight); // softer from the right
        Log("KyViewerRig: made at " + V(_park) + ", layer " + _layer + ", fov " + FieldOfView + " deg, background " +
            background + ", " + _settings);
    }

    /// The picture the view shows (null until Resize made it).
    internal Texture Texture => _texture;

    public void Dispose()
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose("KyViewerRig.Dispose()");
        }

        if (_root == null)
        {
            if (UiLog.IsOn())
            {
                UiLog.Verbose("KyViewerRig.Dispose: returns");
            }

            return;
        }

        if (_camera != null)
        {
            _camera.targetTexture = null;
        }

        if (_texture != null)
        {
            _texture.Release();
            Object.Destroy(_texture);
            _texture = null;
        }

        Object.Destroy(_root); // camera, lights and model are its children
        _root = null;
        _model = null;
        _camera = null;
        Log("KyViewerRig: disposed after " + _renders + " render(s)");
    }

    /// Shows that model (removes the one before). Expected outcome: whether a model is shown.
    internal bool Show(string modelId)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.Show(modelId={modelId})");
        }

        if (_root == null)
        {
            Log("KyViewerRig: Show(" + modelId + ") after Dispose - ignored");
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewerRig.Show: returns false - inputs (modelId={modelId})");
            }

            return false;
        }

        if (_model != null)
        {
            _model.SetActive(false);
            Object.Destroy(_model);
            _model = null;
        } // inactive now: Destroy only happens at the frame's end

        _modelId = modelId;
        if (string.IsNullOrEmpty(modelId))
        {
            Log("KyViewerRig: no model to show");
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewerRig.Show: returns false - inputs (modelId={modelId})");
            }

            return false;
        }

        GameObject model = null;
        Log("KyViewerRig: making the model '" + modelId + "'");
        try
        {
            model = _makeModel != null ? _makeModel(modelId) : null;
        }
        catch (Exception e)
        {
            Log("KyViewerRig: making the model '" + modelId + "' failed: " + e.GetType().Name + ": " + e.Message);
        }

        if (model == null)
        {
            Log("KyViewerRig: no model for '" + modelId + "' (model maker gave null)");
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewerRig.Show: returns false - inputs (modelId={modelId})");
            }

            return false;
        }

        _model = model;
        _pivot.transform.localRotation = Quaternion.identity;
        _model.transform.SetParent(_pivot.transform, false);
        _model.transform.localPosition = Vector3.zero;
        _model.transform.localRotation = Quaternion.identity;
        int renderers = Prepare(_model);
        if (renderers == 0)
        {
            Log("KyViewerRig: model '" + modelId + "' has no renderers - nothing to see");
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewerRig.Show: returns false - inputs (modelId={modelId})");
            }

            return false;
        }

        Bounds raw = WorldBounds(_model);
        Vector3 local = raw.size;
        // the longest side across the view (world X): Y-long models turn -90 deg around Z (top to the right), Z-long
        // ones 90 deg around Y
        (Quaternion lay, string axis) = LayAcross(local);

        _model.transform.localRotation = lay;
        Bounds laid = WorldBounds(_model);
        _model.transform.position -=
            laid.center - _pivot.transform.position; // the model's centre on the pivot (the orbit's centre)
        Bounds placed = WorldBounds(_model);
        _halfWidth = placed.extents.x;
        _halfHeight =
            Mathf.Max(placed.extents.y, placed.extents.z); // y or z can face the camera after turning: keep the bigger
        _radius = placed.extents.magnitude;
        Log("KyViewerRig: showing '" + modelId + "': " + renderers + " renderer(s), size " + V(raw.size) +
            " m, longest axis " + axis
            + " laid across, centre offset " + V(placed.center - _pivot.transform.position) + " m, half width " +
            F(_halfWidth) + " / height " + F(_halfHeight)
            + " / radius " + F(_radius) + " m");
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.Show: returns true - inputs (modelId={modelId})");
        }

        return true;
    }

    /// The view's size in screen pixels; makes a new texture when it changed. Expected outcome: whether one exists.
    internal bool Resize(int widthPx, int heightPx)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.Resize(widthPx={widthPx}, heightPx={heightPx})");
        }

        if (_root == null)
        {
            Log("KyViewerRig: Resize after Dispose - ignored");
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewerRig.Resize: returns false - inputs (widthPx={widthPx}, heightPx={heightPx})");
            }

            return false;
        }

        int w = Mathf.Clamp(widthPx, 16, 4096), h = Mathf.Clamp(heightPx, 16, 4096);
        if (_texture != null && _texture.width == w && _texture.height == h)
        {
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewerRig.Resize: returns true - inputs (widthPx={widthPx}, heightPx={heightPx})");
            }

            return true;
        }

        if (_texture != null)
        {
            _camera.targetTexture = null;
            _texture.Release();
            Object.Destroy(_texture);
        }

        _texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        _texture.name = _rigName + "_Texture";
        _texture.antiAliasing = AntiAliasing4;
        _texture.Create();
        _camera.targetTexture = _texture;
        Log("KyViewerRig: texture " + w + "x" + h + " px (asked " + widthPx + "x" + heightPx + ")");
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.Resize: returns true - inputs (widthPx={widthPx}, heightPx={heightPx})");
        }

        return true;
    }

    /// Renders once from that view; `pan` = where the camera looks, as an offset from the model's centre in world axes,
    /// in view heights at zoom 1. Expected outcome: whether something was rendered.
    internal bool Render(float yawDeg, float pitchDeg, float zoom, float panX, float panY, float panZ)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.Render(yawDeg={yawDeg}, pitchDeg={pitchDeg}, zoom={zoom}, panX={panX}, " +
                          $"panY={panY}, panZ={panZ})");
        }

        if (_root == null || _texture == null)
        {
            Log("KyViewerRig: Render skipped (" + (_root == null ? "disposed" : "no texture yet") + ")");
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewerRig.Render: returns false - inputs (yawDeg={yawDeg}, pitchDeg={pitchDeg}, " +
                              $"zoom={zoom}, panX={panX}, panY={panY}, panZ={panZ})");
            }

            return false;
        }

        float aspect = (float)_texture.width / _texture.height;
        float fit = KyViewerMath.FitDistance(_halfWidth, _halfHeight, _radius, FieldOfView, aspect, _settings.Margin);
        float distance = fit / Mathf.Max(0.01f, zoom);
        // pan is in view heights at zoom 1: one of them = the height the camera sees at the model's centre when it
        // stands `fit` metres away
        float viewHeight = 2f * fit * Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
        Vector3 pan = new Vector3(panX, panY, panZ) * viewHeight;
        float x, y, z;
        KyViewerMath.Orbit(yawDeg, pitchDeg, distance, out x, out y, out z);
        Vector3
            target = _pivot.transform.position +
                     pan; // the point the camera looks at (the model's centre when not panned)
        _camera.transform.position = target + new Vector3(x, y, z);
        _camera.transform.LookAt(target, Vector3.up);
        // the nearest model point is at least this far from the camera; the near plane stays just in front of it
        _camera.nearClipPlane = Mathf.Clamp(distance - pan.magnitude - _radius * NearRadiusFactor, F0_01, MaxNearClip);
        RenderLit();
        _renders++;
        float now = Time.realtimeSinceStartup;
        if (now - _lastLog >= LogEverySeconds)
        {
            _lastLog = now;
            Log("KyViewerRig: render #" + _renders + " of " + (_modelId ?? "nothing") + ": yaw " + F(yawDeg) +
                " / pitch " + F(pitchDeg)
                + " deg, zoom x" + F(zoom) + ", fit " + F(fit) + " m, distance " + F(distance) + " m, aspect " +
                F(aspect) + ", pan " + V(pan) + " m (" + V(new Vector3(panX, panY, panZ))
                + " view heights of " + F(viewHeight) + " m), near " + F(_camera.nearClipPlane) + " m, model " +
                (_model != null ? "shown" : "none"));
        }

        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.Render: returns true - inputs (yawDeg={yawDeg}, pitchDeg={pitchDeg}, " +
                          $"zoom={zoom}, panX={panX}, panY={panY}, panZ={panZ})");
        }

        return true;
    }

    private static string F(float v)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.F(v={v})");
        }

        string toString = v.ToString("0.###", CultureInfo.InvariantCulture);
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.F: returns {toString}");
        }

        return toString;
    }

    private static string V(Vector3 v)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.V(v={v})");
        }

        string vResult = "(" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + ")";
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.V: returns {vResult}");
        }

        return vResult;
    }

    private void Log(string s)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.Log(s={s})");
        }

        if (_log != null)
        {
            _log(s);
        }
    }
}
