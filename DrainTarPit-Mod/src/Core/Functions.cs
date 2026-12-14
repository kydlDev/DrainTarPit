// Functions.cs - Pure rules that need no game types (unit-tested)

using DrainTarPit.Core;

namespace DrainTarPit;

/// <summary>Pure rules that need no game types (unit-tested).</summary>
internal static class Functions
{
    /// <summary>
    ///     A functionality is on only when [General] Enable Mod and its own [Section] Enable are both on.
    /// </summary>
    /// <param name="enableAll">The global switch.</param>
    /// <param name="own">The functionality's own switch.</param>
    /// <returns>True when the functionality should run.</returns>
    internal static bool IsOn(bool enableAll, bool own)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"Functions.IsOn(enableAll={enableAll}, own={own})");
        }

        {
            bool isOn = enableAll && own;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"Functions.IsOn: returns {isOn} (line 14)");
            }

            return isOn;
        }
    }
}
