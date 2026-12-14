// ModTestHooks.cs - KydlCore D-084: hooks for DrakesTestLab suites (tests/TestLab/suites/DrainTarPit). A ...

using DrainTarPit.Bootstrap;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;

namespace DrainTarPit.Testing;

/// <summary>
///     KydlCore D-084: hooks for DrakesTestLab suites (tests/TestLab/suites/DrainTarPit). A hook is a static method
///     with [TestHook("name")]; DrakesTestLab finds it by the attribute's NAME (the mod does not reference
///     DrakesTestLab). Hook names carry the mod id (lowercase) so two mods never clash.
/// </summary>
internal static class ModTestHooks
{
    /// <summary>
    ///     Every test starts here (MIGRATION_DECISIONS C26): the player on the open arena spot 70 m from the lab start,
    ///     facing +z, god mode on.
    /// </summary>
    [TestHook("draintarpit.arena")]
    private static string Arena()
    {
        return TestArena.MovePlayer();
    }

    /// <summary>Is the feature running (FeatureRegistry state after its Enable switches)? id: draintarpit.</summary>
    [TestHook("draintarpit.featureRunning")]
    private static bool FeatureRunning(string id)
    {
        return ModInstaller.Current != null && ModInstaller.Current.Features.IsRunning(id);
    }

    /// <summary>Is this tab (settings) registered in the KY hub right now?</summary>
    [TestHook("draintarpit.tabRegistered")]
    private static bool TabRegistered(string id)
    {
        return KyHub.HasTab(Plugin.ModGuid, id);
    }

    /// <summary>All Startup_* / World_* checks of InGameTests: "PASS: ..." or "FAIL: ...".</summary>
    [TestHook("draintarpit.selftest")]
    private static string SelfTest()
    {
        return TestLabSupport.RunInGameTests(typeof(InGameTests));
    }
}
