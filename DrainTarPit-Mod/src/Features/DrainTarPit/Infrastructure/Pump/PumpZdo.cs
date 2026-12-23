// PumpZdo.cs - / The pump's ZDO keys and RPC names: who is mounted, the player-clip phase, the lever ...

using DrainTarPit.Core;
using KydlCore.Common;

namespace DrainTarPit.Pump;

/// The pump's ZDO keys and RPC names: who is mounted, the player-clip phase, the lever animator state, the stroke count
/// and the nozzle pour. Every client that has the pump loaded reads them. Stored inside worlds: never rename the
/// strings.
internal static class PumpZdo
{
    private const double LogSeconds = 2d;

    internal const string Strokes = "DTP_strokes";

    internal const string SplashSeq = "DTP_splashSeq",
        SplashVol = "DTP_splashVol",
        Nozzle = "DTP_nozzle",
        NozzleDir = "DTP_nozzleDir";

    internal const string User = "DTP_user", UserName = "DTP_userName", Phase = "DTP_phase", PhaseSeq = "DTP_phaseSeq";
    internal const string Active = "DTP_active", Pumping = "DTP_pumping", PumpSeq = "DTP_pumpSeq";

    // what the pump is moving (PumpLiquid as int), so every client colours the slug / pour the same way
    internal const string Liquid = "DTP_pumpLiquid";

    internal const string RpcMount = "DTP_Mount", RpcMountReply = "DTP_MountReply";

    internal static bool IsAlive(long playerId)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpZdo.IsAlive", LogSeconds, $"PumpZdo.IsAlive(playerId={playerId})");
        }

        var pl = Player.GetPlayer(playerId);
        {
            bool isAlive = pl != null && !pl.IsDead();
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpZdo.IsAlive:20", LogSeconds, $"PumpZdo.IsAlive: returns {isAlive} (line 20)");
            }

            return isAlive;
        }
    }
}
