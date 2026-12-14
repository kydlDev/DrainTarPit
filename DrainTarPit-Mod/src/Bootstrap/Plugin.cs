// Plugin.cs - Plugin

using System;
using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using DrainTarPit.Bootstrap;
using DrainTarPit.Building;
using DrainTarPit.Core;
using DrainTarPit.Debug;
using DrainTarPit.Effects;
using DrainTarPit.Visuals;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit;

[BepInPlugin(ModGuid, ModName, ModVersion)]
[BepInDependency(KydlCore.Bootstrap.Plugin.ModGuid, "1.2.4")]
// Network check: ModSync.cs (KydlCore 1.2.0 KyNetwork, EveryoneMustHave - MIGRATION_PLAN part 0).
[SuppressMessage("Major Code Smell", "S4055:String literals should not be duplicated or localized",
    Justification = "Log lines are developer text; player-facing text goes through KydlCore Loc (gate G22 checks it)")]
[SuppressMessage("Major Code Smell", "S2931:Classes with \"IDisposable\" members should implement \"IDisposable\"",
    Justification = "The plugin and its watcher live as long as the game process")]
[SuppressMessage("Major Code Smell", "S2696:Instance members should not write to \"static\" fields",
    Justification = "The plugin instance sets its own static singleton once in Awake")]
[SuppressMessage("Major Code Smell", "S2339:Public constant members should not be used",
    Justification = "Public constants are the stable ZDO/prefab keys that other mods and saved worlds read")]
[SuppressMessage("Major Code Smell", "S2223:Non-constant static fields should not be visible",
    Justification = "Config entries are assigned when the settings load (BepInEx Bind); they cannot be readonly")]
public class Plugin : BaseUnityPlugin
{
    private const int Number3 = 3;
    private const double Number2 = 2d;
    private const float Number0p5 = 0.5f;

    public const string ModGuid = "com.kydldev.DrainTarPit";
    public const string ModName = "DrainTarPit";
    private const string KydlToolsGuid = "com.kydldev.KydlTools";
    public const string ModVersion = "2.0.3";
    public const string BundleName = "draintarpit";

    internal static Plugin Instance;
    internal static AssetBundle Bundle;
    private volatile bool _cfgFileChanged;
    private float _cfgReloadAt;
    private int _cfgRetries;

    // --- config hot reload
    // --------------------------------------------------------------------------------------------- BepInEx does not
    // watch the .cfg file: editing it on disk changed nothing until the next start (only the in-game config manager
    // raises SettingChanged). The watcher notices the save, the reload itself runs on the main thread a moment later
    // (editors save in several writes).
    private FileSystemWatcher _cfgWatcher;
    private Harmony _harmony;
    private ModInstaller _installer;

    private void Awake()
    {
        Instance = this;
        ModLog.Init(Logger, ModName,
            () => ModSettings.DebugLog != null &&
                  ModSettings.DebugLog.Value); // first line of the session: "{date&time} - NEW LOG SESSION STARTS HERE"
        ModLog.Info(ModName + " " + ModVersion + " loaded (dll built " +
                    File.GetLastWriteTime(typeof(Plugin).Assembly.Location).ToString("yyyy-MM-dd HH:mm:ss") +
                    ")");
        RuleLog.Sink = ModLog.Verbose; // the pure code logs through ModLog (PROJECT_RULES 8, KydlCore D-103)
        RuleLog.DebugOn = () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value;
        ModSettings.Bind(Config);
        int adminShared =
            ModSync.ShareAdminOnly(Config); // network check + server-decided settings (KydlCore KyNetwork)
        WatchConfigFile();
        Loc.Register(DtpText.WithKeys()); // English only (the tilt help names the configured keys)

        Bundle = LoadBundle();
        if (Bundle == null)
        {
            ModLog.Error("Could not load asset bundle '" + BundleName + "'.");
            return;
        }

        foreach (string n in Bundle.GetAllAssetNames())
        {
            ModLog.Verbose("bundle asset: " + n);
        }

        PumpFx.Preload(); // pump_up / oil_pumped sounds (no-op on a dedicated server)
        KyPrefabs.WhenVanillaAvailable(PieceRegistrar
            .RegisterAll); // KydlCore 1.2.0: safe also when the vanilla prefabs were announced already
        _installer = new ModInstaller(Config);
        bool installed = _installer.Install();
        Config.SettingChanged += (s, e) =>
        {
            if (_installer != null)
            {
                _installer.Refresh();
            }
        };
        ModLog.Verbose("Plugin: ModInstaller " + (installed ? "installed" : "reported a problem"));

        _harmony = new Harmony(ModGuid);
        PatchInstaller.Apply(_harmony, typeof(Plugin).Assembly);
        ModLog.Info("WaterAndTarPools " + (PoolHooks.PoolsInstalled
            ? "is loaded (" + PoolHooks.PoolsMod + ")"
            : "is loaded after this mod or not installed (pools / water come with it)"));
    }

    // user, 2026-11-16 (PROJECT_RULES 33): the console commands exist only while the developer's KydlTools is loaded.
    // Checked in Start (after every plugin has loaded), NOT with a BepInDependency: KydlTools soft-depends on this mod,
    // so a dependency back is a "Cyclic Dependency" and BepInEx loads nothing.
    private void Start()
    {
        if (Chainloader.PluginInfos.ContainsKey(KydlToolsGuid))
        {
            KyCommands.Add(new DtpCommands());
            ModLog.Verbose(
                $"Plugin: KydlTools is loaded - console commands registered ({Chainloader.PluginInfos.Count} plugins " +
                $"loaded)");
        }
        else
        {
            ModLog.Verbose(
                $"Plugin: KydlTools is not loaded - no console commands ({Chainloader.PluginInfos.Count} plugins " +
                $"loaded)");
        }
    }

    private void Update()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Plugin.Update", Number2,
                $"Plugin.Update: config reload due={_cfgReloadAt > 0f}, mod on={ModSettings.On}");
        }

        TickConfigReload();
        PieceUnlock.Tick(); // pipes learned once tar was collected, the pump once iron was (the game's popup)
        // applies a changed [Visuals] HoseStyle / HoseOpacity (to hoses built from now on) on the main thread
        MaterialFixer.Tick();
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"Plugin.OnDestroy: watcher={_cfgWatcher != null}, installer={_installer != null}, " +
                $"harmony={_harmony != null}");
        }

        if (_cfgWatcher != null)
        {
            _cfgWatcher.EnableRaisingEvents = false;
            _cfgWatcher.Dispose();
            _cfgWatcher = null;
        }

        if (_installer != null)
        {
            _installer.Uninstall();
            _installer = null;
        }

        if (_harmony != null)
        {
            _harmony.UnpatchSelf();
        }
    }

    // 1) embedded resource (read fully into memory: LoadFromStream needs the stream to stay open, which breaks
    //    once the stream is disposed -> "ManagedStream object must be readable"), 2) file next to the DLL
    private static AssetBundle LoadBundle()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"Plugin.LoadBundle: looking for the bundle '{BundleName}' (embedded resource first, then the file " +
                $"next to the DLL)");
        }

        Assembly asm = typeof(Plugin).Assembly;
        foreach (string res in asm.GetManifestResourceNames())
        {
            if (res != BundleName && !res.EndsWith("." + BundleName))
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
                            ModLog.Verbose($"Plugin.LoadBundle: returns {loadBundle} (line 192)");
                        }

                        return loadBundle;
                    }
                }
            }
        }

        string path = Path.Combine(Path.GetDirectoryName(asm.Location)!, BundleName);
        {
            AssetBundle loadBundleResult = File.Exists(path) ? AssetBundle.LoadFromFile(path) : null;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Plugin.LoadBundle: returns {loadBundleResult} (line 206)");
            }

            return loadBundleResult;
        }
    }

    private void WatchConfigFile()
    {
        try
        {
            string path = Config.ConfigFilePath;
            _cfgWatcher = new FileSystemWatcher(Path.GetDirectoryName(path), Path.GetFileName(path))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size
            };
            _cfgWatcher.Changed += (s, e) => _cfgFileChanged = true;
            _cfgWatcher.Created += (s, e) => _cfgFileChanged = true;
            _cfgWatcher.Renamed +=
                (s, e) => _cfgFileChanged = true; // some editors save to a temp file and rename it over the config
            _cfgWatcher.EnableRaisingEvents = true;
        }
        catch (Exception e)
        {
            ModLog.Warn("Config file watcher not started (edits to the .cfg need a restart): " + e.Message);
        }
    }

    private void TickConfigReload()
    {
        if (_cfgFileChanged)
        {
            _cfgFileChanged = false;
            _cfgReloadAt = Time.realtimeSinceStartup + Number0p5;
            _cfgRetries = 0;
        }

        if (_cfgReloadAt <= 0f || Time.realtimeSinceStartup < _cfgReloadAt)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Plugin.TickConfigReload:117", Number2,
                    $"Plugin.TickConfigReload: returns (line 248) - when _cfgReloadAt <= 0f || " +
                    $"Time.realtimeSinceStartup < _cfgReloadAt: _cfgReloadAt={_cfgReloadAt}, " +
                    $"Time.realtimeSinceStartup={Time.realtimeSinceStartup}");
            }

            return;
        }

        _cfgReloadAt = 0f;
        try
        {
            if (!File.Exists(Config.ConfigFilePath))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Plugin.TickConfigReload:121", Number2,
                        $"Plugin.TickConfigReload: returns (line 264) - when !File.Exists(Config.ConfigFilePath): " +
                        $"Config.ConfigFilePath={Config.ConfigFilePath}");
                }

                return;
            }

            // raises SettingChanged for every entry whose value differs (HoseStyle / HoseOpacity ->
            // MaterialFixer.RequestRefresh)
            Config.Reload();
            ModLog.Info($"Config file changed on disk - reloaded (retries so far {_cfgRetries}).");
        }
        catch (Exception e)
        {
            if (++_cfgRetries <= Number3)
            {
                _cfgReloadAt = Time.realtimeSinceStartup + 1f; // file still locked by the editor: try again
            }
            else
            {
                ModLog.Warn("Config reload failed: " + e.Message);
            }
        }
    }

    internal void RunCoroutine(IEnumerator routine)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Plugin.RunCoroutine(routine={routine})");
        }

        StartCoroutine(routine);
    }
}
