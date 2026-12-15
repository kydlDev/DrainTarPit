// CommaFixTests.cs - A decimal COMMA typed in the .cfg (the habit in most of Europe) is read by BepInEx as ...

using System;
using System.Globalization;
using System.IO;
using BepInEx.Configuration;

namespace DrainTarPit.Tests.Unit;

/// <summary>
///     A decimal COMMA typed in the .cfg (the habit in most of Europe) is read by BepInEx as a thousands separator (3,5
///     -> 35). ModSettingsCommaFix reads the file before the first Bind and puts the meant value (3.5) back after
///     binding. Real BepInEx ConfigFile on a temp file, the mod's code through the built DLL.
/// </summary>
[TestFixture]
public class CommaFixTests
{
    [SetUp]
    public void MakeDir()
    {
        _dir = Path.Combine(Path.GetTempPath(), "dtp-commafix-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    [TearDown]
    public void DropDir()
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

    private const string Type = "DrainTarPit.ModSettingsCommaFix";
    private string _dir;

    private ConfigFile Config(string text)
    {
        string path = Path.Combine(_dir, "t.cfg");
        File.WriteAllText(path, text);
        return new ConfigFile(path, false);
    }

    private static string[] Capture(ConfigFile c)
    {
        return (string[])ModAssembly.Call(Type, "Capture", c);
    }

    private static void Apply(ConfigFile c, string[] lines)
    {
        ModAssembly.Call(Type, "Apply", c, lines);
    }

    [Test]
    public void FloatWithComma_GetsTheMeantValue_AfterBinding()
    {
        ConfigFile c = Config("[Drain]\n\nRadius = 3,5\n");
        string[] lines = Capture(c);
        ConfigEntry<float> radius = c.Bind("Drain", "Radius", 1f);

        Apply(c, lines);

        Assert.That(radius.Value, Is.EqualTo(3.5f));
    }

    [Test]
    public void DoubleWithComma_GetsTheMeantValue_AndNegativeNumbersWork()
    {
        ConfigFile c = Config("[A]\nRate = -0,25\n");
        string[] lines = Capture(c);
        ConfigEntry<double> rate = c.Bind("A", "Rate", 1.0);

        Apply(c, lines);

        Assert.That(rate.Value, Is.EqualTo(-0.25));
    }

    [Test]
    public void IntegerEntryWithComma_IsLeftAlone()
    {
        ConfigFile c = Config("[A]\nCount = 3,5\n");
        string[] lines = Capture(c);
        ConfigEntry<int> count = c.Bind("A", "Count", 7);
        int before = count.Value;

        Apply(c, lines);

        Assert.That(count.Value, Is.EqualTo(before));
    }

    [Test]
    public void TextEntryWithComma_IsLeftAlone()
    {
        ConfigFile c = Config("[A]\nName = 3,5\n");
        string[] lines = Capture(c);
        ConfigEntry<string> name = c.Bind("A", "Name", "x");

        Apply(c, lines);

        Assert.That(name.Value, Is.EqualTo("3,5"));
    }

    [Test]
    public void NormalDotNumber_IsLeftAlone()
    {
        ConfigFile c = Config("[A]\nRadius = 4.25\n");
        string[] lines = Capture(c);
        ConfigEntry<float> radius = c.Bind("A", "Radius", 1f);

        Apply(c, lines);

        Assert.That(radius.Value, Is.EqualTo(4.25f));
    }

    [Test]
    public void SameKeyInAnotherSection_IsNotTouched()
    {
        ConfigFile c = Config("[A]\nRadius = 3,5\n[B]\nRadius = 2\n");
        string[] lines = Capture(c);
        ConfigEntry<float> a = c.Bind("A", "Radius", 1f);
        ConfigEntry<float> b = c.Bind("B", "Radius", 1f);

        Apply(c, lines);

        Assert.That(new[] { a.Value, b.Value }, Is.EqualTo(new[] { 3.5f, 2f }));
    }

    [Test]
    public void KeyThatIsNotBound_IsIgnored_NoException()
    {
        ConfigFile c = Config("[A]\nGhost = 3,5\n");
        string[] lines = Capture(c);

        Assert.DoesNotThrow(() => Apply(c, lines));
    }

    [Test]
    public void NoFile_CaptureGivesNull_ApplyDoesNothing()
    {
        var c = new ConfigFile(Path.Combine(_dir, "missing.cfg"), false);
        File.Delete(Path.Combine(_dir, "missing.cfg"));

        Assert.That(Capture(c), Is.Empty);
        Assert.DoesNotThrow(() => Apply(c, null));
        Assert.DoesNotThrow(() => Apply(null, new[] { "x" }));
        Assert.That(Capture(null), Is.Empty);
    }

    [Test]
    public void ClampedByTheEntryRange_AsUsual()
    {
        ConfigFile c = Config("[A]\nRadius = 99,5\n");
        string[] lines = Capture(c);
        ConfigEntry<float> radius = c.Bind("A", "Radius", 1f,
            new ConfigDescription("", new AcceptableValueRange<float>(0f, 8f)));

        Apply(c, lines);

        Assert.That(radius.Value, Is.EqualTo(8f));
    }

    [Test]
    public void CommentsAndBlankLines_AreSkipped()
    {
        ConfigFile c = Config("# Radius = 3,5\n[A]\n\n## text\nRadius = 3,5\n");
        string[] lines = Capture(c);
        ConfigEntry<float> radius = c.Bind("A", "Radius", 1f);

        Apply(c, lines);

        Assert.That(radius.Value.ToString(CultureInfo.InvariantCulture), Is.EqualTo("3.5"));
    }

    [Test]
    public void Capture_FileCannotBeRead_ReturnsNull_NoException()
    {
        ConfigFile c = Config("[A]\nRadius = 3,5\n");

        using (new FileStream(c.ConfigFilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.That(Capture(c), Is.Empty,
                "a config file another program holds open must not break the start of the mod");
        }
    }

    [Test]
    public void Capture_ExistingFile_ReturnsItsLines()
    {
        ConfigFile c = Config("[A]\nRadius = 3,5\n");

        Assert.That(Capture(c), Does.Contain("Radius = 3,5"));
    }
}
