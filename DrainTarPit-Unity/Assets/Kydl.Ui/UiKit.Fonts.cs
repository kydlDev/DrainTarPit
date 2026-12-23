// UiKit.Fonts.cs - the ui kit fonts

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.Text;

namespace KydlCore.Ui;

public static partial class UiKit
{
    private const int Emoji32 = 32;

    private static void ChooseBodyFont(Font norse, Font any)
    {
        UiLog.Verbose($"UiKit.ChooseBodyFont: body font {(_bodyFont != null ? "loaded" : "missing")}");
        if (_bodyFont != null)
        {
            UiLog.Verbose("UiKit.ChooseBodyFont: returns, the body font is loaded");
            return;
        }

        _bodyFont = norse != null ? norse : any;
        UiLog.Warn(
            $"UiKit: font '{TextFontName}' is not loaded; using " +
            $"{(_bodyFont != null ? $"'{_bodyFont.name}'" : "no font (engine default)")}");
    }

    private static string LoadFonts()
    {
        Font emoji = null, norse = null, any = null;
        _bodyFont = null;
        foreach (Font f in Resources.FindObjectsOfTypeAll<Font>())
        {
            if (f == null)
            {
                continue;
            }

            string n = f.name;
            if (n == TextFontName)
            {
                _bodyFont = f;
            }
            else if (n == "NotoEmoji-Regular")
            {
                emoji = f;
            }
            else if (n == "Norse")
            {
                norse = f;
            }
            else if (any == null)
            {
                any = f;
            }
            else
            {
                // no other case needs anything here
            }
        }

        ChooseBodyFont(norse, any);

        _titleFont = _bodyFont;
        {
            string makeAssets = MakeAssets(emoji);
            if (UiLog.On)
            {
                UiLog.Verbose($"UiKit.LoadFonts: returns {UiLog.Shown(makeAssets)} (line 132)");
            }

            return makeAssets;
        }
    }

    /// Font assets for the chosen text / title fonts, each with the emoji font as fallback; returns a log description.
    private static string MakeAssets(Font emoji)
    {
        if (UiLog.On)
        {
            UiLog.Verbose($"UiKit.MakeAssets(emoji={UiLog.Shown(emoji)})");
        }

        if (emoji == null)
        {
            emoji = UnityEngine.Font.CreateDynamicFontFromOSFont(
                new[] { "Segoe UI Emoji", "Segoe UI Symbol", "Noto Emoji" }, Emoji32);
        }

        FontAsset emojiAsset = MakeAsset(emoji, null);
        _bodyAsset = MakeAsset(_bodyFont, emojiAsset);
        _titleAsset = _titleFont == _bodyFont ? _bodyAsset : MakeAsset(_titleFont, emojiAsset);
        {
            string makeAssets =
                $"text font {Describe(_bodyFont, _bodyAsset)}, title font {Describe(_titleFont, _titleAsset)}, emoji " +
                $"font {Describe(emoji, emojiAsset)}";
            if (UiLog.On)
            {
                UiLog.Verbose($"UiKit.MakeAssets: returns {UiLog.Shown(makeAssets)} (line 143)");
            }

            return makeAssets;
        }
    }

    private static string Describe(Font f, FontAsset a)
    {
        UiLog.Verbose("UiKit.Describe returns");
        return f == null ? "MISSING" : $"'{f.name}'{FontKind(a)}";
    }

    private static string FontKind(FontAsset a)
    {
        UiLog.Verbose("UiKit.FontKind returns");
        return a != null ? " (font asset made)" : " (legacy font, no emoji fallback)";
    }

    /// A TextCore font asset made from a game font, with `fallback` for the glyphs it does not have (emoji). null = the
    /// legacy font is used.
    private static FontAsset MakeAsset(Font f, FontAsset fallback)
    {
        if (f == null)
        {
            if (UiLog.On)
            {
                UiLog.Verbose("UiKit.MakeAsset: returns null (line 151)");
            }

            return null;
        }

        try
        {
            var a = FontAsset.CreateFontAsset(f);
            if (a == null)
            {
                UiLog.Warn($"UiKit: font asset from '{f.name}' could not be made");
                return null;
            }

            a.name = $"Kydl_{f.name}";
            if (fallback != null)
            {
                if (a.fallbackFontAssetTable == null)
                {
                    a.fallbackFontAssetTable = new List<FontAsset>();
                }

                a.fallbackFontAssetTable.Add(fallback);
            }

            {
                FontAsset makeAsset = a;
                if (UiLog.On)
                {
                    UiLog.Verbose($"UiKit.MakeAsset: returns {UiLog.Shown(makeAsset)} (line 162)");
                }

                return makeAsset;
            }
        }
        catch (Exception e)
        {
            UiLog.Warn(
                $"UiKit: font asset from '{f.name}' failed ({e.GetType().FullName}): {e.Message} - that font is " +
                $"skipped");
            return null;
        }
    }
}
