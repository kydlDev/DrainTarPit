// UiScroll.cs - T-56R (user: "add a scroll bar so we can see all options"; the font / alignment lists showed empty
// lines): a s

using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

/// <summary>
///     T-56R (user: "add a scroll bar so we can see all options"; the font / alignment lists showed empty lines): a
///     scroll area made by hand. Unity's ScrollView needs the default theme for its scrollbar and its content layout; a
///     game build has no theme, so its children were squeezed into the window (the empty lines) and no bar was drawn.
///     Here the content is an absolute child that is never squeezed, moved by the mouse wheel or the bar on the right
///     (drag the handle or click the track).
/// </summary>
public sealed class UiScroll
{
    private const int MinHeight40 = 40;
    private const int MarginLeft4 = 4;
    private const int MarginRight4 = 4;
    private const int MarginTop6 = 6;
    private const int MarginBottom6 = 6;
    private const float DivideBy2 = 2f;
    private const float DivideBy3 = 3f;
    private const float Times0_9 = 0.9f;

    private const float BarWidth = 8f, WheelStep = 60f, MinThumb = 28f;

    private readonly string _name;

    private readonly VisualElement _viewport, _bar, _thumb;
    private float _offset;

    /// <summary>Makes a scroll area; `name` only labels its log lines.</summary>
    public UiScroll(string name)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiScroll.UiScroll(name={UiLog.Shown(name)})");
        }

        _name = name;
        Root = new VisualElement { name = "kydl-scroll", userData = this };
        Root.style.flexDirection = FlexDirection.Row;
        Root.style.flexGrow = 1;
        Root.style.flexShrink = 1;
        Root.style.minHeight = MinHeight40;

        _viewport = new VisualElement();
        _viewport.style.flexGrow = 1;
        _viewport.style.flexShrink = 1;
        _viewport.style.overflow = Overflow.Hidden;
        Root.Add(_viewport);

        Content = new VisualElement();
        Content.style.position = Position.Absolute;
        Content.style.left = 0;
        Content.style.right = 0;
        Content.style.top = 0;
        Content.style.flexDirection = FlexDirection.Column;
        _viewport.Add(Content);

        // T-58: FollowPlayer's slim bar - dark track, gold handle
        _bar = new VisualElement();
        _bar.style.width = BarWidth;
        _bar.style.flexShrink = 0;
        _bar.style.marginLeft = MarginLeft4;
        _bar.style.marginRight = MarginRight4;
        _bar.style.marginTop = MarginTop6;
        _bar.style.marginBottom = MarginBottom6;
        _bar.style.backgroundColor = UiKit.Track;
        UiKit.Radius(_bar, BarWidth / DivideBy2);
        _thumb = new VisualElement();
        _thumb.style.position = Position.Absolute;
        _thumb.style.left = 0;
        _thumb.style.right = 0;
        _thumb.style.top = 0;
        _thumb.style.height = MinThumb;
        _thumb.style.backgroundColor = UiKit.GoldDim;
        UiKit.Radius(_thumb, BarWidth / DivideBy2);
        _thumb.RegisterCallback<PointerEnterEvent>(e => _thumb.style.backgroundColor = UiKit.Gold);
        _thumb.RegisterCallback<PointerLeaveEvent>(e => _thumb.style.backgroundColor = UiKit.GoldDim);
        _bar.Add(_thumb);
        Root.Add(_bar);

        _viewport.RegisterCallback<GeometryChangedEvent>(e => Clamp());
        Content.RegisterCallback<GeometryChangedEvent>(e => Clamp());
        Root.RegisterCallback<WheelEvent>(e =>
        {
            ScrollBy(e.delta.y * WheelStep / DivideBy3);
            e.StopPropagation();
        });
        Drag();
    }

    /// <summary>The scrolled content: add the items that should scroll here.</summary>
    public VisualElement Content { get; }

    /// <summary>The scroll area's root: add this to the parent element.</summary>
    public VisualElement Root { get; }

    private float ContentH => Content.layout.height;
    private float ViewH => _viewport.layout.height;

    private float Max
    {
        get
        {
            float m = ContentH - ViewH;
            return m > 0f && !float.IsNaN(m) ? m : 0f;
        }
    }

    /// <summary>Scrolls by d px (positive = down); the offset stays inside the content.</summary>
    public void ScrollBy(float d)
    {
        UiLog.Verbose("UiScroll.ScrollBy");
        _offset += d;
        Clamp();
    }

    /// <summary>Scrolls to y px from the top; the offset stays inside the content.</summary>
    public void ScrollTo(float y)
    {
        UiLog.Verbose("UiScroll.ScrollTo");
        _offset = y;
        Clamp();
    }

    /// <summary>
    ///     KydlCore D-176 (gamepad focus): scrolls just enough that <paramref name="element" /> (inside the content) is
    ///     fully in view, with a small margin.
    /// </summary>
    public void Reveal(VisualElement element)
    {
        if (element == null)
        {
            if (UiLog.On)
            {
                UiLog.Verbose($"UiScroll.Reveal: returns (line 75) - inputs (element={element})");
            }

            return;
        }

        Rect view = _viewport.worldBound, e = element.worldBound;
        const float margin = 12f;
        if (float.IsNaN(view.height) || float.IsNaN(e.height))
        {
            if (UiLog.On)
            {
                UiLog.Verbose($"UiScroll.Reveal: returns (line 78) - inputs (element={element})");
            }

            return;
        }

        if (e.yMax > view.yMax - margin)
        {
            ScrollBy(e.yMax - view.yMax + margin);
        }
        else if (e.yMin < view.yMin + margin)
        {
            ScrollBy(e.yMin - view.yMin - margin);
        }
        else
        {
            // no other case needs anything here
        }

        if (UiLog.On)
        {
            UiLog.Verbose(
                $"UiScroll '{_name}': revealed '{element.name}' (offset {_offset.ToString("0")} " +
                $"of {Max.ToString("0")})");
        }
    }

    /// Keeps the offset in range, moves the content, sizes and places the handle; the bar hides when everything fits.
    private void Clamp()
    {
        if (UiLog.On)
        {
            UiLog.Verbose("UiScroll.Clamp()");
        }

        float max = Max;
        _offset = Mathf.Clamp(_offset, 0f, max);
        Content.style.top = -_offset;
        bool needed = max > 0.5f;
        // hidden, not display:none: the bar keeps its width, so showing or hiding it never changes the width of the
        // content (a grid of square icons grows and shrinks with that width - the bar flipping on and off every frame
        // made the layout loop: "Layout update is struggling", hundreds of errors per run)
        _bar.style.visibility = needed ? Visibility.Visible : Visibility.Hidden;
        if (!needed)
        {
            if (UiLog.On)
            {
                UiLog.Verbose("UiScroll.Clamp: returns (line 93)");
            }

            return;
        }

        float track = _bar.layout.height;
        if (float.IsNaN(track) || track <= 0f)
        {
            if (UiLog.On)
            {
                UiLog.Verbose("UiScroll.Clamp: returns (line 95)");
            }

            return;
        }

        float h = Mathf.Max(MinThumb, track * ViewH / Mathf.Max(1f, ContentH));
        _thumb.style.height = h;
        _thumb.style.top = (track - h) * (_offset / max);
    }

    private void Drag()
    {
        bool dragging = false;
        float startY = 0f, startOffset = 0f;
        _thumb.RegisterCallback<PointerDownEvent>(e =>
        {
            if (e.button == 0)
            {
                dragging = true;
                startY = e.position.y;
                startOffset = _offset;
                _thumb.CapturePointer(e.pointerId);
                e.StopPropagation();
            }
        });
        _thumb.RegisterCallback<PointerMoveEvent>(e =>
        {
            if (dragging)
            {
                DragTo(startOffset, startY, e.position.y);
            }
        });
        _thumb.RegisterCallback<PointerUpEvent>(e =>
        {
            if (dragging)
            {
                dragging = false;
                _thumb.ReleasePointer(e.pointerId);
                UiLog.Verbose($"UiScroll '{_name}': dragged to {_offset.ToString("0")} of {Max.ToString("0")}");
            }
        });
        // a click on the track pages up / down
        _bar.RegisterCallback<PointerDownEvent>(e =>
        {
            if (e.target == _bar)
            {
                ScrollBy(e.localPosition.y < _thumb.layout.y ? -ViewH * Times0_9 : ViewH * Times0_9);
            }
        });
    }

    // the thumb follows the pointer: its way on the track is the way through the content
    private void DragTo(float startOffset, float startY, float y)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiScroll.DragTo(y={y})");
        }

        float track = _bar.layout.height - _thumb.layout.height;
        if (track > 1f)
        {
            ScrollTo(startOffset + (y - startY) / track * Max);
        }
    }
}
