// UiControls.ColorPicker.cs - the ui controls color picker

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

public static partial class UiControls
{
    private const int Height26 = 26;
    private const int Preview4 = 4;
    private const int MarginTop8 = 8;
    private const int Slider255 = 255;
    private const float Times255 = 255f;
    private const float DivideBy255 = 255f;
    private const int C7 = 7;
    private const int Width130 = 130;
    private const int Width28 = 28;
    private const int Height28 = 28;
    private const int S4 = 4;
    private const int S2 = 2;

    private static readonly string[] Channels = { "Red", "Green", "Blue" };

    private static VisualElement ColorFrame(out VisualElement preview, out VisualElement pal, out VisualElement sliders)
    {
        var box = new VisualElement();
        box.style.flexShrink = 0;
        preview = new VisualElement();
        preview.style.height = Height26;
        UiKit.Radius(preview, Preview4);
        UiKit.Borders(preview, 1, UiKit.Border);
        box.Add(preview);

        pal = new VisualElement();
        pal.style.flexDirection = FlexDirection.Row;
        pal.style.flexWrap = Wrap.Wrap;
        pal.style.flexShrink = 0;
        pal.style.marginTop = MarginTop8;
        pal.style.marginBottom = MarginBottom4;
        box.Add(pal);
        sliders = new VisualElement();
        sliders.style.flexShrink = 0;
        box.Add(sliders);

        UiLog.Verbose("UiControls.ColorFrame");
        return box;
    }

    /// FollowPlayer's colour editor: preview bar, preset swatches, Red / Green / Blue sliders, hex box. `changed` gets
    /// "#RRGGBB".
    public static (VisualElement Root, Action<string> Set) ColorPicker(string hex, Action<string> changed)
    {
        changed = UiLog.Wrap(changed);
        VisualElement box = ColorFrame(out VisualElement preview, out VisualElement pal, out VisualElement sliders);
        Color c = ParsedOrWhite(hex ?? "#FFFFFF");
        TextField field = null;

        void Apply(bool fromField)
        {
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Apply(fromField={UiLog.Shown(fromField)})");
            }

            string h = $"#{ColorUtility.ToHtmlStringRGB(c)}";
            preview.style.backgroundColor = c;
            // T-65 (user: the Red / Green / Blue sliders did not slide like the spacing one): `field.value = h` inside
            // a drag sends its change event LATER (UI Toolkit queues events sent while one is handled), so the hex box
            // rebuilt the sliders and the slider being dragged was thrown away after the first step.
            // SetValueWithoutNotify sends nothing.
            MirrorHex(field, fromField, h);
            changed?.Invoke(h);
        }

        void SetChannel(int channel, float v)
        {
            UiLog.Verbose($"UiControls.SetChannel({channel})");
            c[channel] = v / DivideBy255;
            Apply(false);
        }

        void RebuildSliders()
        {
            if (UiLog.On)
            {
                UiLog.Verbose("UiControls.RebuildSliders()");
            }

            sliders.Clear();
            for (int i = 0; i < Channels.Length; i++)
            {
                int channel = i;
                sliders.Add(ChannelRow(Channels[channel], c[channel], v => SetChannel(channel, v)));
            }
        }

        foreach (string p in Palette)
        {
            pal.Add(Swatch(p, pc =>
            {
                c = pc;
                RebuildSliders();
                Apply(false);
            }));
        }

        field = TextField($"#{ColorUtility.ToHtmlStringRGB(c)}", C7, v =>
        {
            Color p;
            if (HexChanged(v, c, out p))
            {
                c = p;
                RebuildSliders();
                Apply(true);
                UiLog.Verbose($"Ui: colour typed {v}, sliders set");
            }
        });
        field.style.width = Width130;
        field.style.flexGrow = 0;
        box.Add(Row("Hex", field));
        RebuildSliders();
        preview.style.backgroundColor = c;
        Action<string> set = h =>
        {
            Color p;
            if (ColorUtility.TryParseHtmlString(h, out p))
            {
                c = p;
                RebuildSliders();
                field.SetValueWithoutNotify(h);
                preview.style.backgroundColor = c;
            }
        };
        {
            VisualElement colorPicker = box;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.ColorPicker: returns {UiLog.Shown(colorPicker)} (line 371)");
            }

            return (colorPicker, set);
        }
    }

    private static VisualElement ChannelRow(string name, float value, Action<float> changed)
    {
        UiLog.Verbose($"UiControls.ChannelRow({name})");
        return Row(name, Slider(0, Slider255, value * Times255, "0", changed));
    }

    private static Color ParsedOrWhite(string hex)
    {
        Color c;
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.ParsedOrWhite({hex})");
        }

        return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.white;
    }

    // the hex box shows the colour the sliders made; a colour typed in it is not written back (T-65)
    private static void MirrorHex(TextField field, bool fromField, string h)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.MirrorHex({h})");
        }

        if (!fromField && field != null)
        {
            field.SetValueWithoutNotify(h);
        }
    }

    // a typed hex that is a usable colour and not the one already shown
    private static bool HexChanged(string v, Color current, out Color p)
    {
        bool changed = HexColor(v, out p) && ColorUtility.ToHtmlStringRGB(p) != ColorUtility.ToHtmlStringRGB(current);
        UiLog.Verbose(
            $"Ui: colour " +
            $"hex {v} {(changed ? "is a new colour" : "is not usable or the current colour, sliders kept")}");
        return changed;
    }

    // six hex digits, with or without the hash
    private static bool HexColor(string v, out Color p)
    {
        p = Color.white;
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.HexColor({v})");
        }

        return v.TrimStart('#').Length == 6 && ColorUtility.TryParseHtmlString(v.StartsWith("#") ? v : $"#{v}", out p);
    }

    private static VisualElement Swatch(string p, Action<Color> pick)
    {
        Color pc;
        ColorUtility.TryParseHtmlString(p, out pc);
        var s = new VisualElement();
        s.style.width = Width28;
        s.style.height = Height28;
        s.style.marginRight = MarginRight6;
        s.style.marginTop = MarginTop4;
        s.style.backgroundColor = pc;
        UiKit.Radius(s, S4);
        UiKit.Borders(s, 1, UiKit.Border);
        s.RegisterCallback<PointerEnterEvent>(e => UiKit.Borders(s, S2, UiKit.Gold));
        s.RegisterCallback<PointerLeaveEvent>(e => UiKit.Borders(s, 1, UiKit.Border));
        s.RegisterCallback(Owned<PointerDownEvent>(e => pick(pc)));
        string swatchOwner = UiLog.Owner;
        UiPad.Mark(s, () => UiLog.Within(swatchOwner, () =>
        {
            pick(pc);
            UiLog.Verbose("UiControls.Swatch returns");
            return p;
        }), null, () => $"Colour {p}"); // D-176
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.Swatch({p})");
        }

        return s;
    }
}
