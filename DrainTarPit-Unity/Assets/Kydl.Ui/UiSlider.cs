// UiSlider.cs - SHARED (added 2026-10-26 for ChestDecor)

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

/// <summary>
///     SHARED (added 2026-10-26 for ChestDecor). The same thin slider as UiControls.Slider (round handle, typed number
///     box), but as an object the menu can change later: SetValueWithoutNotify, SetRange (min / max move with the
///     selection), Enabled, and optional clickable MARKS (dots under the track at fractions 0..1: a click puts the
///     handle there). UiControls.Slider is unchanged for the older menus.
/// </summary>
public sealed class UiSlider
{
    private const int InnerPad5 = 5;
    private const float PercentScale = 100f;
    private const int MinHeight34 = 34;
    private const int MarginRight10 = 10;
    private const int Height24 = 24;
    private const int Height6 = 6;
    private const int Track3 = 3;
    private const int _fill3 = 3;
    private const int Top4 = 4;
    private const int Width16 = 16;
    private const int Height16 = 16;
    private const int MarginLeft8 = 8;
    private const int _handle8 = 8;
    private const int Count16 = 16;
    private const int MaxLength8 = 8;
    private const int Width90 = 90;
    private const int Inner4 = 4;
    private const int Inner8 = 8;
    private const float F0_45 = 0.45f;
    private const int Width20 = 20;
    private const int MarginLeft10 = 10;
    private const float Times100 = 100f;
    private const int Width8 = 8;
    private const int Height8 = 8;
    private const int Dot4 = 4;

    private readonly Action<float> _changed;
    private readonly string _format;
    private bool _editing, _enabled = true;

    private VisualElement _hit, _fill, _handle, _marks;
    private TextField _input;

    /// <summary>Same as the full constructor; marks take their default values (null).</summary>
    public UiSlider(float min, float max, float value, string format, Action<float> changed)
        : this(min, max, value, format, changed, null)
    {
        UiLog.Verbose("UiSlider: overload without marks (defaults used)");
    }

    /// <summary>
    ///     A slider from `min` to `max` at `value`; `format` is the number format of the typed box; `changed` gets
    ///     every change made by the user; `marks` = dots under the track at fractions 0..1.
    /// </summary>
    public UiSlider(float min, float max, float value, string format, Action<float> changed, IList<float> marks)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiSlider({min}..{max}, {format})");
        }

        _format = format;
        _changed = changed;
        Min = Mathf.Min(min, max);
        Max = Mathf.Max(min, max);
        Root = new VisualElement();
        Root.style.flexDirection = FlexDirection.Row;
        Root.style.alignItems = Align.Center;
        Root.style.flexShrink = 0;
        Root.style.minHeight = MinHeight34;

        BuildTrack(marks);
        BuildInput();

        _hit.RegisterCallback<PointerDownEvent>(Press);
        _hit.RegisterCallback<PointerMoveEvent>(e =>
        {
            if (_hit.HasPointerCapture(e.pointerId))
            {
                FromX(e.localPosition.x);
            }
        });
        _hit.RegisterCallback<PointerUpEvent>(Release);
        Value = Mathf.Clamp(value, Min, Max);
        // KydlCore D-176: on a gamepad A types a value, left / right step it (a 20th of the range, the range may change
        // later)
        UiPad.Mark(Root, () => FocusInput(), d => PadBy(d),
            () => $"Slider {Text(Value)}{(_enabled ? "" : " (disabled)")}");
        Show();
    }

    /// <summary>The slider element to add to a parent.</summary>
    public VisualElement Root { get; }

    /// <summary>The current value.</summary>
    public float Value { get; private set; }

    /// <summary>The lowest value.</summary>
    public float Min { get; private set; }

    /// <summary>The highest value.</summary>
    public float Max { get; private set; }

    /// Greyed out and not draggable while false.
    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            Root.style.opacity = value ? 1f : F0_45;
            _input.isReadOnly = !value;
        }
    }

    private void BuildTrack(IList<float> marks)
    {
        UiLog.Verbose($"UiSlider.BuildTrack({(marks == null ? 0 : marks.Count)} mark(s))");
        var left = new VisualElement();
        left.style.flexGrow = 1;
        left.style.marginRight = MarginRight10;
        _hit = new VisualElement();
        _hit.style.height = Height24;
        _hit.style.justifyContent = Justify.Center;
        var track = new VisualElement();
        track.pickingMode = PickingMode.Ignore;
        track.style.height = Height6;
        UiKit.Radius(track, Track3);
        track.style.backgroundColor = UiKit.Track;
        UiKit.Borders(track, 1, UiKit.Border);
        _hit.Add(track);
        _fill = new VisualElement();
        _fill.pickingMode = PickingMode.Ignore;
        _fill.style.position = Position.Absolute;
        _fill.style.left = 0;
        _fill.style.top = 0;
        _fill.style.bottom = 0;
        _fill.style.backgroundColor = UiKit.GoldDim;
        UiKit.Radius(_fill, _fill3);
        track.Add(_fill);
        _handle = new VisualElement();
        _handle.pickingMode = PickingMode.Ignore;
        _handle.style.position = Position.Absolute;
        _handle.style.top = Top4;
        _handle.style.width = Width16;
        _handle.style.height = Height16;
        _handle.style.marginLeft = -MarginLeft8;
        UiKit.Radius(_handle, _handle8);
        _handle.style.backgroundColor = UiKit.Gold;
        UiKit.Borders(_handle, 1, UiKit.OnDark);
        _hit.Add(_handle);
        left.Add(_hit);
        _marks = new VisualElement();
        _marks.style.height = marks != null && marks.Count > 0 ? Count16 : 0;
        _marks.style.flexShrink = 0;
        left.Add(_marks);
        Root.Add(left);
        if (marks != null)
        {
            foreach (float f in marks)
            {
                AddMark(Mathf.Clamp01(f));
            }
        }
    }

    private void BuildInput()
    {
        UiLog.Verbose("UiSlider.BuildInput");
        _input = new TextField { maxLength = MaxLength8 };
        _input.style.width = Width90;
        _input.style.flexShrink = 0;
        _input.style.marginLeft = 0;
        _input.style.marginRight = 0;
        _input.style.marginTop = 0;
        _input.style.marginBottom = 0;
        VisualElement inner = _input.Q(className: TextField.inputUssClassName) ?? _input;
        inner.style.backgroundColor = UiKit.Track;
        inner.style.color = UiKit.ValueColor;
        inner.style.fontSize = UiKit.SmallSize + 1;
        UiKit.Borders(inner, 1, UiKit.Border);
        UiKit.Radius(inner, Inner4);
        UiKit.Pad(inner, InnerPad5, Inner8);
        _input.RegisterCallback<FocusInEvent>(e =>
        {
            _editing = true;
            UiKit.Borders(inner, 1, UiKit.Gold);
        });
        _input.RegisterCallback<FocusOutEvent>(e =>
        {
            _editing = false;
            UiKit.Borders(inner, 1, UiKit.Border);
            Commit();
        });
        _input.RegisterCallback<KeyDownEvent>(e =>
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                e.StopPropagation();
                _editing = false;
                Commit();
                _input.Blur();
            }
        });
        Root.Add(_input);
    }

    private void Press(PointerDownEvent e)
    {
        if (!_enabled)
        {
            UiLog.Verbose("UiSlider: press ignored (disabled)");
        }
        else
        {
            _hit.CapturePointer(e.pointerId);
            FromX(e.localPosition.x);
            e.StopPropagation();
        }
    }

    private void Release(PointerUpEvent e)
    {
        if (_hit.HasPointerCapture(e.pointerId))
        {
            _hit.ReleasePointer(e.pointerId);
            UiLog.Verbose($"UiSlider: set to {Text(Value)}");
        }
        else
        {
            UiLog.Verbose("UiSlider: release without capture ignored");
        }
    }

    private void FocusInput()
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiSlider.FocusInput(enabled={_enabled})");
        }

        if (_enabled)
        {
            _input.Focus();
        }
    }

    // gamepad left / right: a 20th of the range per step
    private void PadBy(float d)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiSlider.PadBy({d})");
        }

        if (_enabled)
        {
            Set(Value + d * UiControls.PadStep(Min, Max, _format));
            UiLog.Verbose($"UiSlider: set to {Text(Value)} (gamepad)");
        }
    }

    private void AddMark(float fraction)
    {
        var hit = new VisualElement();
        hit.style.position = Position.Absolute;
        hit.style.top = 0;
        hit.style.width = Width20;
        hit.style.height = Height16;
        hit.style.marginLeft = -MarginLeft10;
        hit.style.left = Length.Percent(fraction * Times100);
        hit.style.alignItems = Align.Center;
        hit.style.justifyContent = Justify.Center;
        var dot = new VisualElement();
        dot.pickingMode = PickingMode.Ignore;
        dot.style.width = Width8;
        dot.style.height = Height8;
        UiKit.Radius(dot, Dot4);
        dot.style.backgroundColor = UiKit.TextDim;
        hit.Add(dot);
        hit.RegisterCallback<PointerEnterEvent>(e => dot.style.backgroundColor = UiKit.Gold);
        hit.RegisterCallback<PointerLeaveEvent>(e => dot.style.backgroundColor = UiKit.TextDim);
        hit.RegisterCallback<PointerDownEvent>(e =>
        {
            if (e.button != 0 || !_enabled)
            {
                if (UiLog.On)
                {
                    UiLog.Verbose("UiSlider.AddMark: returns (line 94)");
                }

                return;
            }

            e.StopPropagation();
            UiLog.Verbose(
                $"UiSlider: mark {(fraction * PercentScale).ToString("0", CultureInfo.InvariantCulture)}% clicked");
            Set(Mathf.Lerp(Min, Max, fraction));
        });
        _marks.Add(hit);
    }

    private string Text(float v)
    {
        UiLog.Verbose("UiSlider.Text returns");
        return v.ToString(_format, CultureInfo.InvariantCulture);
    }

    private void Show()
    {
        if (UiLog.On)
        {
            UiLog.Verbose("UiSlider.Show()");
        }

        float t = Max > Min ? Mathf.InverseLerp(Min, Max, Value) : 0f;
        _fill.style.width = Length.Percent(t * Times100);
        _handle.style.left = Length.Percent(t * Times100);
        if (!_editing)
        {
            _input.SetValueWithoutNotify(Text(Value));
        }
    }

    private void Set(float v)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiSlider.Set(v={UiLog.Shown(v)})");
        }

        float nv = Mathf.Clamp(v, Min, Max);
        if (Mathf.Approximately(nv, Value))
        {
            Show();
            {
                if (UiLog.On)
                {
                    UiLog.Verbose("UiSlider.Set: returns (line 117)");
                }

                return;
            }
        }

        Value = nv;
        Show();
        _changed?.Invoke(Value);
    }

    private void FromX(float x)
    {
        UiLog.Verbose("UiSlider.FromX");
        float w = _hit.resolvedStyle.width;
        if (w > 1f)
        {
            Set(Mathf.Lerp(Min, Max, Mathf.Clamp01(x / w)));
        }
    }

    private void Commit()
    {
        float typed;
        string t = (_input.value ?? "").Trim().Replace(',', '.').TrimEnd('m', 'x', '°', ' ');
        if (float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out typed))
        {
            Set(typed);
            UiLog.Verbose($"UiSlider: typed {Text(Value)}");
        }
        else
        {
            UiLog.Verbose($"UiSlider: input '{_input.value}' is not a number, kept {Text(Value)}");
            Show();
        }
    }

    /// Puts the handle on `v` (clamped) without calling the change callback. Expected outcome: Value equals the clamped
    /// v.
    public bool SetValueWithoutNotify(float v)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiSlider.SetValueWithoutNotify(v={UiLog.Shown(v)})");
        }

        Value = Mathf.Clamp(v, Min, Max);
        Show();
        {
            bool approximately = Mathf.Approximately(Value, Mathf.Clamp(v, Min, Max));
            if (UiLog.On)
            {
                UiLog.Verbose($"UiSlider.SetValueWithoutNotify: returns {UiLog.Shown(approximately)} (line 138)");
            }

            return approximately;
        }
    }

    /// New range; the value is clamped into it (no callback). Expected outcome: Min <
    /// =
    /// Value <
    /// =
    /// Max.
    public bool SetRange(float min, float max)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiSlider.SetRange(min={UiLog.Shown(min)}, max={UiLog.Shown(max)})");
        }

        Min = Mathf.Min(min, max);
        Max = Mathf.Max(min, max);
        Value = Mathf.Clamp(Value, Min, Max);
        Show();
        {
            bool setRange = Value >= Min && Value <= Max;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiSlider.SetRange: returns {UiLog.Shown(setRange)} (line 148)");
            }

            return setRange;
        }
    }
}
