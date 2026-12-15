// BundleLoader.cs - / Loads the asset bundle

using System.IO;
using System.Reflection;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Bootstrap;

/// Finds the mod's asset bundle (split out of Plugin).
internal static class BundleLoader
{
    // 1) embedded resource (read fully into memory: LoadFromStream needs the stream to stay open, which breaks
    //    once the stream is disposed -> "ManagedStream object must be readable"), 2) file next to the DLL
    internal static AssetBundle Load()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"BundleLoader.Load: looking for the bundle '{Plugin.BundleName}' (embedded resource first, then the " +
                $"file " +
                $"next to the DLL)");
        }

        Assembly asm = typeof(BundleLoader).Assembly;
        foreach (string res in asm.GetManifestResourceNames())
        {
            if (res != Plugin.BundleName && !res.EndsWith("." + Plugin.BundleName))
            {
                continue;
            }

            using (Stream stream = asm.GetManifestResourceStream(res))
            {
                using (var ms = new MemoryStream())
                {
                    if (stream != null)
                    {
                        stream.CopyTo(ms);
                    }

                    var b = AssetBundle.LoadFromMemory(ms.ToArray());
                    if (b != null)
                    {
                        AssetBundle loadBundle = b;
                        if (RuleLog.IsOn())
                        {
                            ModLog.Verbose($"BundleLoader.Load: returns {loadBundle} (line 192)");
                        }

                        return loadBundle;
                    }
                }
            }
        }

        string path = Path.Combine(Path.GetDirectoryName(asm.Location)!, Plugin.BundleName);
        {
            AssetBundle loadBundleResult = File.Exists(path) ? AssetBundle.LoadFromFile(path) : null;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"BundleLoader.Load: returns {loadBundleResult} (line 206)");
            }

            return loadBundleResult;
        }
    }
}
