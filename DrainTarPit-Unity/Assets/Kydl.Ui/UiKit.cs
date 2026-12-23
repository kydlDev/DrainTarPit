// UiKit.cs - SHARED UI KIT of all the user's mods (KydlCore.Ui in the shared workspace)

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace KydlCore.Ui;

/// <summary>
///     SHARED UI KIT of all the user's mods (KydlCore.Ui in the shared workspace). Every mod compiles these files into
///     its own DLL (internal types, so mods never clash), and the Unity project of every mod gets a synced copy for the
///     preview (KydlUiSync). Change it HERE only; every mod picks the change up on its next build. One runtime UI
///     Toolkit panel holds every window of the mod (at most 70% of the screen high and 60% wide, movable, the character
///     does not move while it is open - UiInputLock in KydlCore.Common). Look (user, DrainTarPit T-58: "similar to" the
///     FollowPlayer mod's menu, bigger text): the FollowPlayer look - flat dark panels, a gold accent line on top,
///     Norse everywhere (Norsebold for titles; the KydlCore build, KYDL_CORE_PUBLIC, uses NotoSansSC-Regular, D-043),
///     upper-case gold section titles with a line, pill switches, thin sliders with a typed number box, a slim gold
///     scrollbar. Every font falls back to the game's NotoEmoji font (emoji in any font). All looks are inline styles:
///     a game build has no USS importer / default theme. The panel scales with the screen height (1080p ref).
/// </summary>
public static partial class UiKit
{
    private const int NameExtra = 2;

    // above every canvas of the game (the highest, the loading / menu layer, is 12000): the F6 menu and every KydlDev
    // window draw in front of inventory, crafting, map and the Escape menu (user 2026-12-19)
    private const int SortingOrderAboveGame = 20000;
    private const float TimeValue0_12 = 0.12f;

    // sizes (FollowPlayer: 12 - 26; user: "a bit bigger")
    internal const int TitleSize = 34;

    // window height and top edge in % of the screen (the window is centred up and down); KydlCore build: 80% high
    // (D-048), the others 70%
    private const float WindowHeight = 80f, WindowTop = 10f;

    // --- fonts
    // --------------------------------------------------------------------------------------------------------------
    // KydlCore look (D-043): NotoSansSC-Regular, the font Valheim itself ships, for text AND titles (it has no Bold
    // weight: titles are only bigger). Not loaded (a game update renamed it): any loaded font and ONE warning (D-044).
    // Mods that are not moved to KydlCore keep the old Norse look.
    private const string TextFontName = "NotoSansSC-Regular";

    private const int ChipSize = 24;

    // palette (from FollowPlayer's Theme; dim text a little brighter: the user found grey notes hard to read)
    /// <summary>Window / panel background (Panel) and the lighter row and button background (PanelLight).</summary>
    public static readonly Color Panel = new(0.075f, 0.058f, 0.043f, 0.96f),
        PanelLight = new(0.125f, 0.098f, 0.072f, 0.96f);

    /// <summary>
    ///     Hovered row or button background (PanelHover) and the brown line colour of frames and separators (Border).
    /// </summary>
    public static readonly Color PanelHover = new(0.190f, 0.145f, 0.098f, 0.96f),
        Border = new(0.45f, 0.33f, 0.17f, 0.95f);

    /// <summary>
    ///     The gold accent (values, active parts) and its darker form (primary button, thumbs). KydlCore build: #DAA520
    ///     (D-030 / D-032), the others keep the old orange-gold.
    /// </summary>
    public static readonly Color Gold = new(218 / 255f, 165 / 255f, 32 / 255f, 1f),
        GoldDim = new(157 / 255f, 119 / 255f, 23 / 255f, 1f);

    /// <summary>Normal text and the dimmer text of notes and hints.</summary>
    public static readonly Color Text = new(0.92f, 0.87f, 0.77f, 1f), TextDim = new(0.70f, 0.64f, 0.55f, 1f);

    /// <summary>
    ///     The very dark background of input fields and slider tracks (Track) and dark text on gold (OnDark).
    /// </summary>
    public static readonly Color Track = new(0.03f, 0.025f, 0.02f, 1f), OnDark = new(0.10f, 0.07f, 0.03f, 1f);

    /// <summary>
    ///     Colour of the NAMES (tabs, mods, settings, section titles) and of the VALUES (numbers, switches, fields) -
    ///     D-032: a clear split between names and values with few colours. KydlCore build: setting names #FCF5ED
    ///     (D-048), values = Gold (#DAA520); the others keep Text / Gold as before.
    /// </summary>
    public static readonly Color NameColor = new(252 / 255f, 245 / 255f, 237 / 255f, 1f), ValueColor = Gold;

    /// <summary>
    ///     Colour of mod names (the window title, later the hub's mod tabs) and of settings-tab names; also the thin
    ///     border of a hovered button. KydlCore build: red #DB2121 (D-048); the others keep Gold.
    /// </summary>
    public static readonly Color TabColor = new(219 / 255f, 33 / 255f, 33 / 255f, 1f);

    private static UIDocument _doc;
    private static Font _bodyFont, _titleFont;
    private static FontAsset _bodyAsset, _titleAsset;

    // --- text by ROLE
    // ------------------------------------------------------------------------------------------------------ User
    // 2026-11-16: "a mod should absolutely NEVER have those settings set, it should always expect them to be set by
    // Core." A mod says WHAT a text is (its role); the size, the colour and the font are KydlCore's, decided here at
    // run time. A mod never passes a size, a colour or a font (every mod has a test for that), so a change of the look
    // here reaches every mod without rebuilding it.

    /// <summary>The colour of a good / a bad value (enough of something / not enough).</summary>
    public static readonly Color Good = new(0.62f, 0.92f, 0.50f, 1f), Bad = new(1f, 0.50f, 0.45f, 1f);

    /// <summary>
    ///     Text sizes in px at the 1080p reference: section titles, normal text, button text, small text and notes.
    /// </summary>
    public static int SectionSize { get; } = 24;

    public static int FontSize { get; } = 22;

    public static int ButtonSize { get; } = 21;

    public static int SmallSize { get; } = 18;

    /// <summary>
    ///     Text size of the NAMES (setting and switch names). KydlCore build: a little bigger than normal text instead
    ///     of bold (D-043); the others = FontSize.
    /// </summary>
    public static int NameSize { get; } = FontSize + NameExtra;

    /// <summary>
    ///     Marks a colour chip: its text colour is the player's choice, the one text colour the hub does not replace.
    /// </summary>
    public static string ChipClass { get; } = "kydl-colour-chip";

    /// Who owns this panel (the mod's name: GameObject name and log lines). Set it before the first window
    /// (Plugin.Awake); default = the DLL name.
    public static string Owner { get; set; } = typeof(UiKit).Assembly.GetName().Name;

    /// The panel's settings (the Unity preview renders the panel into a texture through them).
    public static PanelSettings Settings { get; private set; }

    /// The full-screen layer every window is added to (picking ignored). null when UI Toolkit failed.
    public static VisualElement Root
    {
        get
        {
            if (_doc == null)
            {
                Create();
            }

            return _doc != null ? _doc.rootVisualElement : null;
        }
    }

    /// Throws the panel away (the Unity preview rebuilds it in every Play).
    internal static void Reset()
    {
        if (UiLog.On)
        {
            UiLog.Verbose("UiKit.Reset()");
        }

        if (_doc != null)
        {
            Object.DestroyImmediate(_doc.gameObject);
        }

        _doc = null;
    }

    private static void Create()
    {
        try
        {
            PanelSettings settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.name = "Kydl_PanelSettings";
            settings.scaleMode =
                PanelScaleMode.ScaleWithScreenSize; // bigger on big screens (user: "hard to read" at 3440x1440)
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 1f; // by height: ultrawide screens get the same text size as 16:9
            settings.sortingOrder = SortingOrderAboveGame;
            Settings = settings;
            var go = new GameObject($"Kydl_UI_{Owner}");
            if (Application.isPlaying)
            {
                Object.DontDestroyOnLoad(go);
            }

            _doc = go.AddComponent<UIDocument>();
            _doc.panelSettings = settings;
            VisualElement root = _doc.rootVisualElement;
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.top = 0;
            root.style.right = 0;
            root.style.bottom = 0;
            root.pickingMode = PickingMode.Ignore;
            string fonts = LoadFonts();
            Font(root, false);
            root.style.color = Text;
            root.style.fontSize = FontSize;
            UiLog.Verbose(
                $"UiKit: UI Toolkit panel made (scale with screen {Screen.width}x{Screen.height} from 1920x1080, " +
                $"{fonts})");
        }
        catch (Exception e)
        {
            UiLog.Error($"UiKit: UI Toolkit could not be started - the menus of this mod are not available: {e}");
            _doc = null;
        }
    }

    /// Puts the text font (or the title font) on an element.
    internal static void Font(VisualElement e, bool title)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.Font(e={UiLog.Shown(e)}, title={UiLog.Shown(title)})");
        }

        FontAsset asset = title ? _titleAsset : _bodyAsset;
        Font font = title ? _titleFont : _bodyFont;
        if (asset != null)
        {
            e.style.unityFontDefinition = FontDefinition.FromSDFFont(asset);
        }
        else if (font != null)
        {
            e.style.unityFont = font;
        }
        else
        {
            // no other case needs anything here
        }
    }

    // --- style helpers
    // ------------------------------------------------------------------------------------------------------
    /// <summary>Rounds all four corners of an element with radius r (px).</summary>
    public static void Radius(VisualElement e, float r)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.Radius(e={UiLog.Shown(e)}, r={UiLog.Shown(r)})");
        }

        e.style.borderTopLeftRadius = r;
        e.style.borderTopRightRadius = r;
        e.style.borderBottomLeftRadius = r;
        e.style.borderBottomRightRadius = r;
    }

    /// <summary>Gives an element a border of width w (px) and colour c on all four sides.</summary>
    public static void Borders(VisualElement e, float w, Color c)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.Borders(e={UiLog.Shown(e)}, w={UiLog.Shown(w)}, c={UiLog.Shown(c)})");
        }

        e.style.borderTopWidth = w;
        e.style.borderRightWidth = w;
        e.style.borderBottomWidth = w;
        e.style.borderLeftWidth = w;
        e.style.borderTopColor = c;
        e.style.borderRightColor = c;
        e.style.borderBottomColor = c;
        e.style.borderLeftColor = c;
    }

    /// <summary>Pads an element: v px above and below, h px left and right.</summary>
    public static void Pad(VisualElement e, float v, float h)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.Pad(e={UiLog.Shown(e)}, v={UiLog.Shown(v)}, h={UiLog.Shown(h)})");
        }

        e.style.paddingTop = v;
        e.style.paddingBottom = v;
        e.style.paddingLeft = h;
        e.style.paddingRight = h;
    }

    /// <summary>
    ///     A short colour / position fade (0.12 s) on the named style properties, like FollowPlayer's buttons and
    ///     switches.
    /// </summary>
    public static void Fade(VisualElement e, params string[] props)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.Fade(e={UiLog.Shown(e)})");
        }

        var names = new List<StylePropertyName>();
        foreach (string p in props)
        {
            names.Add(new StylePropertyName(p));
        }

        e.style.transitionProperty = names;
        e.style.transitionDuration = new List<TimeValue> { new(TimeValue0_12, TimeUnit.Second) };
    }

    /// <summary>A text label (not clickable) in the size, colour and font of its role.</summary>
    public static Label TextLabel(string text, TextRole role)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.TextLabel(text={UiLog.Shown(text)}, role={UiLog.Shown(role)})");
        }

        {
            Label textLabel = Label(text, SizeOf(role), ColorOf(role),
                role == TextRole.Section || role == TextRole.SectionMuted);
            if (UiLog.On)
            {
                UiLog.Verbose($"UiKit.TextLabel: returns {UiLog.Shown(textLabel)} (line 254)");
            }

            return textLabel;
        }
    }

    /// <summary>Gives an element the text size AND colour of a role. Returns the element.</summary>
    public static T Style<T>(T element, TextRole role) where T : VisualElement
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.Style(element={UiLog.Shown(element)}, role={UiLog.Shown(role)})");
        }

        element.style.fontSize = SizeOf(role);
        element.style.color = ColorOf(role);
        {
            T styleResult = element;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiKit.Style: returns {UiLog.Shown(styleResult)} (line 262)");
            }

            return styleResult;
        }
    }

    /// <summary>
    ///     Gives an element only the text COLOUR of a role (a value that turns good / bad, a line that is marked as
    ///     changed). Returns the element.
    /// </summary>
    public static T Tint<T>(T element, TextRole role) where T : VisualElement
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.Tint(element={UiLog.Shown(element)}, role={UiLog.Shown(role)})");
        }

        element.style.color = ColorOf(role);
        {
            T tint = element;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiKit.Tint: returns {UiLog.Shown(tint)} (line 270)");
            }

            return tint;
        }
    }

    /// <summary>Gives an element only the text SIZE of a role. Returns the element.</summary>
    public static T Size<T>(T element, TextRole role) where T : VisualElement
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.Size(element={UiLog.Shown(element)}, role={UiLog.Shown(role)})");
        }

        element.style.fontSize = SizeOf(role);
        {
            T sizeResult = element;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiKit.Size: returns {UiLog.Shown(sizeResult)} (line 278)");
            }

            return sizeResult;
        }
    }

    /// <summary>
    ///     The text of a tab button of a mod's own tab row: its size, and its colour by state (selected / under the
    ///     mouse / idle).
    /// </summary>
    public static void TabText(VisualElement tab, bool active, bool hover)
    {
        if (UiLog.On)
        {
            UiLog.Verbose(
                $"UiKit.TabText(tab={UiLog.Shown(tab)}, active={UiLog.Shown(active)}, hover={UiLog.Shown(hover)})");
        }

        tab.style.fontSize = ButtonSize;
        Color rest = hover ? Text : TextDim;
        tab.style.color = active ? Gold : rest;
    }

    /// <summary>
    ///     A chip that offers a text colour to choose (a sign's text colour): its letter is shown in that colour, at
    ///     the chip size.
    /// </summary>
    public static void ColourChip(VisualElement chip, Color choice)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.ColourChip(chip={UiLog.Shown(chip)}, choice={UiLog.Shown(choice)})");
        }

        chip.style.fontSize = ChipSize;
        chip.style.color = choice;
        chip.AddToClassList(ChipClass);
    }

    /// <summary>Same as the full overload; title take their default values (false).</summary>
    public static Label Label(string text, float size, Color color)
    {
        UiLog.Verbose("UiKit.Label: overload without title (defaults used)");
        return Label(text, size, color, false);
    }

    /// <summary>
    ///     A text label (not clickable) with a size and colour; title = the title font. KydlCore's own pages only: a
    ///     mod uses <see cref="TextLabel" />.
    /// </summary>
    public static Label Label(string text, float size, Color color, bool title)
    {
        if (UiLog.On)
        {
            UiLog.Verbose(
                $"UiKit.Label(text={UiLog.Shown(text)}, size={UiLog.Shown(size)}, color={UiLog.Shown(color)}, " +
                $"title={UiLog.Shown(title)})");
        }

        var l = new Label(text);
        l.pickingMode = PickingMode.Ignore;
        l.style.fontSize = size;
        l.style.color = color;
        if (title)
        {
            Font(l, true);
        }

        {
            Label labelResult = l;
            if (UiLog.On)
            {
                UiLog.Verbose($"UiKit.Label: returns {UiLog.Shown(labelResult)} (line 309)");
            }

            return labelResult;
        }
    }
}
