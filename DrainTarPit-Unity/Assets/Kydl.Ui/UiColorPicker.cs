// UiColorPicker.cs - SHARED (added 2026-10-26 for ChestDecor; user: "shared + brightness adjustments")

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

/// <summary>
///     SHARED (added 2026-10-26 for ChestDecor; user: "shared + brightness adjustments"). The FollowPlayer colour
///     editor of UiControls.ColorPicker (preview bar, preset swatches, Red / Green / Blue sliders, hex box) as an
///     object, with an optional BRIGHTNESS slider (0 - 100 %: the HSV value; hue and saturation stay, also through
///     black). Sliders are UiSlider objects that are moved, never rebuilt, so a drag is never cut off (the T-65 problem
///     of the older picker). `changed` gets "#RRGGBB". UiControls.ColorPicker is unchanged for the older menus.
/// </summary>
public sealed class UiColorPicker
{
    private const float Percent = 100f;
    private const float Half = 0.5f;
    private const float ThreeQuarters = 0.75f;
    private const int Height26 = 26;
    private const int _preview4 = 4;
    private const int MarginTop8 = 8;
    private const int MarginBottom4 = 4;
    private const int Width28 = 28;
    private const int Height28 = 28;
    private const int MarginRight6 = 6;
    private const int MarginTop4 = 4;
    private const int Sw4 = 4;
    private const int Sw2 = 2;
    private const int UiSlider255 = 255;
    private const float Times255 = 255f;
    private const float DivideBy255 = 255f;
    private const float F0_25 = 0.25f;
    private const int Hex7 = 7;
    private const int Width130 = 130;
    private const float V0_001 = 0.001f;
    private const float S0_001 = 0.001f;
    private const float Times100 = 100f;

    private static readonly string[] Palette =
    {
        "#FFFFFF", "#000000", "#E8D5A9", "#FFB85C", "#C0392B", "#E67E22", "#F1C40F", "#2ECC71", "#1ABC9C", "#00FFFF",
        "#3498DB", "#9B59B6", "#FF33FF", "#7F8C8D"
    };

    private readonly Action<string> _changed;
    private readonly TextField _hex;

    private readonly VisualElement _preview;
    private readonly UiSlider _r, _g, _b, _bright;
    private Color _c;
    private float _h, _s; // kept separately: at brightness 0 the colour alone has no hue / saturation

    /// <summary>
    ///     A colour editor starting at `hex` ("#RRGGBB"); `changed` gets "#RRGGBB" for every change made by the user;
    ///     `brightness` adds the 0 - 100 % brightness slider.
    /// </summary>
    public UiColorPicker(string hex, Action<string> changed, bool brightness)
    {
        _changed = changed;
        if (!ColorUtility.TryParseHtmlString(hex ?? "#FFFFFF", out _c))
        {
            _c = Color.white;
        }

        _c.a = 1f;
        float v;
        Color.RGBToHSV(_c, out _h, out _s, out v);

        Root = new VisualElement();
        Root.style.flexShrink = 0;
        _preview = new VisualElement();
        _preview.style.height = Height26;
        UiKit.Radius(_preview, _preview4);
        UiKit.Borders(_preview, 1, UiKit.Border);
        Root.Add(_preview);

        var pal = new VisualElement();
        pal.style.flexDirection = FlexDirection.Row;
        pal.style.flexWrap = Wrap.Wrap;
        pal.style.flexShrink = 0;
        pal.style.marginTop = MarginTop8;
        pal.style.marginBottom = MarginBottom4;
        foreach (string p in Palette)
        {
            Color pc;
            ColorUtility.TryParseHtmlString(p, out pc);
            var sw = new VisualElement();
            sw.style.width = Width28;
            sw.style.height = Height28;
            sw.style.marginRight = MarginRight6;
            sw.style.marginTop = MarginTop4;
            sw.style.backgroundColor = pc;
            UiKit.Radius(sw, Sw4);
            UiKit.Borders(sw, 1, UiKit.Border);
            sw.RegisterCallback<PointerEnterEvent>(e => UiKit.Borders(sw, Sw2, UiKit.Gold));
            sw.RegisterCallback<PointerLeaveEvent>(e => UiKit.Borders(sw, 1, UiKit.Border));
            sw.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0)
                {
                    UiLog.Verbose($"UiColorPicker: swatch {p} ignored, button {e.button}");
                    return;
                }

                UiLog.Verbose($"UiColorPicker: swatch {p}");
                SetColor(pc, true, true);
            });
            pal.Add(sw);
        }

        Root.Add(pal);

        _r = new UiSlider(0, UiSlider255, _c.r * Times255, "0", x =>
        {
            _c.r = x / DivideBy255;
            FromRgb();
        });
        _g = new UiSlider(0, UiSlider255, _c.g * Times255, "0", x =>
        {
            _c.g = x / DivideBy255;
            FromRgb();
        });
        _b = new UiSlider(0, UiSlider255, _c.b * Times255, "0", x =>
        {
            _c.b = x / DivideBy255;
            FromRgb();
        });
        Root.Add(UiControls.Row("Red", _r.Root));
        Root.Add(UiControls.Row("Green", _g.Root));
        Root.Add(UiControls.Row("Blue", _b.Root));
        if (brightness)
        {
            _bright = new UiSlider(0, Percent, v * Percent, "0", OnBrightness,
                new[] { 0f, F0_25, Half, ThreeQuarters, 1f });
            Root.Add(UiControls.Row("Brightness", _bright.Root));
        }

        _hex = UiControls.TextField(Hex, Hex7, OnHexTyped);
        _hex.style.width = Width130;
        _hex.style.flexGrow = 0;
        VisualElement hexRow = UiControls.Row("Hex", _hex);
        _hex.style.flexGrow = 0;
        Root.Add(hexRow);
        Show(true);
    }

    /// <summary>The colour editor element to add to a parent.</summary>
    public VisualElement Root { get; }

    /// <summary>The colour as "#RRGGBB".</summary>
    public string Hex => $"#{ColorUtility.ToHtmlStringRGB(_c)}";

    /// <summary>The colour.</summary>
    public Color Color => _c;

    private void OnBrightness(float percent)
    {
        float v = Mathf.Clamp01(percent / 100f);
        var c = Color.HSVToRGB(_h, _s, v);
        c.a = 1f;
        _c = c;
        UiLog.Verbose($"UiColorPicker: brightness {percent.ToString("0")}% -> {Hex}");
        Show(false, true);
        _changed?.Invoke(Hex);
    }

    private void FromRgb()
    {
        if (UiLog.On)
        {
            UiLog.Verbose("UiColorPicker.FromRgb()");
        }

        float v, h, s;
        Color.RGBToHSV(_c, out h, out s, out v);
        if (v > V0_001 && s > S0_001)
        {
            _h = h;
            _s = s;
        }
        else if (v > V0_001)
        {
            _s = s; // grey: hue undefined, keep the last one
        }
        else
        {
            // no other case needs anything here
        }

        Show(false);
        _changed?.Invoke(Hex);
    }

    private void OnHexTyped(string text)
    {
        Color p;
        if (text == null || text.TrimStart('#').Length != 6 ||
            !ColorUtility.TryParseHtmlString(text.StartsWith("#") ? text : $"#{text}", out p))
        {
            if (UiLog.On)
            {
                UiLog.Verbose("UiColorPicker.OnHexTyped: returns (line 99)");
            }

            return;
        }

        if (ColorUtility.ToHtmlStringRGB(p) == ColorUtility.ToHtmlStringRGB(_c))
        {
            if (UiLog.On)
            {
                UiLog.Verbose("UiColorPicker.OnHexTyped: returns (line 100)");
            }

            return;
        }

        UiLog.Verbose($"UiColorPicker: hex typed {text}");
        SetColor(p, false, true);
    }

    /// Shows the colour on the sliders, the preview and the hex box. `keepRgb` = the RGB sliders already show it (they
    /// are being dragged).
    private void Show(bool all, bool fromBrightness = false)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiColorPicker.Show(all={UiLog.Shown(all)}, fromBrightness={UiLog.Shown(fromBrightness)})");
        }

        _preview.style.backgroundColor = _c;
        if (all || fromBrightness)
        {
            _r.SetValueWithoutNotify(_c.r * Times255);
            _g.SetValueWithoutNotify(_c.g * Times255);
            _b.SetValueWithoutNotify(_c.b * Times255);
        }

        if (_bright != null && !fromBrightness)
        {
            float h, s, v;
            Color.RGBToHSV(_c, out h, out s, out v);
            _bright.SetValueWithoutNotify(v * Times100);
        }

        _hex.SetValueWithoutNotify(Hex);
    }

    private void SetColor(Color c, bool updateHex, bool notify)
    {
        if (UiLog.On)
        {
            UiLog.Verbose(
                $"UiColorPicker.SetColor(c={UiLog.Shown(c)}, updateHex={UiLog.Shown(updateHex)}, " +
                $"notify={UiLog.Shown(notify)})");
        }

        c.a = 1f;
        _c = c;
        float h, s, v;
        Color.RGBToHSV(_c, out h, out s, out v);
        if (v > V0_001 && s > S0_001)
        {
            _h = h;
            _s = s;
        }
        else if (v > V0_001)
        {
            _s = s;
        }
        else
        {
            // no other case needs anything here
        }

        Show(true);
        if (!updateHex)
        {
            _hex.SetValueWithoutNotify(_hex.value);
        }

        if (notify)
        {
            _changed?.Invoke(Hex);
        }
    }

    /// Shows another colour (e.g. a different part was selected) without calling `changed`. Expected outcome: Hex
    /// equals the given colour.
    public bool Set(Color c)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiColorPicker.Set(c={UiLog.Shown(c)})");
        }

        SetColor(c, true, false);
        {
            bool toHtmlStringRGB = ColorUtility.ToHtmlStringRGB(_c) ==
                                   ColorUtility.ToHtmlStringRGB(new Color(c.r, c.g, c.b, 1f));
            if (UiLog.On)
            {
                UiLog.Verbose($"UiColorPicker.Set: returns {UiLog.Shown(toHtmlStringRGB)} (line 131)");
            }

            return toHtmlStringRGB;
        }
    }
}
