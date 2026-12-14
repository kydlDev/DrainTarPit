// PieceUnlockRulesTests.cs - User, 2026-11-04: the pipes are learned only after tar has been collected, the pump ...

using DrainTarPit.Building;

namespace DrainTarPit.Tests.Unit;

/// <summary>
///     User, 2026-11-04: the pipes are learned only after tar has been collected, the pump only after iron ingots.
///     These tests prove the rule the Harmony postfix (Player.HaveRequirements, IsKnown) and the periodic learning use.
/// </summary>
[TestFixture]
public class PieceUnlockRulesTests
{
    private static readonly string[] Registered =
    {
        "DTP_Pump_Manual", "DTP_Hose_IntakeStrainer", "DTP_Hose_OutletNozzle",
        "DTP_Hose_Straight_1m", "DTP_Hose_Straight_2m", "DTP_Hose_Elbow90"
    };

    [TestCase("DTP_Pump_Manual", "Iron")]
    [TestCase("DTP_Pump_Manual(Clone)", "Iron")]
    [TestCase("DTP_Hose_IntakeStrainer", "Tar")]
    [TestCase("DTP_Hose_OutletNozzle", "Tar")]
    [TestCase("DTP_Hose_Straight_1m", "Tar")]
    [TestCase("DTP_Hose_Straight_2m", "Tar")]
    [TestCase("DTP_Hose_Elbow90", "Tar")]
    public void Needs_PumpWantsIronEverythingElseTar(string piece, string item)
    {
        Assert.That(PieceUnlockRules.Needs(piece), Is.EqualTo(item));
    }

    [Test]
    public void IsOurs_AcceptsEverySixRegisteredPieceAlsoAsClone()
    {
        foreach (string name in Registered)
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(PieceUnlockRules.IsOurs(Registered, name), Is.True, name);
                Assert.That(PieceUnlockRules.IsOurs(Registered, name + "(Clone)"), Is.True, name + "(Clone)");
            }
        }
    }

    [TestCase("piece_workbench")]
    [TestCase("DTP_PoolSign")]
    [TestCase("")]
    [TestCase(null)]
    public void IsOurs_RefusesForeignPieces(string name)
    {
        Assert.That(PieceUnlockRules.IsOurs(Registered, name), Is.False);
    }

    [Test]
    public void IsOurs_NothingRegisteredYetMeansNotOurs()
    {
        Assert.That(PieceUnlockRules.IsOurs(null, "DTP_Pump_Manual"), Is.False);
    }

    // game answer true = the game's own rule ("every requirement material known") would already show it

    [Test]
    public void KnownAnswer_OurPieceStaysHiddenUntilTheUnlockItemWasCollected_EvenWhenTheGameWouldShowIt()
    {
        Assert.That(PieceUnlockRules.KnownAnswer(true, true, true, false), Is.False);
    }

    [Test]
    public void KnownAnswer_OurPieceShowsOnceTheUnlockItemWasCollected_EvenWhenTheGameWouldHideIt()
    {
        Assert.That(PieceUnlockRules.KnownAnswer(false, true, true, true), Is.True);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void KnownAnswer_ForeignPiecesKeepTheGamesAnswer(bool game)
    {
        Assert.That(PieceUnlockRules.KnownAnswer(game, true, false, false), Is.EqualTo(game));
        Assert.That(PieceUnlockRules.KnownAnswer(game, true, false, true), Is.EqualTo(game));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void KnownAnswer_ModOffKeepsTheGamesAnswer(bool game)
    {
        Assert.That(PieceUnlockRules.KnownAnswer(game, false, true, false), Is.EqualTo(game));
        Assert.That(PieceUnlockRules.KnownAnswer(game, false, true, true), Is.EqualTo(game));
    }

    [Test]
    public void FreshCharacter_NoPieceIsVisible()
    {
        foreach (string name in Registered)
        {
            Assert.That(PieceUnlockRules.KnownAnswer(true, true, true, false), Is.False, name);
        }
    }

    [Test]
    public void TarCollected_ShowsThePipesButNotThePump()
    {
        foreach (string name in Registered)
        {
            bool collected = PieceUnlockRules.Needs(name) == "Tar"; // only tar so far
            bool shown = PieceUnlockRules.KnownAnswer(false, true, true, collected);
            Assert.That(shown, Is.EqualTo(!name.Contains("Pump")), name);
        }
    }

    [Test]
    public void IronCollected_ShowsOnlyThePump()
    {
        foreach (string name in Registered)
        {
            bool collected = PieceUnlockRules.Needs(name) == "Iron"; // only iron so far
            bool shown = PieceUnlockRules.KnownAnswer(false, true, true, collected);
            Assert.That(shown, Is.EqualTo(name.Contains("Pump")), name);
        }
    }
}
