// UnitLogSetup.cs - Switches the pure code's debug logging on for the whole unit run (coverage of the log lines)

using System;
using DrainTarPit.Core;

namespace DrainTarPit.Tests.Unit;

/// <summary>
///     The pure code logs through RuleLog, which does nothing until a sink and a switch are connected. The unit run
///     connects both once, so every log line of the code under test runs too (a log line that throws or builds a wrong
///     text then fails a test, and the coverage numbers count the lines that logging adds).
/// </summary>
[SetUpFixture]
public sealed class UnitLogSetup
{
    private Func<bool> _oldOn;
    private Action<string> _oldSink;

    [OneTimeSetUp]
    public void LogOn()
    {
        _oldSink = RuleLog.Sink;
        _oldOn = RuleLog.DebugOn;
        RuleLog.Sink = _ => { };
        RuleLog.DebugOn = () => true;
        TestContext.Out.WriteLine("UnitLogSetup.LogOn: RuleLog switched on for the unit run");
    }

    [OneTimeTearDown]
    public void LogOff()
    {
        RuleLog.Sink = _oldSink;
        RuleLog.DebugOn = _oldOn;
        TestContext.Out.WriteLine("UnitLogSetup.LogOff: RuleLog restored");
    }
}
