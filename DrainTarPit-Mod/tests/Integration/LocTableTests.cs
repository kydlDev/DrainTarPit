// LocTableTests.cs - The player-facing English text table of DrainTarPit (DrainTarPit.DtpText.En; English ...

using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrainTarPit.Tests.Integration;

/// <summary>
///     The player-facing English text table of DrainTarPit (DrainTarPit.DtpText.En; English only since 2.0.0) and the
///     shared JSON writer of KydlCore.Common.Loc. The table is plain data, so everything that can go wrong with it (a
///     blank text, a mangled character, a quote that breaks the generated JSON) is checkable without the game. Internal
///     types are read by reflection from the built DLL.
/// </summary>
[TestFixture]
public class LocTableTests
{
    private const string TextType = "DrainTarPit.DtpText";
    private const string LocType = "KydlCore.Common.Loc";
    private static readonly Regex Mojibake = new("[\u00C2\u00C3][\u0080-\u00BF]");

    private static Dictionary<string, string> English =>
        (Dictionary<string, string>)ModAssembly.GetStatic(TextType, "En");

    public static IEnumerable<string> EnglishKeys()
    {
        return English.Keys.ToList();
    }

    [Test]
    public void Table_English_HoldsEveryPlayerFacingString()
    {
        Assert.That(English, Has.Count.GreaterThan(40),
            "the English table should hold every player-facing string of the pump and the hoses");
    }

    [TestCaseSource(nameof(EnglishKeys))]
    public void Key_AnyEntry_StartsWithDtpPrefix(string key)
    {
        Assert.That(key, Does.StartWith("dtp_"),
            "all tokens of this mod share one prefix so they cannot clash with other mods");
    }

    [TestCaseSource(nameof(EnglishKeys))]
    public void Text_AnyEntry_IsNotBlank(string key)
    {
        Assert.That(English[key], Is.Not.Null.And.Not.Empty.And.Not.Matches(@"^\s+$"));
    }

    [Test]
    public void Text_AllEntries_ContainNoUnicodeReplacementCharacter()
    {
        var bad = English.Where(kv => kv.Value.IndexOf('\uFFFD') >= 0).Select(kv => kv.Key).ToList();

        Assert.That(bad, Is.Empty,
            "U+FFFD means the source file was saved in a different encoding than it is compiled with");
    }

    [Test]
    public void Text_AllEntries_ContainNoMojibakeSequences()
    {
        var bad = English.Where(kv => Mojibake.IsMatch(kv.Value)).Select(kv => kv.Key).ToList();

        Assert.That(bad, Is.Empty, "UTF-8 text that was decoded as Windows-1252 shows up as sequences like 'A�A�'");
    }

    // Loc.ToJson (the old localization feed) no longer exists: KydlCore 1.2.0 registers the English table itself
    // (Loc.Register), so the three ToJson_* tests were removed with the KydlCore 1.2.0 pass (2.0.2, Agent-36).

    // Loc.T (the lookup with the game's Localization as the first choice and the English table as fallback) is NOT
    // tested here: it calls the game's Localization class, which needs .NET Standard 2.1 types (ReadOnlySpan) that a
    // .NET Framework test host does not have (checked: TypeLoadException). That path is covered by the TestLab suite
    // (startup-clean) and the in-game hover texts.

    [Test]
    public void Token_AnyKey_AddsTheDollarPrefix()
    {
        Assert.That(ModAssembly.Call(LocType, "Token", "dtp_pump"), Is.EqualTo("$dtp_pump"));
    }
}
