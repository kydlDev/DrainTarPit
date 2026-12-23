// ZdoKeys.cs - World-save keys. User, 2026-10-20: the old "TPD" prefix (the mod's earlier name) is ...

using DrainTarPit.Core;
using KydlCore.Common;

namespace DrainTarPit.Drain;

/// <summary>
///     World-save keys. User, 2026-10-20: the old "TPD" prefix (the mod's earlier name) is replaced by "DTP"
///     everywhere. Worlds saved before still hold the old keys, so every read falls back to the old key and every write
///     uses the new one: an old pool is carried over the first time it is written again, and nothing saved earlier is
///     lost.
/// </summary>
internal static class ZdoKeys
{
    private const double LogSeconds = 2d;

    internal static bool Bool(ZDO z, string key, string oldKey)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ZdoKeys.Bool", LogSeconds, $"ZdoKeys.Bool(z={z}, key={key}, oldKey={oldKey})");
        }

        return z != null && (z.GetBool(key) || z.GetBool(oldKey));
    }

    internal static int Int(ZDO z, string key, string oldKey)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ZdoKeys.Int", LogSeconds, $"ZdoKeys.Int(z={z}, key={key}, oldKey={oldKey})");
        }

        if (z == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ZdoKeys.Int:17", LogSeconds,
                    $"ZdoKeys.Int: returns 0 (line 32) - inputs (z={z}, key={key}, oldKey={oldKey})");
            }

            return 0;
        }

        int v = z.GetInt(key);
        {
            int result = v != 0 ? v : z.GetInt(oldKey);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ZdoKeys.Int:43", LogSeconds, $"ZdoKeys.Int: returns {result} (line 43)");
            }

            return result;
        }
    }

    internal static float Float(ZDO z, string key, string oldKey)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ZdoKeys.Float", LogSeconds, $"ZdoKeys.Float(z={z}, key={key}, oldKey={oldKey})");
        }

        if (z == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ZdoKeys.Float:25", LogSeconds,
                    $"ZdoKeys.Float: returns 0f (line 62) - inputs (z={z}, key={key}, oldKey={oldKey})");
            }

            return 0f;
        }

        float v = z.GetFloat(key);
        {
            float result = v > 0f ? v : z.GetFloat(oldKey);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ZdoKeys.Float:73", LogSeconds, $"ZdoKeys.Float: returns {result} (line 73)");
            }

            return result;
        }
    }

    internal static long Long(ZDO z, string key, string oldKey)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ZdoKeys.Long", LogSeconds, $"ZdoKeys.Long(z={z}, key={key}, oldKey={oldKey})");
        }

        if (z == null)
        {
            const long result = 0L;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ZdoKeys.Long:92", LogSeconds, $"ZdoKeys.Long: returns {result} (line 92)");
            }

            return result;
        }

        long v = z.GetLong(key);
        {
            long longResult = v > 0L ? v : z.GetLong(oldKey);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ZdoKeys.Long:103", LogSeconds, $"ZdoKeys.Long: returns {longResult} (line 103)");
            }

            return longResult;
        }
    }
}
