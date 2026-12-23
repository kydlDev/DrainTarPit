using BenchmarkDotNet.Attributes;
using DrainTarPit.Building;
using DrainTarPit.Drain;

namespace DrainTarPit.Benchmarks;

/// <summary>
///     Pump request throttle (server side, one call per pump stroke) and the piece unlock rules (asked by the build
///     menu for every piece).
///     Runs: key press
/// </summary>
[MemoryDiagnoser]
public class DrainBenchmarks
{
    private float _now;
    private string[] _registered;
    private SenderThrottle _throttle;

    [Params(4, 40)] public int Senders { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _throttle = new SenderThrottle(0.25f);
        _now = 100f;
        for (int i = 0; i < Senders; i++)
        {
            _throttle.Allow(i, 99f);
        }

        _registered = new[] { "DTP_pipe_straight", "DTP_pipe_corner", "DTP_pipe_t", "DTP_pump", "DTP_valve" };
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _throttle = null;
    }

    [Benchmark]
    public bool AllowAfterGap()
    {
        // every call is a full gap later than the last: the allowed path (stores the time, builds the reason text)
        _now += 1f;
        return _throttle.Allow(Senders / 2, _now);
    }

    [Benchmark]
    public int PruneNothingIdle()
    {
        return _throttle.Prune(1f);
        // the common case: scan every entry, none is idle yet
    }

    // Runs: every frame
    [Benchmark]
    public bool IsOursHit()
    {
        return PieceUnlockRules.IsOurs(_registered, "DTP_valve(Clone)");
    }

    [Benchmark]
    public bool IsOursMiss()
    {
        return PieceUnlockRules.IsOurs(_registered, "wood_wall(Clone)");
    }

    [Benchmark]
    public string Needs()
    {
        return PieceUnlockRules.Needs("DTP_pump");
    }
}
