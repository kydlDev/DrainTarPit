using DrainTarPit.Core;
using KydlCore.Common;
namespace DrainTarPit.Drain;

/// <summary>
/// World-save keys. User, 2026-10-20: the old "TPD" prefix (the mod's earlier name) is replaced by "DTP" everywhere. Worlds saved before still
/// hold the old keys, so every read falls back to the old key and every write uses the new one: an old pool is carried over the first time it
/// is written again, and nothing saved earlier is lost.
/// </summary>
internal static class ZdoKeys
{
    internal static bool Bool(ZDO z, string key, string oldKey) { return z != null && (z.GetBool(key, false) || z.GetBool(oldKey, false)); }

    internal static int Int(ZDO z, string key, string oldKey)
    {
        if (RuleLog.IsOn()) ModLog.Every("ZdoKeys.Int", 2d, $"ZdoKeys.Int(z={z}, key={key}, oldKey={oldKey})");
        if (z == null) { if (RuleLog.IsOn()) ModLog.Every("ZdoKeys.Int:17", 2d, $"ZdoKeys.Int: returns 0 (line 17) - inputs (z={z}, key={key}, oldKey={oldKey})"); return 0; }
        int v = z.GetInt(key, 0);
        { var returnedAt19 = v != 0 ? v : z.GetInt(oldKey, 0); if (RuleLog.IsOn()) ModLog.Every("ZdoKeys.Int:19", 2d, $"ZdoKeys.Int: returns {returnedAt19} (line 19)"); return returnedAt19; }
    }

    internal static float Float(ZDO z, string key, string oldKey)
    {
        if (RuleLog.IsOn()) ModLog.Every("ZdoKeys.Float", 2d, $"ZdoKeys.Float(z={z}, key={key}, oldKey={oldKey})");
        if (z == null) { if (RuleLog.IsOn()) ModLog.Every("ZdoKeys.Float:25", 2d, $"ZdoKeys.Float: returns 0f (line 25) - inputs (z={z}, key={key}, oldKey={oldKey})"); return 0f; }
        float v = z.GetFloat(key, 0f);
        { var returnedAt27 = v > 0f ? v : z.GetFloat(oldKey, 0f); if (RuleLog.IsOn()) ModLog.Every("ZdoKeys.Float:27", 2d, $"ZdoKeys.Float: returns {returnedAt27} (line 27)"); return returnedAt27; }
    }

    internal static long Long(ZDO z, string key, string oldKey)
    {
        if (RuleLog.IsOn()) ModLog.Every("ZdoKeys.Long", 2d, $"ZdoKeys.Long(z={z}, key={key}, oldKey={oldKey})");
        if (z == null) { var returnedAt33 = 0L; if (RuleLog.IsOn()) ModLog.Every("ZdoKeys.Long:33", 2d, $"ZdoKeys.Long: returns {returnedAt33} (line 33)"); return returnedAt33; }
        long v = z.GetLong(key, 0L);
        { var returnedAt35 = v > 0L ? v : z.GetLong(oldKey, 0L); if (RuleLog.IsOn()) ModLog.Every("ZdoKeys.Long:35", 2d, $"ZdoKeys.Long: returns {returnedAt35} (line 35)"); return returnedAt35; }
    }
}
