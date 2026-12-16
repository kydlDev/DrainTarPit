// UiControls.cs - T-023 / T-58: the controls of the mod's menus in the FollowPlayer look (UiKit): flat buttons (primary
// = gold),

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

/// <summary>
///     T-023 / T-58: the controls of the mod's menus in the FollowPlayer look (UiKit): flat buttons (primary = gold),
///     upper-case section titles, pill switches, thin sliders with a round handle and a typed number box, drop-downs,
///     text fields, a colour editor. Plain VisualElements with inline styles (no theme needed). Nothing shrinks
///     (flexShrink 0): the window scrolls instead.
/// </summary>
public static partial class UiControls
{
    private const float PercentScale = 100f;
    private const int PadSide10 = 10;
    private const int PadTop5 = 5;
    private const int RowSide8 = 8;
    private const int KnobOn = 24;
    private const int PadTop6 = 6;
    private const int B4 = 4;
    private const int B14 = 14;
    private const int MarginLeft3 = 3;
    private const int MarginRight3 = 3;
    private const int MarginTop3 = 3;
    private const int MarginBottom3 = 3;
    private const int B5 = 5;
    private const int MarginTop16 = 16;
    private const int MarginBottom6 = 6;
    private const float LetterSpacing1_5 = 1.5f;
    private const int MarginTop4 = 4;
    private const int MarginTop2 = 2;
    private const int MarginBottom2 = 2;
    private const int MarginBottom4 = 4;
    private const int Width170 = 170;
    private const int Input4 = 4;
    private const int Input8 = 8;
    private const int Row5 = 5;
    private const int Row4 = 4;
    private const int MarginRight6 = 6;
    private const int Width44 = 44;
    private const int Height22 = 22;
    private const int MarginRight8 = 8;
    private const int Sw11 = 11;
    private const int Top2 = 2;
    private const int Width16 = 16;
    private const int Height16 = 16;
    private const int Knob8 = 8;
    private const int State2 = 2;

    // --- button
    // ---------------------------------------------------------------------------------------------------------
    private const float PressDim = 0.35f; // share of black mixed in while the button is pressed (D-048)

    private const long
        PressFeedbackMs = 120; // the dimmed look stays this long after the release, so a quick click is still seen

    // --- drop-down
    // --------------------------------------------------------------------------------------------------------
    private const float ItemHeight = 40f, ListMax = 400f;

    // --- colour
    // -----------------------------------------------------------------------------------------------------------
    private static readonly string[] Palette =
    {
        "#FFFFFF", "#000000", "#E8D5A9", "#FFB85C", "#C0392B", "#E67E22", "#F1C40F", "#2ECC71", "#1ABC9C", "#00FFFF",
        "#3498DB", "#9B59B6", "#FF33FF", "#7F8C8D"
    };

    /// <summary>Same as the full overload; primary take their default values (false).</summary>
    public static Button Button(string text, Action onClick)
    {
        UiLog.Verbose("UiControls.Button: overload without primary (defaults used)");
        return Button(text, onClick, false);
    }

    /// A gold (primary) or dark push button; logs every press. The KydlCore build also dims it while it is pressed and
    /// draws a thin red border while the pointer is over it (D-048).
    public static Button Button(string text, Action onClick, bool primary)
    {
        Action click = UiLog.Wrap(() =>
        {
            UiLog.Verbose($"Ui: button '{text}' pressed");
            onClick?.Invoke();
        });
        var b = new Button(click) { text = text };
        UiPad.Mark(b, click, null, () => $"Button '{b.text}'"); // D-176: A on a gamepad presses it
        Color bg = primary ? UiKit.GoldDim : UiKit.PanelLight, hot = primary ? UiKit.Gold : UiKit.PanelHover;
        b.style.backgroundColor = bg;
        b.style.color = primary ? UiKit.OnDark : UiKit.Text;
        b.style.fontSize = UiKit.ButtonSize;
        UiKit.Borders(b, 1, UiKit.Border);
        UiKit.Radius(b, B4);
        UiKit.Pad(b, PadTop6, B14);
        b.style.flexShrink = 0;
        b.style.marginLeft = MarginLeft3;
        b.style.marginRight = MarginRight3;
        b.style.marginTop = MarginTop3;
        b.style.marginBottom = MarginBottom3;
        UiKit.Fade(b, "background-color");
        bool hovered = false, pressed = false;
        Action show = () =>
        {
            Color idle = hovered ? hot : bg;
            b.style.backgroundColor = pressed ? Color.Lerp(hot, Color.black, PressDim) : idle;
            UiKit.Borders(b, 1, hovered ? UiKit.TabColor : UiKit.Border);
        };
        b.RegisterCallback<PointerEnterEvent>(e =>
        {
            hovered = true;
            show();
        });
        b.RegisterCallback<PointerLeaveEvent>(e =>
        {
            hovered = false;
            pressed = false;
            show();
        });
        b.RegisterCallback<PointerDownEvent>(e =>
        {
            pressed = true;
            show();
            UiLog.Verbose(
                $"Ui: button '{text}' down, dimmed {(PressDim * PercentScale).ToString("0")}% for at " +
                $"least {PressFeedbackMs} " +
                $"ms");
        });
        b.RegisterCallback<PointerUpEvent>(e => b.schedule.Execute(() =>
        {
            pressed = false;
            show();
        }).StartingIn(PressFeedbackMs));
        {
            Button buttonResult = b;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Button: returns {UiLog.Shown(buttonResult)} (line 43)");
            }

            return buttonResult;
        }
    }

    /// A button that looks like an input field (dark, text on the left): the closed drop-down.
    public static Button Field(string text, Action onClick)
    {
        Action open = UiLog.Wrap(() =>
        {
            UiLog.Verbose($"Ui: field '{text}' opened");
            onClick?.Invoke();
        });
        var b = new Button(open) { text = text };
        UiPad.Mark(b, open, null, () => $"Field '{b.text}'"); // D-176: A on a gamepad opens it
        b.style.backgroundColor = UiKit.Track;
        b.style.color = UiKit.ValueColor;
        b.style.fontSize = UiKit.FontSize;
        UiKit.Borders(b, 1, UiKit.Border);
        UiKit.Radius(b, B4);
        UiKit.Pad(b, B5, PadSide10);
        b.style.unityTextAlign = TextAnchor.MiddleLeft;
        b.style.flexShrink = 0;
        b.style.marginLeft = 0;
        b.style.marginRight = 0;
        UiKit.Fade(b, "border-top-color", "border-bottom-color", "border-left-color", "border-right-color");
        b.RegisterCallback<PointerEnterEvent>(e => UiKit.Borders(b, 1, UiKit.Gold));
        b.RegisterCallback<PointerLeaveEvent>(e => UiKit.Borders(b, 1, UiKit.Border));
        {
            Button fieldResult = b;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Field: returns {UiLog.Shown(fieldResult)} (line 57)");
            }

            return fieldResult;
        }
    }

    // --- text
    // -------------------------------------------------------------------------------------------------------------
    /// A section title with a line under it (FollowPlayer's Section). Other mods: upper-case, NameColor. KydlCore
    /// build: the text as written (PascalCase) in TabColor, because a section is a settings tab (D-049).
    public static VisualElement Heading(string text)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.Heading(text={UiLog.Shown(text)})");
        }

        var s = new VisualElement();
        s.style.flexShrink = 0;
        s.style.marginTop = MarginTop16;
        s.style.marginBottom = MarginBottom6;
        Label head = UiKit.Label(text, UiKit.SectionSize, UiKit.TabColor, true);
        head.style.letterSpacing = LetterSpacing1_5;
        s.Add(head);
        var line = new VisualElement();
        line.style.height = 1;
        line.style.backgroundColor = UiKit.Border;
        line.style.marginTop = MarginTop4;
        s.Add(line);
        {
            VisualElement heading = s;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Heading: returns {UiLog.Shown(heading)} (line 71)");
            }

            return heading;
        }
    }

    /// A small dim wrapping text line (hints, explanations).
    public static Label Note(string text)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.Note(text={UiLog.Shown(text)})");
        }

        Label l = UiKit.Label(text, UiKit.SmallSize, UiKit.TextDim);
        l.style.whiteSpace = WhiteSpace.Normal;
        l.style.flexShrink = 0;
        l.style.marginTop = MarginTop2;
        l.style.marginBottom = MarginBottom2;
        {
            Label note = l;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Note: returns {UiLog.Shown(note)} (line 80)");
            }

            return note;
        }
    }

    /// A row: label on the left (fixed width), control on the right.
    public static VisualElement Row(string label, VisualElement control)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.Row(label={UiLog.Shown(label)}, control={UiLog.Shown(control)})");
        }

        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        r.style.alignItems = Align.Center;
        r.style.flexShrink = 0;
        r.style.marginTop = MarginTop4;
        r.style.marginBottom = MarginBottom4;
        Label l = UiKit.Label(label, UiKit.NameSize, UiKit.NameColor);
        l.style.width = Width170;
        l.style.flexShrink = 0;
        r.Add(l);
        control.style.flexGrow = 1;
        control.style.flexShrink = 1;
        r.Add(control);
        {
            VisualElement rowResult = r;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Row: returns {UiLog.Shown(rowResult)} (line 94)");
            }

            return rowResult;
        }
    }

    /// Puts the items side by side in one wrapping line.
    public static VisualElement Line(params VisualElement[] items)
    {
        if (UiLog.On)
        {
            UiLog.Verbose("UiControls.Line()");
        }

        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        r.style.flexWrap = Wrap.Wrap;
        r.style.alignItems = Align.Center;
        r.style.flexShrink = 0;
        foreach (VisualElement i in items)
        {
            r.Add(i);
        }

        {
            VisualElement lineResult = r;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Line: returns {UiLog.Shown(lineResult)} (line 104)");
            }

            return lineResult;
        }
    }

    // --- text field
    // -----------------------------------------------------------------------------------------------------
    /// A dark single-line text input; `changed` gets the new text on every edit.
    public static TextField TextField(string value, int maxLength, Action<string> changed)
    {
        changed = UiLog
            .Wrap(changed); // log lines of the callback belong to the mod whose tab built this control (UiLog.Owner)
        var f = new TextField { value = value ?? "", maxLength = maxLength };
        f.style.marginLeft = 0;
        f.style.marginRight = 0;
        f.style.marginTop = 0;
        f.style.marginBottom = 0;
        f.style.flexShrink = 0;
        StyleInput(f, UiKit.FontSize);
        f.RegisterValueChangedCallback(e => changed?.Invoke(e.newValue));
        UiPad.Mark(f, () => f.Focus(), null,
            () => $"TextField '{f.value}'"); // D-176: A on a gamepad puts the typing focus in it
        {
            TextField textField = f;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.TextField: returns {UiLog.Shown(textField)} (line 116)");
            }

            return textField;
        }
    }

    private static void StyleInput(TextField f, int size)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.StyleInput(f={UiLog.Shown(f)}, size={UiLog.Shown(size)})");
        }

        VisualElement input = f.Q(className: UnityEngine.UIElements.TextField.inputUssClassName) ?? f;
        input.style.backgroundColor = UiKit.Track;
        input.style.color = UiKit.ValueColor;
        input.style.fontSize = size;
        UiKit.Borders(input, 1, UiKit.Border);
        UiKit.Radius(input, Input4);
        UiKit.Pad(input, PadTop5, Input8);
        input.style.unityTextAlign = TextAnchor.MiddleLeft;
        f.RegisterCallback<FocusInEvent>(e => UiKit.Borders(input, 1, UiKit.Gold));
        f.RegisterCallback<FocusOutEvent>(e => UiKit.Borders(input, 1, UiKit.Border));
    }

    /// A pointer / key / panel handler that runs as the mod whose tab or window built the control (UiLog.Owner, D-071 /
    /// KydlCore D-086): the "Ui: ..." lines it writes carry that mod's tag and follow its debug switch, and controls it
    /// rebuilds (colour sliders) keep the owner.
    private static EventCallback<T> Owned<T>(EventCallback<T> handler) where T : EventBase<T>, new()
    {
        string owner = UiLog.Owner;
        // Stryker disable once Boolean : the bool is only the type argument of Within, nobody reads the result
        return e => UiLog.Within(owner, () =>
        {
            handler(e);
            UiLog.Verbose("UiControls.Owned returns");
            return true;
        });
    }

    // --- switch
    // -----------------------------------------------------------------------------------------------------------
    /// A pill switch with its label (FollowPlayer's toggle); click anywhere on it.
    public static VisualElement Toggle(string text, bool on, Action<bool> changed)
    {
        changed = UiLog.Wrap(changed);
        bool state = on;
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.Center;
        row.style.flexShrink = 0;
        UiKit.Pad(row, Row5, RowSide8);
        UiKit.Radius(row, Row4);
        row.style.marginRight = MarginRight6;
        UiKit.Fade(row, "background-color");

        var sw = new VisualElement();
        sw.pickingMode = PickingMode.Ignore;
        sw.style.width = Width44;
        sw.style.height = Height22;
        sw.style.flexShrink = 0;
        sw.style.marginRight = MarginRight8;
        UiKit.Radius(sw, Sw11);
        UiKit.Borders(sw, 1, UiKit.Border);
        UiKit.Fade(sw, "background-color");
        var knob = new VisualElement();
        knob.pickingMode = PickingMode.Ignore;
        knob.style.position = Position.Absolute;
        knob.style.top = Top2;
        knob.style.width = Width16;
        knob.style.height = Height16;
        UiKit.Radius(knob, Knob8);
        UiKit.Fade(knob, "left", "background-color");
        sw.Add(knob);
        row.Add(sw);
        row.Add(UiKit.Label(text, UiKit.NameSize, UiKit.NameColor));

        void Show()
        {
            UiLog.Verbose("UiControls.Show");
            ToggleLook(sw, knob, state);
        }

        row.RegisterCallback<PointerEnterEvent>(e => row.style.backgroundColor = UiKit.PanelLight);
        row.RegisterCallback<PointerLeaveEvent>(e => row.style.backgroundColor = Color.clear);

        void Flip()
        {
            state = !state;
            Show();
            UiLog.Verbose($"Ui: switch '{text}' {(state ? "on" : "off")}");
            changed?.Invoke(state);
        }

        row.RegisterCallback(Owned<PointerDownEvent>(e =>
        {
            if (e.button == 0)
            {
                Flip();
            }
        }));
        string owner = UiLog.Owner;
        UiPad.Mark(row, () => UiLog.Within(owner, () =>
        {
            Flip();
            UiLog.Verbose("UiControls.Toggle returns");
            return state;
        }), null, () => $"Toggle '{text}' {(state ? "on" : "off")}"); // D-176
        Show();
        {
            VisualElement toggleResult = row;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Toggle: returns {UiLog.Shown(toggleResult)} (line 177)");
            }

            return toggleResult;
        }
    }

    private static void ToggleLook(VisualElement sw, VisualElement knob, bool state)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.ToggleLook(state={state})");
        }

        sw.style.backgroundColor = state ? UiKit.GoldDim : UiKit.Track;
        knob.style.left = state ? KnobOn : State2;
        knob.style.backgroundColor = state ? UiKit.Gold : UiKit.TextDim;
    }
}
