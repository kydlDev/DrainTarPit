// SettingsTests.cs - User rule: the player config holds only what a player should change, everything else ...

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace DrainTarPit.Tests.Integration;

/// <summary>
///     User rule: the player config holds only what a player should change, everything else is a Tunable (dev-only,
///     shown by KydlTools). KydlTools finds Tunables by reflection (type name "Tunable`1", properties Section / Name /
///     Description / Default / Value / External): these tests keep that contract from breaking.
/// </summary>
[TestFixture]
public class SettingsTests
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private static List<object> Tunables()
    {
        var list = new List<object>();
        foreach (FieldInfo f in ModAssembly.Type("DrainTarPit.ModSettings").GetFields(Static))
        {
            if (f.FieldType.IsGenericType && f.FieldType.GetGenericTypeDefinition().Name == "Tunable`1")
            {
                list.Add(f.GetValue(null));
            }
        }

        return list;
    }

    [Test]
    public void Tunables_HaveTheMembersKydlToolsReads()
    {
        foreach (object t in Tunables())
        {
            foreach (string p in new[] { "Section", "Name", "Description", "Default", "Value", "External" })
            {
                Assert.That(t.GetType().GetProperty(p), Is.Not.Null,
                    "Tunable property " + p + " missing (KydlTools reads it)");
            }
        }
    }

    [Test]
    public void Tunables_StartAtTheirFixedValue()
    {
        foreach (object t in Tunables())
        {
            Type ty = t.GetType();
            Assert.That(ty.GetProperty("Value").GetValue(t, null),
                Is.EqualTo(ty.GetProperty("Default").GetValue(t, null)), t.ToString());
        }
    }

    [Test]
    public void PlayerConfig_HasDebugLogSwitch()
    {
        string src = File.ReadAllText(Path.Combine(TestPaths.ModDir, "src", "Configuration", "ModSettings.cs"));

        Assert.That(Regex.IsMatch(src, @"Bind\(\s*""DebugLog""\s*,\s*""Enable""\s*,\s*false"), Is.True,
            "[DebugLog] Enable (off by default) is required in every mod");
    }

    [Test]
    public void PlayerConfig_HasEnableMod()
    {
        string src = File.ReadAllText(Path.Combine(TestPaths.Src, "Configuration", "ModSettings.cs"));

        Assert.That(Regex.IsMatch(src, @"Bind\(\s*""General""\s*,\s*""Enable Mod""\s*,"), Is.True,
            "[General] Enable Mod (on by default) is the global switch of every mod");
    }

    // ModSettings is split over partial files (ModSettingsDrain, ...): a switch in one of them must be checked too (the
    // [Drain] Enable switch was missed once, 2026-11-16)
    private static string AllSettingsSource()
    {
        var sb = new StringBuilder();
        foreach (string f in Directory.GetFiles(Path.Combine(TestPaths.Src, "Configuration"), "ModSettings*.cs"))
        {
            sb.AppendLine(File.ReadAllText(f));
        }

        return sb.ToString();
    }

    [Test]
    public void PlayerConfig_EnableModIsTheFirstSettingOfGeneral()
    {
        // user, 2026-11-17: [General] Enable Mod is the first setting of every mod in the F6 hub (the order the entries
        // are bound in) and in the F1 configuration manager (the Order tag of ConfigOrder.First)
        string src = File.ReadAllText(Path.Combine(TestPaths.Src, "Configuration", "ModSettings.cs"));

        Match first = Regex.Match(src, @"\.Bind\(\s*""General""\s*,\s*""(?<k>[^""]+)""");
        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.Success && first.Groups["k"].Value == "Enable Mod", Is.True,
                "the first [General] entry bound must be 'Enable Mod'");
            Assert.That(
                Regex.IsMatch(src, @"""Enable Mod""\s*,\s*(?:\w+\.)?Old\([^)]*\)\s*,\s*ConfigOrder\.First\("), Is.True,
                "'Enable Mod' carries the F1 order tag (ConfigOrder.First)");
        }
    }

    [Test]
    public void PlayerConfig_CategorySwitchesAreInGeneral()
    {
        // PROJECT_RULES 11 (user, 2026-11-16): the switch of every category is [General] "Enable <Category>"; the only
        // "Enable" that stays in its own section is [DebugLog] Enable
        string src = AllSettingsSource();

        foreach (Match m in Regex.Matches(src, @"\.Bind\(\s*""(?<s>[^""]+)""\s*,\s*""(?<k>[^""]+)"""))
        {
            string section = m.Groups["s"].Value;
            string key = m.Groups["k"].Value;
            if (key == "Enable")
            {
                Assert.That(section, Is.EqualTo("DebugLog"),
                    "[" + section +
                    "] Enable: the switch of a category lives in [General] as 'Enable <Category>' (PROJECT_RULES 11)");
            }

            if (section == "General" && key.StartsWith("Enable ") && key != "Enable Mod")
            {
                Assert.That(Regex.IsMatch(key, @"^Enable [A-Z]"), Is.True,
                    "[General] " + key + ": the category name after 'Enable ' starts with a capital letter");
            }
        }
    }

    [Test]
    public void PlayerConfig_NoSectionHasItsOwnEnableEntry()
    {
        // user, 2026-11-16 (PROJECT_RULES 11): looks at EVERY source file and at section names given as constants, not
        // only at literal Bind("Section", ...) in ModSettings.cs (the GameProbe contract B07 found [Auto-fade] / [World
        // Hose Visuals] Enable that a literal-only search had missed)
        var offenders = new List<string>();
        foreach (string file in Directory.GetFiles(TestPaths.Src, "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text,
                         @"\.Bind(?:<[^>]+>)?\(\s*(?!""DebugLog""\s*,)[^,]+,\s*""Enable""\s*,"))
            {
                offenders.Add(Path.GetFileName(file) + ": " + m.Value);
            }
        }

        Assert.That(offenders, Is.Empty,
            "a category switch is [General] 'Enable <Category>', only [DebugLog] Enable keeps its own section");
    }

    [Test]
    public void PlayerConfig_NamesSayAppearanceNotLook()
    {
        // user, 2026-11-16: config sections and keys are called "Appearance", never "Look"
        string src = AllSettingsSource();

        foreach (Match m in Regex.Matches(src, @"\.Bind\(\s*""(?<s>[^""]+)""\s*,\s*""(?<k>[^""]+)"""))
        {
            Assert.That(
                Regex.IsMatch(m.Groups["s"].Value + " " + m.Groups["k"].Value, @"\bLook\b", RegexOptions.IgnoreCase),
                Is.False,
                "config name '" + m.Groups["s"].Value + " / " + m.Groups["k"].Value +
                "': use 'Appearance', not 'Look'");
        }
    }

    [Test]
    public void PlayerConfig_HasNoMenuKey()
    {
        string src = File.ReadAllText(Path.Combine(TestPaths.ModDir, "src", "Configuration", "ModSettings.cs"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Regex.IsMatch(src, @"Bind\(\s*""[^""]*""\s*,\s*""MenuKey"""), Is.False,
                "no mod has its own menu key: the menu is tabs in the KY hub (F6, KydlCore)");
            Assert.That(Regex.IsMatch(src, @"ConfigEntry<KeyCode>\s+MenuKey"), Is.False,
                "no MenuKey entry (KydlCore owns the hub key)");
        }
    }

    [Test]
    public void ConfigDescriptions_DoNotTalkAboutOldVersions()
    {
        string src = File.ReadAllText(Path.Combine(TestPaths.ModDir, "src", "Configuration", "ModSettings.cs"));

        foreach (Match m in Regex.Matches(src, @"Bind\([^;]*?""(?<d>[^""]{20,})"""))
        {
            Assert.That(
                Regex.IsMatch(m.Groups["d"].Value, @"\b(previous|formerly|renamed|old value|used to|before version)\b",
                    RegexOptions.IgnoreCase), Is.False, m.Groups["d"].Value);
        }
    }
}
