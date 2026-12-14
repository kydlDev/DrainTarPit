using DrainTarPit.Core;
using KydlCore.Common;

namespace DrainTarPit.Pump;

/// The pump's ZDO keys and RPC names: who is mounted, the player-clip phase, the lever animator state, the stroke count
/// and the nozzle pour. Every client that has the pump loaded reads them. Stored inside worlds: never rename the
/// strings.
internal static class PumpZdo
{
    public const string Strokes = "DTP_strokes";

    public const string SplashSeq = "DTP_splashSeq",
        SplashVol = "DTP_splashVol",
        Nozzle = "DTP_nozzle",
        NozzleDir = "DTP_nozzleDir";

    public const string User = "DTP_user", UserName = "DTP_userName", Phase = "DTP_phase", PhaseSeq = "DTP_phaseSeq";
    public const string Active = "DTP_active", Pumping = "DTP_pumping", PumpSeq = "DTP_pumpSeq";

    public const string
        // what the pump is moving (PumpLiquid as int), so every client colours the slug / pour the same way
        Liquid = "DTP_pumpLiquid";

    public const string RpcMount = "DTP_Mount", RpcMountReply = "DTP_MountReply";

    public static bool IsAlive(long playerId)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PumpZdo.IsAlive", 2d, $"PumpZdo.IsAlive(playerId={playerId})");
        }

        var pl = Player.GetPlayer(playerId);
        {
            bool isAlive = pl != null && !pl.IsDead();
            if (RuleLog.IsOn())
            {
                ModLog.Every("PumpZdo.IsAlive:20", 2d, $"PumpZdo.IsAlive: returns {isAlive} (line 20)");
            }

            return isAlive;
        }
    }
}
