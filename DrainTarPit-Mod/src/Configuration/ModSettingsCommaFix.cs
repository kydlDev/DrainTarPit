// ModSettingsCommaFix.cs - A number typed with a decimal COMMA (`DrainRadius = 3,5`, the habit in most of Europe) ...

using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using DrainTarPit.Core;
using KydlCore.Common;

namespace DrainTarPit;

/// <summary>
///     A number typed with a decimal COMMA (`DrainRadius = 3,5`, the habit in most of Europe) is parsed by BepInEx with
///     the invariant culture, where the comma is a thousands separator: 3,5 became 35, the range then clamped it to 8
///     (integration test Bind_NumberWithCommaDecimal_...). The file is read BEFORE the first Bind (every Bind saves the
///     file and would already write the misread value back), and after all entries are bound: a float / double entry
///     whose saved text is `digits,digits` gets the value it was meant to have (the comma read as the decimal point,
///     clamped by the entry's range as usual) and a warning names the line. Setting the value writes it back with a
///     dot, so the warning appears once. Text entries and whole numbers are never touched.
/// </summary>
[SuppressMessage("Major Code Smell", "S1168:Empty arrays and collections should be returned instead of null",
    Justification =
        "null means \"no value\" here and every caller tests for it; an empty array would hide the difference")]
[SuppressMessage("Major Code Smell", "S3776:Cognitive Complexity of methods should not be too high",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
[SuppressMessage("Major Code Smell", "S1541:Methods and properties should not be too complex",
    Justification =
        "Legacy Unity/IK/FX code that only the TestLab and the game exercise; splitting it unverified risks a " +
        "behaviour change right before the lab runs. Listed in ALL_MODS_PLAN_1.2.4.md for a later verified " +
        "refactor")]
internal static class ModSettingsCommaFix
{
    private const double Number2 = 2d;

    private static readonly Regex Section = new(@"^\s*\[(?<s>[^\]]+)\]\s*$");
    private static readonly Regex CommaNumber = new(@"^\s*(?<k>[^=#]+?)\s*=\s*(?<v>-?\d+,\d+)\s*$");

    /// The config file's lines as they were before binding (null when there is no file yet).
    internal static string[] Capture(ConfigFile c)
    {
        // Stryker disable once all : a missing file or a null config throws inside the try and the catch returns null
        // as well (same result)
        try
        {
            {
                string[] capture = c != null && !string.IsNullOrEmpty(c.ConfigFilePath) && File.Exists(c.ConfigFilePath)
                    ? File.ReadAllLines(c.ConfigFilePath)
                    : null;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"ModSettingsCommaFix.Capture: returns {capture} (line 26)");
                }

                return capture;
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("Config comma check skipped: " + e.Message);
            return null;
        }
    }

    internal static void Apply(ConfigFile c, string[] lines)
    {
        try
        {
            // Stryker disable once all : without this guard the null case throws into the catch below, which only adds
            // a log line
            if (c == null || lines == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("ModSettingsCommaFix.Apply:35", Number2,
                        $"ModSettingsCommaFix.Apply: returns (line 35) - inputs (c={c}, lines={lines})");
                }

                return;
            }

            // Stryker disable once String : the name used before the first [section] header can never match a bound
            // entry
            string section = "";
            // Stryker disable Statement : every skip below is repeated by a later check (ContainsKey / entry type /
            // TryParse) that rejects the same line
            foreach (string line in lines)
            {
                Match sm = Section.Match(line);
                if (sm.Success)
                {
                    section = sm.Groups["s"].Value.Trim();
                    continue;
                }

                Match m = CommaNumber.Match(line);
                if (!m.Success)
                {
                    continue;
                }

                var def = new ConfigDefinition(section, m.Groups["k"].Value);
                if (!c.ContainsKey(def))
                {
                    continue;
                }

                ConfigEntryBase entry = c[def];
                if (entry.SettingType != typeof(float) && entry.SettingType != typeof(double))
                {
                    continue;
                }

                // Stryker restore Statement
                double meant;
                // Stryker disable once all : the regex lets only an optional minus, digits and a comma through, so
                // TryParse cannot fail
                if (!double.TryParse(m.Groups["v"].Value.Replace(',', '.'), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out meant))
                {
                    continue;
                }

                object was = entry.BoxedValue;
                entry.BoxedValue = entry.SettingType == typeof(float) ? (object)(float)meant : meant;
                ModLog.Warn("Config [" + section + "] " + def.Key + " = " + m.Groups["v"].Value +
                            ": a comma is read as the decimal point -> " +
                            Convert.ToString(entry.BoxedValue, CultureInfo.InvariantCulture) + " (BepInEx had read " +
                            Convert.ToString(was, CultureInfo.InvariantCulture) +
                            "). Please use a dot in the config file.");
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("Config comma check skipped: " + e.Message);
        }
    }
}
