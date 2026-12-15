// ConfigTextTestHooks.cs - TestLab hooks: every shown config entry of the mod has its texts in the mod's text table

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using KydlCore.Common;
using KydlCore.Core;

namespace DrainTarPit.Testing;

/// <summary>
///     Hooks that check the 1.3.0 config text translation of this mod: the section, setting name, description and
///     drop-down values of every entry the F6 page shows have a text in the mod's table (English.json), and the text
///     shown for an entry is the English one until a language file translates it.
/// </summary>
internal static class ConfigTextTestHooks
{
    /// <summary>How many missing keys the log line names.</summary>
    private const int ShownMissing = 8;

    private static string Slug => KyConfigTextRules.Slug(Plugin.Instance.Info.Metadata.Name);

    /// <summary>
    ///     The keys of the texts of every shown config entry (entries tagged Browsable=false are left out).
    /// </summary>
    private static List<string> Keys()
    {
        var keys = new List<string>();
        ConfigFile config = Plugin.Instance.Config;
        foreach (ConfigDefinition def in config.Keys)
        {
            ConfigEntryBase entry = config[def];
            if (IsHidden(entry))
            {
                continue;
            }

            keys.Add(KyConfigTextRules.SectionKey(Slug, def.Section));
            keys.Add(KyConfigTextRules.NameKey(Slug, def.Section, def.Key));
            if (!string.IsNullOrEmpty(entry.Description?.Description))
            {
                keys.Add(KyConfigTextRules.DescriptionKey(Slug, def.Section, def.Key));
            }

            if (entry.Description?.AcceptableValues is AcceptableValueList<string> list)
            {
                keys.AddRange(list.AcceptableValues.Select(v =>
                    KyConfigTextRules.ValueKey(Slug, def.Section, def.Key, v)));
            }
        }

        return keys.Distinct().ToList();
    }

    private static bool IsHidden(ConfigEntryBase entry)
    {
        object[] tags = entry.Description?.Tags ?? new object[0];
        foreach (object tag in tags)
        {
            object browsable = tag?.GetType().GetField("Browsable", BindingFlags.Public | BindingFlags.Instance)
                ?.GetValue(tag);
            if (browsable is bool shown && !shown)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     True when the text for a key is in the table (the game's lookup gives the key back when it is not).
    /// </summary>
    private static bool Has(string key)
    {
        string text = Loc.T(key);
        return !string.IsNullOrEmpty(text) && text != key && text != "[" + key + "]";
    }

    /// <summary>How many config texts of this mod are NOT in its text table (0 = all there).</summary>
    [TestHook("draintarpit.cfgTextMissing")]
    private static int CfgTextMissing()
    {
        var missing = Keys().Where(k => !Has(k)).ToList();
        ModLog.Verbose("ConfigTextTestHooks.CfgTextMissing: " + missing.Count + " missing: " +
                       string.Join(", ", missing.Take(ShownMissing).ToArray()));
        return missing.Count;
    }

    /// <summary>True when this mod's config has at least `min` texts in its table.</summary>
    [TestHook("draintarpit.cfgTextCountAtLeast")]
    private static bool CfgTextCountAtLeast(int min)
    {
        int count = Keys().Count;
        ModLog.Verbose("ConfigTextTestHooks.CfgTextCountAtLeast: " + count + " texts, min " + min);
        return count >= min;
    }

    /// <summary>
    ///     The text of a config entry's part as shown now: kind = section, name, desc. Empty for an unknown entry.
    /// </summary>
    [TestHook("draintarpit.cfgTextShown")]
    private static string CfgTextShown(string section, string key, string kind)
    {
        string key2 = KyConfigTextRules.DescriptionKey(Slug, section, key);
        if (kind == "section")
        {
            key2 = KyConfigTextRules.SectionKey(Slug, section);
        }
        else if (kind == "name")
        {
            key2 = KyConfigTextRules.NameKey(Slug, section, key);
        }
        else
        {
            // kind = desc: the description key set above
        }

        string text = Plugin.Instance.Config.ContainsKey(new ConfigDefinition(section, key)) ? Loc.T(key2) : "";
        ModLog.Verbose("ConfigTextTestHooks.CfgTextShown: " + kind + " of " + section + "/" + key + " = " + text);
        return text;
    }
}
