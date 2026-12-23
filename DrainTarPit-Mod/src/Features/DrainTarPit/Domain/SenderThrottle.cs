// SenderThrottle.cs - Rate limit per sender (player session id) for the drain / deposit RPCs: a sender may ...

using System;
using System.Collections.Generic;
using System.Linq;
using DrainTarPit.Core;

namespace DrainTarPit.Drain;

/// <summary>
///     Rate limit per sender (player session id) for the drain / deposit RPCs: a sender may ask at most once per MinGap
///     seconds. Pure logic (no Unity / game types, the clock is passed in) so it is unit tested
///     (DrainTarPit-Mod/tests/Unit, linked file). Bug #9: the old per-sender dictionaries were never pruned (one entry
///     per player id ever seen until restart). Entries that have not asked for PruneAfter seconds are dropped once the
///     table holds more than PruneAbove senders.
/// </summary>
internal sealed class SenderThrottle
{
    private const double LogSeconds = 2d;

    internal const int PruneAbove = 32; // a server rarely has more players than this pumping at the same time
    internal const float PruneAfter = 30f; // s; far longer than any gap between two strokes of one player

    private readonly Dictionary<long, float> _last = new();
    private readonly float _minGap;

    internal SenderThrottle(float minGap)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SenderThrottle.SenderThrottle(minGap={minGap})");
        }

        _minGap = minGap;
    }

    /// Senders currently remembered (diagnostics / tests).
    internal int Count => _last.Count;

    /// What the last call decided, for the caller's debug line (null before the first call).
    internal string LastReason { get; private set; }

    /// Expected outcome: true exactly when the elapsed time since the sender's last request is not negative and below
    /// MinGap.
    private bool IsWithinGap(float elapsed)
    {
        bool within = elapsed >= 0f && elapsed < _minGap;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SenderThrottle.IsWithinGap(elapsed={elapsed}, minGap={_minGap}): {within}");
        }

        return within;
    }

    /// Expected outcome: the debug text of an allowed request (first request or the gap since the last one, plus how
    /// many idle senders were dropped).
    private static string AllowedDetail(bool seen, float elapsed, int pruned)
    {
        string when = seen ? " after " + elapsed.ToString("0.000") + " s" : " (first request)";
        string dropped = pruned > 0 ? ", " + pruned + " idle senders dropped" : "";
        string text = when + ": allowed" + dropped;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"SenderThrottle.AllowedDetail(seen={seen}, elapsed={elapsed}, pruned={pruned}): {text}");
        }

        return text;
    }

    /// Expected outcome: the request is allowed exactly when this sender has no request within the last MinGap seconds;
    /// an allowed request is remembered as the sender's latest (so the returned value equals "the table now holds `now`
    /// for him").
    internal bool Allow(long sender, float now)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SenderThrottle.Allow", LogSeconds, $"SenderThrottle.Allow(sender={sender}, now={now})");
        }

        float last;
        bool seen = _last.TryGetValue(sender, out last);
        bool tooSoon = seen && IsWithinGap(now - last);
        if (tooSoon)
        {
            LastReason = "sender " + sender + " asked again after " + (now - last).ToString("0.000") + " s (< " +
                         _minGap.ToString("0.00") + " s): refused";
            {
                bool allow = !tooSoon;
                if (RuleLog.IsOn())
                {
                    RuleLog.Every("SenderThrottle.Allow:56", LogSeconds,
                        $"SenderThrottle.Allow: returns {allow} (line 56)");
                }

                return allow;
            }
        }

        _last[sender] = now;
        int pruned = _last.Count > PruneAbove ? Prune(now) : 0;
        LastReason = "sender " + sender + AllowedDetail(seen, now - last, pruned);
        float stored;
        // Stryker disable once all : self-check of the invariant above (the entry was just written), cannot be false
        {
            bool getValue = _last.TryGetValue(sender, out stored) && Math.Abs(stored - now) < 1e-6f;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SenderThrottle.Allow:74", LogSeconds,
                    $"SenderThrottle.Allow: returns {getValue} (line 74)");
            }

            return getValue;
        }
    }

    /// Drops every sender idle for PruneAfter seconds or more. Expected outcome: the number dropped equals the shrink
    /// of the table.
    internal int Prune(float now)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SenderThrottle.Prune", LogSeconds, $"SenderThrottle.Prune(now={now})");
        }

        int before = _last.Count;
        var idle = (from kv in _last where now - kv.Value >= PruneAfter select kv.Key).ToList();
        foreach (long k in idle)
        {
            _last.Remove(k);
        }

        int dropped = before - _last.Count;
        // Stryker disable once all : self-check of the invariant (every idle key is removed exactly once), the -1
        // branch cannot happen
        {
            int prune = dropped == idle.Count ? dropped : -1;
            if (RuleLog.IsOn())
            {
                RuleLog.Every("SenderThrottle.Prune:104", LogSeconds, $"SenderThrottle.Prune: returns {prune} (line " +
                                                                      $"104)");
            }

            return prune;
        }
    }
}
