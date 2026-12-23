// ModSync.cs - Network compatibility and the server's say over its settings, through KydlCore 1.2.0's ...

using BepInEx.Configuration;
using KydlCore.Common;
using KydlCore.ServerSync;

namespace DrainTarPit;

/// <summary>
///     Network compatibility and the server's say over its settings, through KydlCore 1.2.0's KyNetwork (ServerSync
///     inside KydlCore, MIGRATION_PLAN part 0). EveryoneMustHave: every player on a server needs this mod in exactly
///     this version (the old EveryoneMustHaveMod + Patch); a client-only mod uses KyNetworkLevel.EveryoneMustHave (a
///     player with it still joins servers without it; equal versions when both have it). A shared setting is locked for
///     players who are not server admins; the server's value is used.
/// </summary>
internal static class ModSync
{
    /// <summary>
    ///     The mod's ServerSync instance (made by KydlCore on first use, which is in ModSettings.Bind / Plugin.Awake).
    /// </summary>
    internal static readonly ConfigSync Sync =
        KyNetwork.Register(Plugin.ModGuid, Plugin.ModName, Plugin.ModVersion, KyNetworkLevel.EveryoneMustHave);
}
