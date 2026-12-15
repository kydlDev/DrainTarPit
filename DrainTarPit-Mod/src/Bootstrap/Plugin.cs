// Plugin.cs - Plugin

using System;
using System.Collections;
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
[BepInDependency("com.kydldev.KydlCore", "1.3.0")]
// Network check: ModSync.cs (KydlCore 1.2.0 KyNetwork, EveryoneMustHave - MIGRATION_PLAN part 0).
public sealed class Plugin : BaseUnityPlugin, IDisposable
{
    private const double Number2 = 2d;

    internal const string ModGuid = "com.kydldev.DrainTarPit";
    internal const string ModName = "DrainTarPit";
    private const string KydlToolsGuid = "com.kydldev.KydlTools";
    internal const string ModVersion = "2.0.3";
    internal const string BundleName = "draintarpit";

    internal static Plugin Instance { get; private set; }
    internal static AssetBundle Bundle { get; private set; }
    // config hot reload: see ConfigFileWatcher
    private ConfigFileWatcher _cfgWatcher;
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
        // 1.3.0: section names, setting names, descriptions and drop-down values go into the translation table, so the
        // F6 page shows them in the player's language (the .cfg file stays English)
        KyConfigText.Register(Config);
        _cfgWatcher = new ConfigFileWatcher(Config);
        _cfgWatcher.Watch();
        Loc.Register(DtpText.WithKeys()); // English only (the tilt help names the configured keys)

        Bundle = BundleLoader.Load();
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
                $"Plugin.Update: mod on={ModSettings.On}");
        }

        _cfgWatcher.Tick();
        PieceUnlock.Tick(); // pipes learned once tar was collected, the pump once iron was (the game's popup)
        // applies a changed [Visuals] HoseStyle / HoseOpacity (to hoses built from now on) on the main thread
        MaterialFixer.Tick();
    }

    private void OnDestroy()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Plugin.OnDestroy: disposing, installer present={_installer != null}");
        }

        Dispose();
    }

    /// Stops the config watcher and takes the KY hub tabs and the patches away again.
    public void Dispose()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"Plugin.Dispose: watcher={_cfgWatcher != null}, installer={_installer != null}, " +
                $"harmony={_harmony != null}");
        }

        if (_cfgWatcher != null)
        {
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
            _harmony = null;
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
