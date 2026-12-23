// DrainRulesPropertyTests.cs - Property tests (FsCheck) of the pump's sender throttle and the piece unlock rules

using System.Collections.Generic;
using System.Linq;
using DrainTarPit.Building;
using DrainTarPit.Drain;
using FsCheck;

namespace DrainTarPit.Tests.Unit;

/// <summary>
///     Property tests (FsCheck): the throttle lets a player pump again exactly when the pause is over, whatever the
///     other players do, and a built piece is known by the name of its prefab.
/// </summary>
[TestFixture]
public class DrainRulesPropertyTests
{
    private const float Step = 0.125f; // binary fraction: the times add up without rounding
    private const float MinGap = 0.5f;

    /// Requests of up to 50 players (more than the 32 after which idle ones are dropped), 0 to 5 s apart.
    private static Arbitrary<List<(long Sender, int Steps)>> Requests()
    {
        Gen<(long Sender, int Steps)> one = from sender in Gen.Choose(1, 50)
                                            from steps in Gen.Frequency(
                                                System.Tuple.Create(9, Gen.Choose(0, 3)),
                                                System.Tuple.Create(1, Gen.Choose(4, 40)))
                                            select ((long)sender, steps);
        return Gen.ListOf(one).Select(l => l.ToList()).ToArbitrary();
    }

    [Test]
    public void Throttle_AllowsExactlyWhatAListOfTheLastTimesAllows()
    {
        Props.Check(Prop.ForAll(Requests(), requests =>
        {
            var throttle = new SenderThrottle(MinGap);
            var last = new Dictionary<long, float>(); // the simple way: remembers everybody for ever
            float now = 0f;
            foreach ((long sender, int steps) in requests)
            {
                now += steps * Step;
                bool expected = !last.TryGetValue(sender, out float before) || now - before >= MinGap;
                if (throttle.Allow(sender, now) != expected)
                {
                    return false;
                }

                if (expected)
                {
                    last[sender] = now;
                }
            }

            return true;
        }));
    }

    [Test]
    public void Throttle_NeverRemembersMoreThanThePlayersThatPumped()
    {
        Props.Check(Prop.ForAll(Requests(), requests =>
        {
            var throttle = new SenderThrottle(MinGap);
            float now = 0f;
            foreach ((long sender, int steps) in requests)
            {
                now += steps * Step;
                throttle.Allow(sender, now);
            }

            return throttle.Count <= requests.Select(r => r.Sender).Distinct().Count();
        }));
    }

    [Test]
    public void Clean_ABuiltPieceHasTheNameOfItsPrefab()
    {
        Props.Check(Prop.ForAll(Props.TextFrom("DTP_pumpHose12 ()Clone", 30).ToArbitrary(),
            name => PieceUnlockRules.Clean(name + "(Clone)") == name));
    }

    [Test]
    public void IsOurs_EveryRegisteredPieceAndItsCopies_AndNothingLonger()
    {
        Gen<List<string>> names = Gen.NonEmptyListOf(Props.TextFrom("DTPpump_hose", 12)).Select(l => l.ToList());
        Props.Check(Prop.ForAll(names.ToArbitrary(), registered =>
            registered.All(n => PieceUnlockRules.IsOurs(registered, n) &&
                                PieceUnlockRules.IsOurs(registered, n + "(Clone)")) &&
            !PieceUnlockRules.IsOurs(registered, string.Concat(registered) + "#")));
    }

    [Test]
    public void KnownAnswer_LeavesTheGamesAnswerAlone_ForOtherPiecesAndWhenTheModIsOff()
    {
        Props.Check(Prop.ForAll(Arb.From<bool>(), Arb.From<bool>(), Arb.From<bool>(), (game, modOn, collected) =>
            PieceUnlockRules.KnownAnswer(game, modOn, false, collected) == game &&
            PieceUnlockRules.KnownAnswer(game, false, true, collected) == game &&
            PieceUnlockRules.KnownAnswer(game, true, true, collected) == collected));
    }
}
