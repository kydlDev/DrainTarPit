// UiKit.Window.cs - The window frame of the kit (see UiKit): title bar, close button, body scroll, and dragging by the
// title

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

/// <summary>
///     The window frame of the kit (see UiKit): title bar, close button, body scroll, and dragging by the title.
/// </summary>
public static partial class UiKit
{
    private const int HeadPad12 = 12;
    private const int BodyPad18 = 18;
    private const int Width760 = 760;
    private const int Percent60 = 60;
    private const int Percent5 = 5;
    private const int W8 = 8;
    private const int W2 = 2;
    private const int Head18 = 18;
    private const float LetterSpacing2 = 2f;
    private const int Content14 = 14;
    private const int MarginTop4 = 4;
    private const int MarginBottom8 = 8;
    private const float Plus80 = 80f;

    // the close button shows a glyph, not a word: nothing to translate, and the shared kit needs no mod's UiText table
    private static readonly string CloseGlyph = "X"; // a sign, not a text to translate

    // --- window
    // ---------------------------------------------------------------------------------------------------------------
    /// A movable window (drag the title bar): fixed 70% of the screen high (the KydlCore build: 80%, D-048; taller
    /// content scrolls), 760 wide (at most 60%), its right side 5% from the right screen edge (user: so the sign stays
    /// visible while it is edited).
    public static (VisualElement Root, UiScroll Body) Window(string title, string footer, Action onClose)
    {
        var w = new VisualElement { name = "kydl-window" };
        w.style.position = Position.Absolute;
        w.style.width = Width760;
        w.style.maxWidth = Length.Percent(Percent60);
        w.style.height = Length.Percent(WindowHeight);
        w.style.right = Length.Percent(Percent5);
        w.style.left = StyleKeyword.Auto;
        w.style.top = Length.Percent(WindowTop);
        UiLog.Verbose(
            $"UiKit: window '{title}' opened 5% from the right edge, {WindowTop.ToString("0")}% from the top, " +
            $"{WindowHeight.ToString("0")}% of the screen high");
        w.style.backgroundColor = Panel;
        Radius(w, W8);
        Borders(w, W2, Border);
        w.style.borderTopColor = Gold; // accent
        w.style.flexDirection = FlexDirection.Column;
        w.pickingMode = PickingMode.Position;
        w.RegisterCallback<PointerDownEvent>(e => e.StopPropagation()); // clicks never reach the game

        var head = new VisualElement();
        head.style.flexDirection = FlexDirection.Row;
        head.style.justifyContent = Justify.SpaceBetween;
        head.style.alignItems = Align.Center;
        head.style.flexShrink = 0;
        Pad(head, HeadPad12, Head18);
        head.style.borderBottomWidth = 1;
        head.style.borderBottomColor = Border;
        Label t = Label(title, TitleSize, TabColor, true); // the mod name as written (PascalCase), red (D-048)
        t.style.letterSpacing = LetterSpacing2;
        head.Add(t);
        head.Add(UiControls.Button(CloseGlyph, onClose));
        w.Add(head);
        Drag(head, w);

        var body = new UiScroll(title);
        Pad(body.Content, Content14, BodyPad18);
        w.Add(body.Root);

        Label foot = Label(footer ?? "", SmallSize, TextDim);
        foot.style.alignSelf = Align.Center;
        foot.style.marginTop = MarginTop4;
        foot.style.marginBottom = MarginBottom8;
        foot.style.flexShrink = 0;
        w.Add(foot);
        {
            VisualElement windowResult = w;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiKit.Window: returns {UiLog.Shown(windowResult)} (line 350)");
            }

            return (windowResult, body);
        }
    }

    /// Dragging `handle` moves `target` (kept on screen).
    private static void Drag(VisualElement handle, VisualElement target)
    {
        bool dragging = false;
        Vector2 start = Vector2.zero, origin = Vector2.zero;
        handle.RegisterCallback<PointerDownEvent>(e =>
        {
            if (e.button == 0 && !(e.target is Button))
            {
                dragging = true;
                start = e.position;
                origin = new Vector2(target.layout.x, target.layout.y); // placed by right %: take the laid-out position
                target.style.right = StyleKeyword.Auto; // from now on placed by left / top
                handle.CapturePointer(e.pointerId);
            }
        });
        handle.RegisterCallback<PointerMoveEvent>(e =>
        {
            if (dragging)
            {
                PlaceWindow(target, origin + (Vector2)e.position - start);
            }
        });
        handle.RegisterCallback<PointerUpEvent>(e =>
        {
            if (dragging)
            {
                dragging = false;
                handle.ReleasePointer(e.pointerId);
                UiLog.Verbose(
                    $"UiKit: window moved to {target.resolvedStyle.left.ToString("0")}, " +
                    $"{target.resolvedStyle.top.ToString("0")}");
            }
        });
    }

    // the window follows the pointer but keeps a strip of itself on screen
    private static void PlaceWindow(VisualElement target, Vector2 p)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.PlaceWindow({p})");
        }

        VisualElement parent = target.parent;
        float maxX = parent != null ? parent.resolvedStyle.width - 80f : 2000f,
            maxY = parent != null ? parent.resolvedStyle.height - 40f : 2000f;
        target.style.left = Mathf.Clamp(p.x, -target.resolvedStyle.width + Plus80, maxX);
        target.style.top = Mathf.Clamp(p.y, 0f, maxY);
    }
}
