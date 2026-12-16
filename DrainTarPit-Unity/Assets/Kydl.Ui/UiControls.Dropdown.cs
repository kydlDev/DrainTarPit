// UiControls.Dropdown.cs - The drop-down of the controls (see UiControls): a field that opens a list of options over
// the window

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

/// <summary>
///     The drop-down of the controls (see UiControls): a field that opens a list of options over the window.
/// </summary>
public static partial class UiControls
{
    private const int At3 = 3;
    private const int Minus3 = 3;
    private const float Width260 = 260f;
    private const int Box6 = 6;
    private const int Box4 = 4;
    private const float Minus4 = 4f;
    private const int Item10 = 10;
    private const int Item4 = 4;

    /// A field that opens a scrolling list of `options` under it. `label` turns an option into its shown text.
    public static Button Dropdown(IList<string> options, string current, Func<string, string> label,
        Action<string> chosen)
    {
        chosen = UiLog.Wrap(chosen);
        Button b = null;
        string cur = current;
        VisualElement openList = null; // the list of this field while it is open
        b = Field($"{label(current)}  ▾", () =>
        {
            // the list goes into UiKit.Root (it carries the font); the panel's own visualTree has none (T-56R: empty
            // lines in game)
            VisualElement root = UiKit.Root;
            if (root != null)
            {
                openList = OpenDrop(root, b, options, cur, label, opt =>
                {
                    cur = opt;
                    b.text = $"{label(opt)}  ▾";
                    UiLog.Verbose($"Ui: drop-down chose '{opt}'");
                    chosen?.Invoke(opt);
                });
            }
        });
        // A list is a sibling of the window in UiKit.Root, not a child of it: when the window that owns this field is
        // removed (Escape, X, a game menu took over) the list must go with it, or it stays on screen over the world
        // (user test 2026-10-24, WhipItUp D-077 F-4). Fixed here, for every mod.
        b.RegisterCallback(Owned<DetachFromPanelEvent>(e =>
        {
            VisualElement left = openList;
            openList = null;
            CloseDrop(left);
        }));
        {
            Button bResult = b;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiControls.Dropdown: returns {UiLog.Shown(bResult)} (line 305)");
            }

            return bResult;
        }
    }

    private static void CloseDrop(VisualElement left)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.CloseDrop(open={left != null})");
        }

        if (left != null && left.parent != null)
        {
            left.RemoveFromHierarchy();
            UiLog.Verbose("Ui: drop-down closed because its field left the panel");
        }
    }

    // the list of options under (or above) the field; pick gets the chosen option after the list is gone
    private static VisualElement OpenDrop(VisualElement root, Button b, IList<string> options, string cur,
        Func<string, string> label, Action<string> pick)
    {
        var shade = new VisualElement { name = "kydl-dropdown" };
        shade.style.position = Position.Absolute;
        shade.style.left = 0;
        shade.style.top = 0;
        shade.style.right = 0;
        shade.style.bottom = 0;
        shade.style.backgroundColor = new Color(0, 0, 0, 0.35f);
        VisualElement box = DropBox(root, b.worldBound, options.Count);
        var scroll = new UiScroll("drop-down");
        box.Add(scroll.Root);
        foreach (string o in options)
        {
            scroll.Content.Add(DropItem(o, cur, label, opt =>
            {
                shade.RemoveFromHierarchy();
                pick(opt);
            }));
        }

        shade.RegisterCallback(Owned<PointerDownEvent>(e =>
        {
            if (e.target == shade)
            {
                shade.RemoveFromHierarchy();
                UiLog.Verbose("Ui: drop-down closed without a choice");
            }
        }));
        shade.Add(box);
        root.Add(shade);
        int at = options.IndexOf(cur);
        if (at > At3)
        {
            scroll.ScrollTo((at - Minus3) * ItemHeight);
        }

        UiLog.Verbose($"Ui: drop-down opened with {options.Count} option(s), current '{cur}'");
        return shade;
    }

    private static VisualElement DropBox(VisualElement root, Rect wb, int count)
    {
        var box = new VisualElement();
        float h = Mathf.Min(ListMax, count * ItemHeight + 12f);
        float top = wb.yMax + h > root.layout.height
            ? Mathf.Max(0f, wb.yMin - h)
            : wb.yMax + 2f; // opens upwards near the bottom of the screen
        box.style.position = Position.Absolute;
        box.style.left = wb.xMin;
        box.style.top = top;
        box.style.width = Mathf.Max(wb.width, Width260);
        box.style.height = h;
        box.style.backgroundColor =
            new Color(UiKit.Panel.r, UiKit.Panel.g, UiKit.Panel.b, 1f); // solid: the menu showed through
        UiKit.Borders(box, 1, UiKit.Gold);
        UiKit.Radius(box, Box6);
        UiKit.Pad(box, Box4, Box4);
        UiLog.Verbose($"UiControls.DropBox: height {h.ToString("0")}, top {top.ToString("0")}");
        return box;
    }

    private static VisualElement DropItem(string opt, string cur, Func<string, string> label, Action<string> choose)
    {
        Label item = UiKit.Label(label(opt), UiKit.FontSize, opt == cur ? UiKit.ValueColor : UiKit.Text);
        item.pickingMode = PickingMode.Position;
        item.style.height = ItemHeight - Minus4;
        item.style.unityTextAlign = TextAnchor.MiddleLeft;
        item.style.flexShrink = 0;
        UiKit.Pad(item, 0, Item10);
        UiKit.Radius(item, Item4);
        UiKit.Fade(item, "background-color");
        item.RegisterCallback<PointerEnterEvent>(e => item.style.backgroundColor = UiKit.PanelHover);
        item.RegisterCallback<PointerLeaveEvent>(e => item.style.backgroundColor = Color.clear);
        item.RegisterCallback(Owned<PointerDownEvent>(e =>
        {
            if (e.button == 0)
            {
                choose(opt);
            }
        }));
        string itemOwner = UiLog.Owner;
        UiPad.Mark(item, () => UiLog.Within(itemOwner, () =>
        {
            choose(opt);
            UiLog.Verbose("UiControls.Dropdown.DropItem returns");
            return opt;
        }), null, () => $"Option '{label(opt)}'{(opt == cur ? " (current)" : "")}"); // D-176
        if (UiLog.On)
        {
            UiLog.Verbose($"UiControls.DropItem({opt})");
        }

        return item;
    }
}
