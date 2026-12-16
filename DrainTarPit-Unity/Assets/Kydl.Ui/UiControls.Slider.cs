// UiControls.Slider.cs - D-176: one gamepad left / right step of a slider: a 20th of its range, at least 1 for a
// whole-number format ("

using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

public static partial class UiControls
{
    private const int MinHeight34 = 34;
    private const int Height24 = 24;
    private const int MarginRight10 = 10;
    private const int Height6 = 6;
    private const int Track3 = 3;
    private const int Fill3 = 3;
    private const int Top4 = 4;
    private const int MarginLeft8 = 8;
    private const int Handle8 = 8;
    private const int Width80 = 80;
    private const float Times100 = 100f;

    private static VisualElement SliderTrack(out VisualElement fill, out VisualElement handle)
    {
        var hit = new VisualElement();
        hit.style.flexGrow = 1;
        hit.style.height = Height24;
        hit.style.justifyContent = Justify.Center;
        hit.style.marginRight = MarginRight10;
        var track = new VisualElement();
        track.pickingMode = PickingMode.Ignore;
        track.style.height = Height6;
        UiKit.Radius(track, Track3);
        track.style.backgroundColor = UiKit.Track;
        UiKit.Borders(track, 1, UiKit.Border);
        hit.Add(track);
        fill = new VisualElement();
        fill.pickingMode = PickingMode.Ignore;
        fill.style.position = Position.Absolute;
        fill.style.left = 0;
        fill.style.top = 0;
        fill.style.bottom = 0;
        fill.style.backgroundColor = UiKit.GoldDim;
        UiKit.Radius(fill, Fill3);
        track.Add(fill);
        handle = new VisualElement();
        handle.pickingMode = PickingMode.Ignore;
        handle.style.position = Position.Absolute;
        handle.style.top = Top4;
        handle.style.width = Width16;
        handle.style.height = Height16;
        handle.style.marginLeft = -MarginLeft8;
        UiKit.Radius(handle, Handle8);
        handle.style.backgroundColor = UiKit.Gold;
        UiKit.Borders(handle, 1, UiKit.OnDark);
        hit.Add(handle);

        UiLog.Verbose("UiControls.SliderTrack");
        return hit;
    }

    private static TextField SliderInput()
    {
        var input = new TextField { maxLength = 8 };
        input.style.width = Width80;
        input.style.flexShrink = 0;
        input.style.marginLeft = 0;
        input.style.marginRight = 0;
        input.style.marginTop = 0;
        input.style.marginBottom = 0;
        StyleInput(input, UiKit.SmallSize + 1);

        UiLog.Verbose("UiControls.SliderInput");
        return input;
    }

    // D-176: A types a value, left / right step it
    private static void MarkSliderForPad(VisualElement box, TextField input, float step, string format,
        Func<float> get, Action<float> set)
    {
        string padOwner = UiLog.Owner;
        UiPad.Mark(box, () => input.Focus(),
            d => UiLog.Within(padOwner, () =>
            {
                set(get() + d * step);
                UiLog.Verbose($"Ui: slider set to {get().ToString(format)} (gamepad)");
                return get();
            }),
            () => $"Slider {get().ToString(format)}");
        UiLog.Verbose("UiControls.MarkSliderForPad");
    }

    // --- slider
    // -----------------------------------------------------------------------------------------------------------
    /// A thin slider with a round handle and a number box (type a value, Enter or click elsewhere applies it). `format`
    /// formats the value.
    public static VisualElement Slider(float min, float max, float value, string format, Action<float> changed)
    {
        changed = UiLog.Wrap(changed);
        var box = new VisualElement();
        box.style.flexDirection = FlexDirection.Row;
        box.style.alignItems = Align.Center;
        box.style.flexShrink = 0;
        box.style.minHeight = MinHeight34;

        VisualElement hit = SliderTrack(out VisualElement fill, out VisualElement handle);
        box.Add(hit);
        TextField input = SliderInput();
        box.Add(input);

        float v = Mathf.Clamp(value, min, max);
        bool editing = false;

        void Show()
        {
            UiLog.Verbose("UiControls.Show");
            SliderLook(fill, handle, input, min, max, v, editing ? null : v.ToString(format));
        }

        void Set(float nv)
        {
            UiLog.Verbose("UiControls.Set");
            v = Mathf.Clamp(nv, min, max);
            Show();
            changed?.Invoke(v);
        }

        void FromX(float x)
        {
            UiLog.Verbose("UiControls.FromX");
            float w = hit.resolvedStyle.width;
            if (w > 1f)
            {
                Set(Mathf.Lerp(min, max, Mathf.Clamp01(x / w)));
            }
        }

        void Commit()
        {
            UiLog.Verbose("UiControls.Commit");
            CommitTyped(input, () => v, format, Set, Show);
        }

        hit.RegisterCallback<PointerDownEvent>(e =>
        {
            hit.CapturePointer(e.pointerId);
            FromX(e.localPosition.x);
            e.StopPropagation();
        });
        hit.RegisterCallback<PointerMoveEvent>(e =>
        {
            if (hit.HasPointerCapture(e.pointerId))
            {
                FromX(e.localPosition.x);
            }
        });
        hit.RegisterCallback(Owned<PointerUpEvent>(e => ReleaseHit(hit, e.pointerId, v.ToString(format))));
        input.RegisterCallback<FocusInEvent>(e => editing = true);
        input.RegisterCallback(Owned<FocusOutEvent>(e =>
        {
            editing = false;
            Commit();
        }));
        input.RegisterCallback(Owned<KeyDownEvent>(e =>
        {
            if (IsEnter(e.keyCode))
            {
                e.StopPropagation();
                editing = false;
                Commit();
                input.Blur();
            }
        }));
        MarkSliderForPad(box, input, PadStep(min, max, format), format, () => v, Set);
        Show();
        {
            VisualElement sliderResult = box;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Slider: returns {UiLog.Shown(sliderResult)} (line 238)");
            }

            return sliderResult;
        }
    }

    private static bool IsEnter(KeyCode k)
    {
        UiLog.Verbose("UiControls.IsEnter returns");
        return k == KeyCode.Return || k == KeyCode.KeypadEnter;
    }

    private static void SliderLook(VisualElement fill, VisualElement handle, TextField input, float min, float max,
        float v, string text)
    {
        if (UiLog.On)
        {
            UiLog.Verbose("UiControls.SliderLook()");
        }

        float t = max > min ? Mathf.InverseLerp(min, max, v) : 0f;
        fill.style.width = Length.Percent(t * Times100);
        handle.style.left = Length.Percent(t * Times100);
        if (text != null)
        {
            input.SetValueWithoutNotify(text);
        }
    }

    // what was typed into the box: a number is taken, anything else is thrown away
    private static void CommitTyped(TextField input, Func<float> now, string format, Action<float> set, Action show)
    {
        float typed;
        string t = (input.value ?? "").Trim().Replace(',', '.');
        if (float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out typed))
        {
            set(typed);
            UiLog.Verbose($"Ui: slider typed {now().ToString(format)}");
        }
        else
        {
            UiLog.Verbose($"Ui: slider input '{input.value}' is not a number, kept {now().ToString(format)}");
            show();
        }
    }

    private static void ReleaseHit(VisualElement hit, int pointerId, string shown)
    {
        if (hit.HasPointerCapture(pointerId))
        {
            hit.ReleasePointer(pointerId);
            UiLog.Verbose($"Ui: slider set to {shown}");
        }
        else
        {
            UiLog.Verbose("Ui: slider release without capture ignored");
        }
    }

    /// <summary>
    ///     D-176: one gamepad left / right step of a slider: a 20th of its range, at least 1 for a whole-number format
    ///     ("0").
    /// </summary>
    internal static float PadStep(float min, float max, string format)
    {
        float range = Mathf.Abs(max - min), step = range / 20f;
        bool whole = format == "0" || format == "F0" || format == "N0";
        float fine = step > 0f ? step : 1f;
        float result = whole ? Mathf.Max(1f, Mathf.Round(step)) : fine;
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.PadStep(min={min}, max={max}, format={format}): returns {result}");
        }

        return result;
    }
}
