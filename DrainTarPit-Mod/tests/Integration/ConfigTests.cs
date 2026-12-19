// ConfigTests.cs - The mod's real config binding (DrainTarPit.ModSettings.Bind) run against real BepInEx ...

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;

namespace DrainTarPit.Tests.Integration;

/// <summary>
///     The mod's real config binding (DrainTarPit.ModSettings.Bind) run against real BepInEx ConfigFile objects that
///     read and write real .cfg files in a temporary folder (never the player's config, never a save file). No game
///     running: ModSettings only needs BepInEx and the managed Unity assembly (KeyCode, Mathf). Reached by reflection
///     from the built DLL.
/// </summary>
[TestFixture]
public class ConfigTests
{
    [SetUp]
    public void SetUp()
    {
        // inside the tests folder, not %TEMP%: PROJECT_RULES rule 4 (nothing outside <workspace>). Git-ignored.
        _dir = Path.Combine(TestPaths.TestsRoot, ".tmp", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "test.cfg");
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch (IOException)
        {
            // the file may still be locked; the test only needs it gone when it can be
        }
    }

    private const string Settings = "DrainTarPit.ModSettings";
    private string _dir, _path;

    private static string Cfg(params string[] lines)
    {
        return string.Join(Environment.NewLine, lines) + Environment.NewLine;
    }

    private ConfigFile BindFile(string existingFileText = null, string path = null)
    {
        path = path ?? _path;
        if (existingFileText != null)
        {
            File.WriteAllText(path, existingFileText);
        }

        var cfg = new ConfigFile(path, true);
        ModAssembly.Call(Settings, "Bind", cfg);
        return cfg;
    }

    private static ConfigEntryBase Entry(string field)
    {
        object found = ModAssembly.GetStatic(Settings, field);
        // an action key is a KydlCore KyKey: its shortcut setting is the entry
        System.Reflection.PropertyInfo setting = found.GetType().GetProperty("Setting");
        return (ConfigEntryBase)(found is ConfigEntryBase || setting == null ? found : setting.GetValue(found, null));
    }

    // the main key of a shortcut setting, by name (the test project has no UnityEngine reference)
    private static string MainKey(string field)
    {
        object shortcut = Value(field);
        return shortcut.GetType().GetProperty("MainKey").GetValue(shortcut, null).ToString();
    }

    private static object Value(string field)
    {
        return Entry(field).BoxedValue;
    }

    // ---------------------------------------------------------------- fresh file / defaults

    [Test]
    public void Bind_NoFileYet_WritesTheFileWithEverySection()
    {
        ConfigFile cfg = BindFile();
        cfg.Save();

        string text = File.ReadAllText(_path);
        Assert.That(File.Exists(_path), Is.True);
        foreach (string section in new[]
                 {
                     "[General]", "[DebugLog]", "[Effects]", "[Building]", "[Drain]", "[World Hose Visuals]",
                     "[Build Time Hose Visuals]"
                 })
        {
            Assert.That(text, Does.Contain(section));
        }
    }

    [Test]
    public void Bind_NoFileYet_UsesTheDocumentedDefaults()
    {
        BindFile();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Value("VolumePerStroke"), Is.EqualTo(6f));
            Assert.That(Value("DrainRadius"), Is.EqualTo(4f));
            Assert.That(Value("LiquidFlowSpeed"), Is.EqualTo(3.5f));
            Assert.That(Value("MaxChainPieces"), Is.EqualTo(40));
            Assert.That(Value("RefillMinutes"), Is.EqualTo(60f));
            Assert.That((bool)Value("EnableMod"), Is.EqualTo(true));
            Assert.That((bool)Value("SoundEffects"), Is.EqualTo(true));
            Assert.That((bool)Value("TarSplashSound"), Is.EqualTo(true));
            Assert.That((bool)Value("AutoReach"), Is.EqualTo(true));
            Assert.That(MainKey("TiltKey"), Is.EqualTo("LeftAlt"));
            Assert.That(Value("BuildHoseStyle").ToString(), Is.EqualTo("Solid"));
        }
    }

    [Test]
    public void Bind_NoFileYet_EveryDefaultIsInsideItsAcceptableRange()
    {
        ConfigFile cfg = BindFile();

        foreach (ConfigDefinition def in cfg.Keys)
        {
            ConfigEntryBase entry = cfg[def];
            AcceptableValueBase accepted = entry.Description.AcceptableValues;
            if (accepted == null)
            {
                continue;
            }

            Assert.That(accepted.IsValid(entry.DefaultValue), Is.True,
                def.Section + "/" + def.Key + " default " + entry.DefaultValue);
        }
    }

    [Test]
    public void Bind_EmptyFile_UsesDefaults()
    {
        BindFile("");

        Assert.That(Value("VolumePerStroke"), Is.EqualTo(6f));
    }

    [Test]
    public void Bind_CalledTwiceOnTheSameFile_DoesNotThrowAndKeepsValues()
    {
        ConfigFile cfg = BindFile();

        Assert.DoesNotThrow(() => ModAssembly.Call(Settings, "Bind", cfg));
        Assert.That(Value("VolumePerStroke"), Is.EqualTo(6f));
    }

    // ---------------------------------------------------------------- T-068 config review (user, 2026-10-21)

    [Test]
    public void Bind_NoFileYet_HoseVisualDefaults()
    {
        BindFile();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Value("WorldHoseStyle").ToString(), Is.EqualTo("Default"));
            Assert.That((float)Value("WorldHoseOpacity"), Is.EqualTo(0.45f).Within(1e-6f));
            Assert.That((float)Value("BuildHoseOpacity"), Is.EqualTo(0.45f).Within(1e-6f));
        }
    }

    [Test]
    public void Bind_NoFileYet_FixedValuesAreNotInTheFile()
    {
        ConfigFile cfg = BindFile();
        cfg.Save();
        string text = File.ReadAllText(_path);

        foreach (string key in new[]
                 {
                     "AlbedoBrightness", "ShaderName", "UseMaskMap", "PoolMeshFix", "PoolMeshReach",
                     "SignBoardBrightness", "SignTextBrightness",
                     "WaterStyle", "EditorKey", "PieceHealth", "DrySound", "PumpDroplets", "SoundTailSeconds",
                     "SyncPour", "TarSlugLength",
                     "WaterSplashOffset", "AllowWater", "PitFlowBoost", "PoolFilmDepth", "AttachBool",
                     "AttachClipOverride", "StaminaPerStroke",
                     "HandIK", "MaxAutoStep", "TestOutDir", "ConfigVersion", "TarFlowSpeed", "WaterCellSize",
                     "DepositTar", "DepositWater", "PoolWalls", "PoolMenuKey", "WaterDepthLook", "LiquidCellSize",
                     "WaterSplashSound"
                 })
        {
            Assert.That(text, Does.Not.Match(@"(?m)^" + key + @"\s*="), key + " must not be in the player's config");
        }
    }

    [Test]
    public void Bind_FixedValues_HaveTheChosenValues()
    {
        BindFile();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Fixed("AlbedoBrightness"), Is.EqualTo(1.5f));
            Assert.That(Fixed("PieceHealth"), Is.EqualTo(400f));
            Assert.That(Fixed("AllowWater"), Is.EqualTo(false), "water pumping comes with WaterAndTarPools");
            Assert.That(Fixed("SoundTailSeconds"), Is.EqualTo(0.3f));
            Assert.That(Fixed("TarSlugLength"), Is.EqualTo(2f));
            Assert.That(Fixed("WaterSplashOffset"), Is.EqualTo(-0.3f));
            Assert.That(Fixed("PumpDroplets"), Is.EqualTo(false));
            Assert.That(Fixed("SyncPour"), Is.EqualTo(true));
            Assert.That(Fixed("AttachBool"), Is.EqualTo("attach_chair"));
        }
    }

    private static object Fixed(string field)
    {
        object t = ModAssembly.GetStatic(Settings, field);
        return t.GetType().GetProperty("Value").GetValue(t, null);
    }

    [Test]
    public void Bind_OldEntriesInTheFile_AreDroppedFromTheSavedFile()
    {
        BindFile(Cfg("[General]", "ConfigVersion = 5", "DebugLog = true", "[Visuals]", "AlbedoBrightness = 2",
            "ClearHoses = false", "[Effects]", "Effects = true", "TarFlow = true"));

        string text = File.ReadAllText(_path);
        foreach (string key in new[]
                     { "ConfigVersion", "AlbedoBrightness", "ClearHoses", "TarFlow", "Effects", "DebugLog" })
        {
            Assert.That(text, Does.Not.Match(@"(?m)^" + key + @"\s*="), key);
        }
    }

    [Test]
    public void Bind_VolumePerStroke_IsLimitedTo5To30()
    {
        BindFile(Cfg("[Drain]", "VolumePerStroke = 100"));

        Assert.That((float)Value("VolumePerStroke"), Is.EqualTo(30f));
    }

    [Test]
    public void Bind_RefillMinutes_IsLimitedTo10To120()
    {
        BindFile(Cfg("[Drain]", "RefillMinutes = 0"));

        Assert.That((float)Value("RefillMinutes"), Is.EqualTo(10f));
    }

    [Test]
    public void Bind_Descriptions_DoNotTalkAboutOlderVersions()
    {
        ConfigFile cfg = BindFile();

        foreach (ConfigDefinition def in cfg.Keys)
        {
            string d = cfg[def].Description.Description;
            foreach (string word in new[]
                     {
                         "old behaviour", "previous", "replaces the old", "before 20", "was the 0.", "(user", "2026"
                     })
            {
                Assert.That(d, Does.Not.Contain(word), def.Section + "/" + def.Key);
            }
        }
    }

    // ---------------------------------------------------------------- bad input

    [Test]
    public void Bind_MalformedNumber_FallsBackToTheDefault()
    {
        BindFile(Cfg("[Drain]", "VolumePerStroke = abc", "DrainRadius = 3"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Value("VolumePerStroke"), Is.EqualTo(6f));
            Assert.That(Value("DrainRadius"), Is.EqualTo(3f), "a bad neighbour must not spoil a good value");
        }
    }

    [Test]
    public void Bind_UnknownKeyCode_ReadsAsNoKey()
    {
        BindFile(Cfg("[Building]", "TiltKey = NotARealKey"));

        Assert.That(MainKey("TiltKey"), Is.EqualTo("None"));
    }

    [Test]
    public void Bind_FileWithGarbageLines_DoesNotThrowAndKeepsGoodValues()
    {
        Assert.DoesNotThrow(() =>
            BindFile(Cfg("this is not a config line", "[Drain]", "= = =", "DrainRadius = 3", "[", "]")));

        Assert.That(Value("DrainRadius"), Is.EqualTo(3f));
    }

    [Test]
    public void Bind_NumberWithCommaDecimal_IsNotMisreadAsAnotherValue()
    {
        BindFile(Cfg("[Drain]", "DrainRadius = 3,5"));

        Assert.That((float)Value("DrainRadius"), Is.EqualTo(4f).Or.EqualTo(3.5f),
            "either the default or 3.5, never 35 (a locale bug would multiply the value)");
    }

    [Test]
    public void Bind_ValuesBeyondTheAcceptableRange_AreClampedIntoTheRange()
    {
        ConfigFile probe = BindFile();
        var text = new StringBuilder();
        var expectedKeys = new List<ConfigDefinition>();
        foreach (ConfigDefinition def in probe.Keys.OrderBy(d => d.Section))
        {
            AcceptableValueBase accepted = probe[def].Description.AcceptableValues;
            if (accepted == null)
            {
                continue;
            }

            PropertyInfo maxProp = accepted.GetType().GetProperty("MaxValue");
            if (maxProp == null)
            {
                continue;
            }

            object max = maxProp.GetValue(accepted, null);
            string beyond = null;
            if (max is float && (float)max < 1e8f)
            {
                beyond = ((float)max + 1000f).ToString(CultureInfo.InvariantCulture);
            }
            else if (max is int && (int)max < int.MaxValue - 2000)
            {
                beyond = ((int)max + 1000).ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                // nothing else to do for this case
            }

            if (beyond == null)
            {
                continue;
            }

            text.AppendLine("[" + def.Section + "]").AppendLine(def.Key + " = " + beyond);
            expectedKeys.Add(def);
        }

        Assume.That(expectedKeys, Is.Not.Empty, "no ranged numeric entries found");

        ConfigFile second = BindFile(text.ToString(), Path.Combine(_dir, "range.cfg"));

        foreach (ConfigDefinition def in expectedKeys)
        {
            ConfigEntryBase entry = second[def];
            Assert.That(entry.Description.AcceptableValues.IsValid(entry.BoxedValue), Is.True,
                def.Section + "/" + def.Key + " = " + entry.BoxedValue);
        }
    }

    // ---------------------------------------------------------------- write / read round trip

    [Test]
    public void SaveAndReload_ChangedValue_SurvivesTheRoundTrip()
    {
        ConfigFile cfg = BindFile();
        ((ConfigEntry<float>)Entry("VolumePerStroke")).Value = 7f;
        cfg.Save();

        BindFile();

        Assert.That(Value("VolumePerStroke"), Is.EqualTo(7f));
    }

    [Test]
    public void SaveAndReload_NothingChanged_KeepsTheFileStable()
    {
        ConfigFile cfg = BindFile();
        cfg.Save();
        string first = File.ReadAllText(_path);

        ConfigFile again = BindFile();
        again.Save();

        Assert.That(File.ReadAllText(_path), Is.EqualTo(first),
            "binding an already-current file must not rewrite it differently");
    }
}
