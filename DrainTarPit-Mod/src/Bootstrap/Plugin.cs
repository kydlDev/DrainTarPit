using System.IO;
using System.Reflection;
using BepInEx;
using DrainTarPit.Bootstrap;
using DrainTarPit.Building;
using DrainTarPit.Debug;
using DrainTarPit.Effects;
using DrainTarPit.Visuals;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using DrainTarPit.Core;

namespace DrainTarPit;

[BepInPlugin(ModGuid, ModName, ModVersion)]
[BepInDependency(KydlCore.Bootstrap.Plugin.ModGuid, "1.2.0")]
// Network check: ModSync.cs (KydlCore 1.2.0 KyNetwork, EveryoneMustHave; no Jotunn - MIGRATION_PLAN part 0).
public class Plugin : BaseUnityPlugin
{
    public const string ModGuid = "com.kydldev.DrainTarPit";
    public const string ModName = "DrainTarPit";
    private const string KydlToolsGuid = "com.kydldev.KydlTools";
    public const string ModVersion = "2.0.2";
    public const string BundleName = "draintarpit";

    internal static Plugin Instance;
    Harmony _harmony;
    ModInstaller _installer;
    internal static AssetBundle Bundle;

    // user, 2026-11-16 (PROJECT_RULES 33): the console commands exist only while the developer's KydlTools is loaded.
    // Checked in Start (after every plugin has loaded), NOT with a BepInDependency: KydlTools soft-depends on this mod, so a dependency back is a "Cyclic Dependency" and BepInEx loads nothing.
    void Start()
    {
        if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(KydlToolsGuid)) { KyCommands.Add(new DtpCommands()); ModLog.Verbose($"Plugin: KydlTools is loaded - console commands registered ({BepInEx.Bootstrap.Chainloader.PluginInfos.Count} plugins loaded)"); }
        else { ModLog.Verbose($"Plugin: KydlTools is not loaded - no console commands ({BepInEx.Bootstrap.Chainloader.PluginInfos.Count} plugins loaded)"); }
    }

    void Awake()
    {
        Instance = this;
        ModLog.Init(Logger, ModName, () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value);                    // first line of the session: "{date&time} - NEW LOG SESSION STARTS HERE"
        ModLog.Info(ModName + " " + ModVersion + " loaded (dll built " + File.GetLastWriteTime(Assembly.GetExecutingAssembly().Location).ToString("yyyy-MM-dd HH:mm:ss") + ")");
        DrainTarPit.Core.RuleLog.Sink = ModLog.Verbose;   // the pure code logs through ModLog (PROJECT_RULES 8, KydlCore D-103)
        DrainTarPit.Core.RuleLog.DebugOn = () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value;
        ModSettings.Bind(Config);
        int adminShared = ModSync.ShareAdminOnly(Config);     // network check + server-decided settings (KydlCore KyNetwork)
        WatchConfigFile();
        Loc.Register(DtpText.WithKeys());          // English only (the tilt help names the configured keys)

        Bundle = LoadBundle();
        if (Bundle == null) { ModLog.Error("Could not load asset bundle '" + BundleName + "'."); return; }
        foreach (var n in Bundle.GetAllAssetNames()) ModLog.Verbose("bundle asset: " + n);

        PumpFx.Preload();                       // pump_up / oil_pumped sounds (no-op on a dedicated server)
        KyPrefabs.WhenVanillaAvailable(PieceRegistrar.RegisterAll);     // KydlCore 1.2.0: safe also when the vanilla prefabs were announced already
        _installer = new ModInstaller(Config);
        bool installed = _installer.Install();
        Config.SettingChanged += (s, e) => { if (_installer != null) _installer.Refresh(); };
        ModLog.Verbose("Plugin: ModInstaller " + (installed ? "installed" : "reported a problem"));

        _harmony = new Harmony(ModGuid);
        PatchInstaller.Apply(_harmony, Assembly.GetExecutingAssembly());
        ModLog.Info("WaterAndTarPools " + (PoolHooks.PoolsInstalled ? "is loaded (" + PoolHooks.PoolsMod + ")" : "is loaded after this mod or not installed (pools / water come with it)"));
    }

    // 1) embedded resource (read fully into memory: LoadFromStream needs the stream to stay open, which breaks
    //    once the stream is disposed -> "ManagedStream object must be readable"), 2) file next to the DLL
    static AssetBundle LoadBundle()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"Plugin.LoadBundle: looking for the bundle '{BundleName}' (embedded resource first, then the file next to the DLL)");
        var asm = Assembly.GetExecutingAssembly();
        foreach (var res in asm.GetManifestResourceNames())
        {
            if (res != BundleName && !res.EndsWith("." + BundleName)) continue;
            using (var stream = asm.GetManifestResourceStream(res))
            using (var ms = new MemoryStream())
            {
                if (stream != null) stream.CopyTo(ms);
                var b = AssetBundle.LoadFromMemory(ms.ToArray());
                if (b != null) { var returnedAt82 = b; if (RuleLog.IsOn()) ModLog.Verbose($"Plugin.LoadBundle: returns {returnedAt82} (line 82)"); return returnedAt82; }
            }
        }
        var path = Path.Combine(Path.GetDirectoryName(asm.Location)!, BundleName);
        { var returnedAt86 = File.Exists(path) ? AssetBundle.LoadFromFile(path) : null; if (RuleLog.IsOn()) ModLog.Verbose($"Plugin.LoadBundle: returns {returnedAt86} (line 86)"); return returnedAt86; }
    }

    // --- config hot reload ---------------------------------------------------------------------------------------------
    // BepInEx does not watch the .cfg file: editing it on disk changed nothing until the next start (only the in-game config manager raises
    // SettingChanged). The watcher notices the save, the reload itself runs on the main thread a moment later (editors save in several writes).
    FileSystemWatcher _cfgWatcher;
    volatile bool _cfgFileChanged;
    float _cfgReloadAt;
    int _cfgRetries;

    void WatchConfigFile()
    {
        try
        {
            var path = Config.ConfigFilePath;
            _cfgWatcher = new FileSystemWatcher(Path.GetDirectoryName(path), Path.GetFileName(path))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            };
            _cfgWatcher.Changed += (s, e) => _cfgFileChanged = true;
            _cfgWatcher.Created += (s, e) => _cfgFileChanged = true;
            _cfgWatcher.Renamed += (s, e) => _cfgFileChanged = true;     // some editors save to a temp file and rename it over the config
            _cfgWatcher.EnableRaisingEvents = true;
        }
        catch (System.Exception e) { ModLog.Warn("Config file watcher not started (edits to the .cfg need a restart): " + e.Message); }
    }

    void TickConfigReload()
    {
        if (_cfgFileChanged) { _cfgFileChanged = false; _cfgReloadAt = Time.realtimeSinceStartup + 0.5f; _cfgRetries = 0; }
        if (_cfgReloadAt <= 0f || Time.realtimeSinceStartup < _cfgReloadAt) { if (RuleLog.IsOn()) ModLog.Every("Plugin.TickConfigReload:117", 2d, $"Plugin.TickConfigReload: returns (line 117) - when _cfgReloadAt <= 0f || Time.realtimeSinceStartup < _cfgReloadAt: _cfgReloadAt={(_cfgReloadAt)}, Time.realtimeSinceStartup={(Time.realtimeSinceStartup)}"); return; }
        _cfgReloadAt = 0f;
        try
        {
            if (!File.Exists(Config.ConfigFilePath)) { if (RuleLog.IsOn()) ModLog.Every("Plugin.TickConfigReload:121", 2d, $"Plugin.TickConfigReload: returns (line 121) - when !File.Exists(Config.ConfigFilePath): Config.ConfigFilePath={(Config.ConfigFilePath)}"); return; }
            Config.Reload();                      // raises SettingChanged for every entry whose value differs (HoseStyle / HoseOpacity -> MaterialFixer.RequestRefresh)
            ModLog.Info($"Config file changed on disk - reloaded (retries so far {_cfgRetries}).");
        }
        catch (System.Exception e)
        {
            if (++_cfgRetries <= 3) _cfgReloadAt = Time.realtimeSinceStartup + 1f;     // file still locked by the editor: try again
            else ModLog.Warn("Config reload failed: " + e.Message);
        }
    }

    void OnDestroy()
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"Plugin.OnDestroy: watcher={(_cfgWatcher != null)}, installer={(_installer != null)}, harmony={(_harmony != null)}");
        if (_cfgWatcher != null) { _cfgWatcher.EnableRaisingEvents = false; _cfgWatcher.Dispose(); _cfgWatcher = null; }
        if (_installer != null) { _installer.Uninstall(); _installer = null; }
        if (_harmony != null) _harmony.UnpatchSelf();
    }

    void Update()
    {
        if (RuleLog.IsOn()) ModLog.Every("Plugin.Update", 2d, $"Plugin.Update: config reload due={(_cfgReloadAt > 0f)}, mod on={ModSettings.On}");
        TickConfigReload();
        PieceUnlock.Tick();                      // pipes learned once tar was collected, the pump once iron was (the game's popup)
        MaterialFixer.Tick();                    // applies a changed [Visuals] HoseStyle / HoseOpacity (to hoses built from now on) on the main thread
    }

    internal void RunCoroutine(System.Collections.IEnumerator routine) { StartCoroutine(routine); }
}
