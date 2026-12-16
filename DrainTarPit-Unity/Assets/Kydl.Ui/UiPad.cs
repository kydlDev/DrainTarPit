// UiPad.cs - SHARED (KydlCore D-176, user 2026-11-28: everything in the KY hub and its windows usable with a gamepad)

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

/// <summary>
///     SHARED (KydlCore D-176, user 2026-11-28: everything in the KY hub and its windows usable with a gamepad). Marks
///     the controls the gamepad can focus and what A (submit) and left / right (adjust) do on them; draws the gold
///     focus ring; scrolls a focused control into view. The controls of <see cref="UiControls" />,
///     <see cref="UiSlider" /> and the hub tabs mark themselves, so every page built from them works on a gamepad; a
///     mod's own element can call <see cref="Mark{T}" />. Plain UI Toolkit (no game types): the Unity preview compiles
///     it too. The game side (reading the controller) is KydlCore's HubPad. Controller support has not been tested with
///     a real controller.
/// </summary>
public static class UiPad
{
    private const float Opacity0_05 = 0.05f;
    private const int _ring2 = 2;
    private const int _ring5 = 5;
    private const int Minus3 = 3;
    private const int Plus6 = 6;

    private static readonly ConditionalWeakTable<VisualElement, Actions> Table = new();
    private static VisualElement _ring;

    /// <summary>The class every gamepad-focusable control carries.</summary>
    public static string PadClass { get; } = "kydl-pad";

    /// <summary>Same as the full overload; adjust, describe take their default values (null, null).</summary>
    public static T Mark<T>(T element, Action submit)
        where T : VisualElement
    {
        UiLog.Verbose("UiPad.Mark: overload without adjust, describe (defaults used)");
        return Mark(element, submit, null, null);
    }

    /// <summary>Same as the full overload; describe take their default values (null).</summary>
    public static T Mark<T>(T element, Action submit, Action<int> adjust)
        where T : VisualElement
    {
        UiLog.Verbose("UiPad.Mark: overload without describe (defaults used)");
        return Mark(element, submit, adjust, null);
    }

    /// <summary>
    ///     Makes <paramref name="element" /> focusable by the gamepad: A runs <paramref name="submit" />, left / right
    ///     run <paramref name="adjust" /> with -1 / +1 (null = left / right move the focus),
    ///     <paramref name="describe" /> says what it is for logs and tests. Returns the element.
    /// </summary>
    public static T Mark<T>(T element, Action submit, Action<int> adjust, Func<string> describe)
        where T : VisualElement
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"Actions.Mark(element={element}, submit={submit}, adjust={adjust}, describe={describe})");
        }

        if (element == null)
        {
            T visualElement = element;
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Mark: returns {visualElement} (line 38)");
            }

            return visualElement;
        }

        element.AddToClassList(PadClass);
        Table.Remove(element);
        Table.Add(element, new Actions { OnSubmit = submit, OnAdjust = adjust, OnDescribe = describe });
        {
            T visualElementResult = element;
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Mark: returns {visualElementResult} (line 42)");
            }

            return visualElementResult;
        }
    }

    /// <summary>Does left / right change this control (a slider, a choice) instead of moving the focus?</summary>
    public static bool CanAdjust(VisualElement element)
    {
        UiLog.Verbose("UiPad.CanAdjust returns");
        return element != null && Table.TryGetValue(element, out Actions a) && a.OnAdjust != null;
    }

    /// <summary>
    ///     A on the control: its own action, else a click on a plain Button, else the keyboard focus for a text field.
    ///     Returns whether something ran.
    /// </summary>
    public static bool Submit(VisualElement element)
    {
        bool ran = false;
        if (element == null)
        {
            bool submitResult = ran;
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Submit: returns {submitResult} (line 52)");
            }

            return submitResult;
        }

        if (Table.TryGetValue(element, out Actions a) && a.OnSubmit != null)
        {
            a.OnSubmit();
            ran = true;
        }
        else if (element is Button b)
        {
            using (NavigationSubmitEvent ev = NavigationSubmitEvent.GetPooled())
            {
                ev.target = b;
                b.SendEvent(ev);
            }

            ran = true;
        }
        else if (element is TextField f)
        {
            f.Focus();
            ran = f.focusController != null;
        }
        else
        {
            // no other case needs anything here
        }

        UiLog.Verbose($"UiPad: A on {Describe(element)} - {(ran ? "done" : "nothing to do")}");
        return ran;
    }

    /// <summary>Left (-1) / right (+1) on an adjustable control. Returns whether it changed something.</summary>
    public static bool Adjust(VisualElement element, int dir)
    {
        bool ran = element != null && Table.TryGetValue(element, out Actions a) && a.OnAdjust != null;
        if (ran && Table.TryGetValue(element, out Actions act))
        {
            act.OnAdjust(dir < 0 ? -1 : 1);
        }

        UiLog.Verbose(
            $"UiPad: {(dir < 0 ? "left" : "right")} on {Describe(element)} - {(ran ? "adjusted" : "not adjustable")}");
        return ran;
    }

    /// <summary>
    ///     What the control is ("Toggle 'Enable Mod' on", "Button 'X'"): its own description, else its type and text.
    /// </summary>
    public static string Describe(VisualElement element)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"Actions.Describe(element={element})");
        }

        if (element == null)
        {
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Describe: returns \"nothing\" (line 81) - inputs (element={element})");
            }

            return "nothing";
        }

        if (Table.TryGetValue(element, out Actions a) && a.OnDescribe != null)
        {
            string onDescribe = a.OnDescribe();
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Describe: returns {onDescribe} (line 82)");
            }

            return onDescribe;
        }

        string fieldText = element is TextField f ? f.value : element.name;
        string text = element is TextElement t ? t.text : fieldText;
        {
            string describeResult = $"{element.GetType().Name} '{text}'";
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Describe: returns {describeResult} (line 84)");
            }

            return describeResult;
        }
    }

    /// <summary>
    ///     The gamepad-focusable controls inside <paramref name="scope" /> that are on screen, in tree order (marked
    ///     ones and plain Buttons).
    /// </summary>
    public static IList<VisualElement> Targets(VisualElement scope)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"Actions.Targets(scope={scope})");
        }

        var list = new List<VisualElement>();
        if (scope == null)
        {
            List<VisualElement> targets = list;
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Targets: returns {targets} (line 92)");
            }

            return targets;
        }

        scope.Query<VisualElement>().ForEach(e =>
        {
            if ((e.ClassListContains(PadClass) || (e is Button && !Inside(e))) && Shown(e))
            {
                list.Add(e);
            }
        });
        {
            List<VisualElement> targetsResult = list;
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Targets: returns {targetsResult} (line 97)");
            }

            return targetsResult;
        }
    }

    // a plain Button inside a marked control is part of it (the control's own A action covers it)
    private static bool Inside(VisualElement e)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"Actions.Inside(e={e})");
        }

        for (VisualElement p = e.parent; p != null; p = p.parent)
        {
            if (p.ClassListContains(PadClass))
            {
                if (UiLog.On)
                {
                    UiLog.Verbose($"Actions.Inside: returns true (line 104) - inputs (e={e})");
                }

                return true;
            }
        }

        {
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Inside: returns false (line 105) - inputs (e={e})");
            }

            return false;
        }
    }

    /// <summary>
    ///     Is the element laid out and visible (it and every parent displayed, visible, enabled, with a size)?
    /// </summary>
    public static bool Shown(VisualElement e)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"Actions.Shown(e={e})");
        }

        if (NotUsable(e))
        {
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Shown: returns false (line 112) - inputs (e={e})");
            }

            return false;
        }

        Rect r = e.worldBound;
        if (TooSmall(r))
        {
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Shown: returns false (line 114) - inputs (e={e})");
            }

            return false;
        }

        for (VisualElement p = e; p != null; p = p.parent)
        {
            if (Hidden(p))
            {
                if (UiLog.On)
                {
                    UiLog.Verbose($"Actions.Shown: returns false (line 116) - inputs (e={e})");
                }

                return false;
            }
        }

        {
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Shown: returns true (line 117) - inputs (e={e})");
            }

            return true;
        }
    }

    private static bool NotUsable(VisualElement e)
    {
        UiLog.Verbose("UiPad.NotUsable returns");
        return e == null || e.panel == null || !e.enabledInHierarchy;
    }

    private static bool TooSmall(Rect r)
    {
        UiLog.Verbose("UiPad.TooSmall returns");
        return float.IsNaN(r.width) || r.width < 1f || r.height < 1f;
    }

    private static bool Hidden(VisualElement p)
    {
        UiLog.Verbose("UiPad.Hidden");
        return p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden ||
               p.resolvedStyle.opacity < Opacity0_05;
    }

    private static void EnsureRing(VisualElement root)
    {
        UiLog.Verbose($"UiPad.EnsureRing: ring {(_ring == null ? "missing" : "present")}");
        if (_ring != null && _ring.parent == root)
        {
            UiLog.Verbose("UiPad.EnsureRing: returns, the ring is in place");
            return;
        }

        _ring = new VisualElement { name = "kydl-pad-ring", pickingMode = PickingMode.Ignore };
        _ring.style.position = Position.Absolute;
        UiKit.Borders(_ring, _ring2, UiKit.Gold);
        UiKit.Radius(_ring, _ring5);
        root.Add(_ring);
    }

    /// <summary>
    ///     Draws the gold focus ring around <paramref name="target" /> (null hides it). Returns whether the ring is
    ///     shown.
    /// </summary>
    public static bool Ring(VisualElement target)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"Actions.Ring(target={target})");
        }

        VisualElement root = UiKit.Root;
        if (root == null)
        {
            bool ringResult = root != null;
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Ring: returns {ringResult} (line 125)");
            }

            return ringResult;
        }

        EnsureRing(root);

        bool show = target != null && Shown(target);
        _ring.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        if (!show)
        {
            bool showResult = show;
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Ring: returns {showResult} (line 136)");
            }

            return showResult;
        }

        Rect r = root.WorldToLocal(target.worldBound);
        _ring.style.left = r.x - Minus3;
        _ring.style.top = r.y - Minus3;
        _ring.style.width = r.width + Plus6;
        _ring.style.height = r.height + Plus6;
        _ring.BringToFront();
        {
            bool showValue = show;
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Ring: returns {showValue} (line 140)");
            }

            return showValue;
        }
    }

    /// <summary>
    ///     Scrolls the hand-made scroll area around <paramref name="target" /> so the control is on screen. Returns
    ///     whether it is inside one.
    /// </summary>
    public static bool Reveal(VisualElement target)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"Actions.Reveal(target={target})");
        }

        UiScroll scroll = null;
        for (VisualElement p = target?.parent; p != null && scroll == null; p = p.parent)
        {
            scroll = p.userData as UiScroll;
        }

        scroll?.Reveal(target);
        {
            bool reveal = scroll != null;
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Reveal: returns {reveal} (line 150)");
            }

            return reveal;
        }
    }

    /// <summary>
    ///     Scrolls the scroll area around <paramref name="target" /> (or the first one in <paramref name="scope" />) by
    ///     <paramref name="pixels" />.
    /// </summary>
    public static bool Scroll(VisualElement scope, VisualElement target, float pixels)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"Actions.Scroll(scope={scope}, target={target}, pixels={pixels})");
        }

        UiScroll scroll = null;
        for (VisualElement p = target?.parent; p != null && scroll == null; p = p.parent)
        {
            scroll = p.userData as UiScroll;
        }

        if (scroll == null && scope != null)
        {
            scroll = scope.Q("kydl-scroll")?.userData as UiScroll;
        }

        scroll?.ScrollBy(pixels);
        {
            bool scrollResult = scroll != null;
            if (UiLog.On)
            {
                UiLog.Verbose($"Actions.Scroll: returns {scrollResult} (line 161)");
            }

            return scrollResult;
        }
    }

    private sealed class Actions
    {
        public Action<int> OnAdjust;
        public Func<string> OnDescribe;
        public Action OnSubmit;
    }
}
