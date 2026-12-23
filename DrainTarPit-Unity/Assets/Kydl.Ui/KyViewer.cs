// KyViewer.cs - SHARED (KydlCore 1.3.0): a fixed-size view of one 3D model that the player turns, moves and zooms ...

using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

/// <summary>
///     SHARED (KydlCore 1.3.0): a fixed-size view of one 3D model. Left-drag turns it, right-drag moves it inside the
///     view, the mouse wheel and [+] / [-] zoom, [Reset] returns to the default view. Zoomed in, the model simply runs
///     past the edges. A mod makes the viewer inside <c>KySection.Hosted</c>, returns <see cref="Root" /> and calls
///     <see cref="Show(string, string)" />; KydlCore owns the camera, the lights, the layer and the look, and removes
///     everything when the page goes away.
/// </summary>
public sealed class KyViewer
{
    private const float MinUiScale = 0.25f;
    private const float MaxUiScale = 8f;
    private const int MarginTop10 = 10;
    private const int Frame4 = 4;
    private const int Left10 = 10;
    private const int Top6 = 6;
    private const int Bottom8 = 8;
    private const int Bottom4 = 4;
    private const int MinPixels = 16;

    // Layers tried for the model (high, unnamed ones); the first that has no name in the game is used.
    private const int FirstLayer = 31;
    private const int LastLayer = 24;

    private readonly VisualElement _buttons;
    private readonly Image _image;
    private readonly Label _name;
    private readonly KyViewerOrbit _orbit;
    private readonly KyViewerRig _rig;
    private int _dragButton = -1;
    private bool _dragging;
    private Vector2 _last;
    private string _modelId;
    private bool _panning; // the drag in progress: right button = pan, left button = rotate
    private int _pointer = -1;

    /// <summary>
    ///     Makes the view. <paramref name="makeModel" /> gets the id handed to <see cref="Show(string, string)" /> and
    ///     returns a new, inert object with the model (null = nothing to show). Without a maker the view only shows the
    ///     title and the "unavailable" text of the options.
    /// </summary>
    public KyViewer(Func<string, GameObject> makeModel, KyViewerOptions options)
    {
        options = options ?? new KyViewerOptions();
        KyViewerSettings settings = options.Settings ?? new KyViewerSettings();
        settings.Clamp(UiLog.Verbose);
        Root = Frame(settings.FrameHeight);
        if (makeModel == null)
        {
            Root.style.justifyContent = Justify.Center;
            Root.style.alignItems = Align.Center;
            _name = UiKit.TextLabel("", TextRole.SectionMuted);
            Root.Add(_name);
            Root.Add(UiKit.TextLabel(options.Unavailable ?? "", TextRole.Note));
            UiLog.Verbose("KyViewer: no model maker, only the title is shown");
            return;
        }

        _rig = new KyViewerRig(makeModel, PickLayer(), settings, UiKit.Track, UiLog.Verbose, options);
        _orbit = new KyViewerOrbit(settings, UiLog.Verbose);
        _image = new Image { name = "kydl-viewport-image", scaleMode = ScaleMode.StretchToFill };
        _image.style.position = Position.Absolute;
        _image.style.left = 0;
        _image.style.top = 0;
        _image.style.right = 0;
        _image.style.bottom = 0;
        Root.Add(_image);
        _name = Corner("", TextRole.Section);
        _name.style.top = Top6;
        Corner(options.Hint, TextRole.SmallNote).style.bottom = Bottom8;
        _buttons = new VisualElement { name = "kydl-viewport-buttons" };
        _buttons.style.position = Position.Absolute;
        _buttons.style.right = Top6;
        _buttons.style.bottom = Bottom4;
        _buttons.style.flexDirection = FlexDirection.Row;
        _buttons.Add(UiControls.Button("+", () => Changed(_orbit.StepZoom(1f), "zoom in button")));
        _buttons.Add(UiControls.Button("-", () => Changed(_orbit.StepZoom(-1f), "zoom out button")));
        _buttons.Add(UiControls.Button(options.ResetText ?? "Reset", () => Changed(_orbit.Reset(), "reset button")));
        Root.Add(_buttons);
        Listen();
        UiLog.Verbose("KyViewer: made (" + settings + ")");
    }

    /// <summary>The element to put on the page.</summary>
    public VisualElement Root { get; }

    /// <summary>
    ///     Shows that model from the default view, with that title in the corner. Expected outcome: whether a model is
    ///     shown.
    /// </summary>
    public bool Show(string modelId, string title)
    {
        UiLog.Verbose("KyViewer.Show('" + modelId + "'): from the default view");
        return Show(modelId, title, false);
    }

    /// <summary>
    ///     Shows that model; <paramref name="keepView" /> keeps the rotation, zoom and position the player chose (the
    ///     same thing in another pose). Expected outcome: whether a model is shown.
    /// </summary>
    public bool Show(string modelId, string title, bool keepView)
    {
        _modelId = modelId;
        _name.text = title ?? "";
        bool shown = _rig != null && _rig.Show(modelId);
        if (_rig != null)
        {
            if (!keepView)
            {
                _orbit.Reset();
            }

            Draw("model changed");
        }

        UiLog.Verbose("KyViewer.Show: '" + modelId + "' '" + title + "', view " + (keepView ? "kept" : "reset") +
                      ", model " + (shown ? "shown" : "NOT shown (see the KyViewerRig lines above)"));
        bool showResult = shown;
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewer.Show: returns {showResult}");
        }

        return showResult;
    }

    /// <summary>
    ///     Adds a button of the mod left of the zoom buttons. Expected outcome: the button (null when there is no 3D
    ///     view to act on).
    /// </summary>
    public Button AddButton(string text, Action onClick)
    {
        Button button = _buttons != null ? UiControls.Button(text, onClick) : null;
        if (button != null)
        {
            _buttons.Insert(0, button);
        }

        UiLog.Verbose("KyViewer.AddButton: '" + text + "' " + (button != null ? "added" : "left out, no 3D view"));
        return button;
    }

    private static VisualElement Frame(float height)
    {
        var frame = new VisualElement { name = "kydl-viewport" };
        frame.style.flexShrink = 0;
        frame.style.height = height;
        frame.style.marginTop = MarginTop10;
        frame.style.backgroundColor = UiKit.Track;
        UiKit.Borders(frame, 1, UiKit.Border);
        UiKit.Radius(frame, Frame4);
        frame.style.overflow = Overflow.Hidden; // what is zoomed past the frame is never shown
        UiLog.Verbose("KyViewer.Frame: " + height + " UI px high");
        return frame;
    }

    /// The first layer that has no name in the game (the game's own objects use named ones).
    private static int PickLayer()
    {
        int picked = FirstLayer;
        while (picked >= LastLayer && !string.IsNullOrEmpty(LayerMask.LayerToName(picked)))
        {
            picked--;
        }

        if (picked < LastLayer)
        {
            picked = FirstLayer;
            UiLog.Warn("KyViewer: layers " + LastLayer + ".." + FirstLayer + " all have names in the game - using " +
                       FirstLayer + "; the view may show other objects");
        }

        UiLog.Verbose("KyViewer.PickLayer: returns " + picked);
        return picked;
    }

    private Label Corner(string text, TextRole role)
    {
        Label label = UiKit.TextLabel(text ?? "", role);
        label.style.position = Position.Absolute;
        label.style.left = Left10;
        label.pickingMode = PickingMode.Ignore;
        Root.Add(label);
        UiLog.Verbose("KyViewer.Corner: '" + text + "' as " + role);
        return label;
    }

    private void Listen()
    {
        _image.RegisterCallback<PointerDownEvent>(OnDown);
        _image.RegisterCallback<PointerMoveEvent>(OnMove);
        _image.RegisterCallback<PointerUpEvent>(OnUp);
        _image.RegisterCallback<PointerCaptureOutEvent>(_ => EndDrag("capture lost"));
        Root.RegisterCallback<WheelEvent>(OnWheel);
        Root.RegisterCallback<GeometryChangedEvent>(_ => OnResized());
        Root.RegisterCallback<DetachFromPanelEvent>(_ => Teardown());
        UiLog.Verbose("KyViewer.Listen: mouse, wheel, size and close are watched");
    }

    private void OnDown(PointerDownEvent e)
    {
        if (e.button != 0 && e.button != 1)
        {
            // left = rotate, right = pan, other buttons are not ours
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewer.OnDown: returns - inputs (e={e})");
            }

            return;
        }

        if (_dragging)
        {
            UiLog.Verbose("KyViewer: button " + e.button + " pressed during a " +
                          (_panning ? "pan" : "rotate") + " drag (button " + _dragButton + ") - ignored");
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewer.OnDown: returns - inputs (e={e})");
            }

            return;
        }

        _dragging = true;
        _panning = e.button == 1;
        _dragButton = e.button;
        _pointer = e.pointerId;
        _last = new Vector2(e.position.x, e.position.y);
        _image.CapturePointer(e.pointerId);
        e.StopPropagation();
        UiLog.Verbose("KyViewer: " + (_panning ? "pan" : "rotate") + " drag started at " + P(_last) +
                      " (button " + e.button + ", pointer " + e.pointerId + ", frame " +
                      FrameHeightPx().ToString("0", CultureInfo.InvariantCulture) + " UI px high)");
    }

    private void OnMove(PointerMoveEvent e)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewer.OnMove(e={e})");
        }

        if (!_dragging || e.pointerId != _pointer)
        {
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewer.OnMove: returns - inputs (e={e})");
            }

            return;
        }

        var now = new Vector2(e.position.x, e.position.y);
        Vector2 d = now - _last;
        _last = now;
        if (d.sqrMagnitude <= 0f)
        {
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewer.OnMove: returns - inputs (e={e})");
            }

            return;
        }

        bool changed = _panning ? _orbit.Pan(d.x, d.y, FrameHeightPx()) : _orbit.Drag(d.x, d.y);
        if (changed)
        {
            Draw(null);
        }

        e.StopPropagation();
    }

    private void OnUp(PointerUpEvent e)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewer.OnUp(e={e})");
        }

        if (e.button != _dragButton || e.pointerId != _pointer)
        {
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewer.OnUp: returns - inputs (e={e})");
            }

            return;
        }

        if (_image.HasPointerCapture(e.pointerId))
        {
            _image.ReleasePointer(e.pointerId);
        }

        EndDrag("button " + e.button + " released");
        e.StopPropagation();
    }

    private void EndDrag(string why)
    {
        if (!_dragging)
        {
            if (UiLog.IsOn())
            {
                UiLog.Verbose($"KyViewer.EndDrag: returns - inputs (why={why})");
            }

            return;
        }

        _dragging = false;
        _pointer = -1;
        UiLog.Verbose("KyViewer: " + (_panning ? "pan" : "rotate") + " drag ended (" + why + "), view " +
                      _orbit);
        _panning = false;
        _dragButton = -1;
    }

    // The frame's height in UI pixels: what a dragged pixel is measured against, so the model follows the mouse.
    private float FrameHeightPx()
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose("KyViewer.FrameHeightPx()");
        }

        float frameHeightPx = Root.contentRect.height;
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewer.FrameHeightPx: returns {frameHeightPx}");
        }

        return frameHeightPx;
    }

    private void OnWheel(WheelEvent e)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewer.OnWheel(e={e})");
        }

        Changed(_orbit.Wheel(e.delta.y), "wheel " + e.delta.y.ToString("0.##", CultureInfo.InvariantCulture));
        e.StopPropagation(); // the window's scroll view must not scroll while zooming
    }

    private void OnResized()
    {
        Rect r = Root.contentRect;
        float scale = PixelsPerPoint();
        int w = Mathf.RoundToInt(r.width * scale), h = Mathf.RoundToInt(r.height * scale);
        if (w < MinPixels || h < MinPixels)
        {
            UiLog.Verbose("KyViewer: frame " + r.width + "x" + r.height +
                          " UI px is too small (hidden tab?), no texture");
            if (UiLog.IsOn())
            {
                UiLog.Verbose("KyViewer.OnResized: returns");
            }

            return;
        }

        UiLog.Verbose("KyViewer: frame " + r.width.ToString("0", CultureInfo.InvariantCulture) + "x" +
                      r.height.ToString("0", CultureInfo.InvariantCulture)
                      + " UI px x " + scale.ToString("0.###", CultureInfo.InvariantCulture) + " = " + w + "x" + h +
                      " screen px");
        if (_rig.Resize(w, h))
        {
            _image.image = _rig.Texture;
        }

        Draw("resized");
    }

    // UI points -> screen pixels of the shared panel (scaled from 1080 p by height, KydlCore.Ui UiKit).
    private static float PixelsPerPoint()
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose("KyViewer.PixelsPerPoint()");
        }

        PanelSettings s = UiKit.Settings;
        if (s == null || s.scaleMode != PanelScaleMode.ScaleWithScreenSize || s.referenceResolution.y <= 0)
        {
            if (UiLog.IsOn())
            {
                UiLog.Verbose("KyViewer.PixelsPerPoint: returns 1f");
            }

            return 1f;
        }

        float height = s.targetTexture != null ? s.targetTexture.height : Screen.height;
        float clamp = Mathf.Clamp(height / s.referenceResolution.y, MinUiScale, MaxUiScale);
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewer.PixelsPerPoint: returns {clamp}");
        }

        return clamp;
    }

    private void Changed(bool changed, string why)
    {
        if (changed)
        {
            Draw(why);
        }
        else
        {
            UiLog.Verbose("KyViewer: " + why + " - view unchanged (" + _orbit + ")");
        }
    }

    // `why` null = a drag step (the scene logs those throttled).
    private void Draw(string why)
    {
        bool done = _rig.Render(_orbit.Yaw, _orbit.Pitch, _orbit.Zoom, _orbit.PanX, _orbit.PanY, _orbit.PanZ);
        _image.MarkDirtyRepaint();
        if (why != null)
        {
            UiLog.Verbose("KyViewer: drawn after " + why + " (" + _orbit + ")" +
                          (done ? "" : " - scene did not render"));
        }
    }

    private void Teardown()
    {
        _image.image = null;
        _rig.Dispose();
        UiLog.Verbose("KyViewer: viewer closed, 3D scene of '" + _modelId + "' disposed");
    }

    private static string P(Vector2 v)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewer.P(v={v})");
        }

        return "(" + v.x.ToString("0", CultureInfo.InvariantCulture) + ", " +
               v.y.ToString("0", CultureInfo.InvariantCulture) + ")";
    }
}
