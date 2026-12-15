// ConfigFileWatcher.cs - / Config file hot reload

using System;
using System.IO;
using BepInEx.Configuration;
using DrainTarPit.Core;
using KydlCore.Common;
using UnityEngine;

namespace DrainTarPit.Bootstrap;

/// BepInEx does not watch the .cfg file: editing it on disk changed nothing until the next start (only the in-game
/// config manager raises SettingChanged). The watcher notices the save, the reload itself runs on the main thread a
/// moment later (editors save in several writes). Split out of Plugin.
internal sealed class ConfigFileWatcher : IDisposable
{
    private const int Number3 = 3;
    private const double Number2 = 2d;
    private const float Number0p5 = 0.5f;

    private readonly ConfigFile _config;
    private volatile bool _cfgFileChanged;
    private float _cfgReloadAt;
    private int _cfgRetries;
    private FileSystemWatcher _cfgWatcher;

    internal ConfigFileWatcher(ConfigFile config)
    {
        _config = config;
        ModLog.Verbose($"ConfigFileWatcher: watching {config.ConfigFilePath}");
    }

    /// Stops the watcher.
    public void Dispose()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ConfigFileWatcher.Dispose: watcher present={_cfgWatcher != null}");
        }

        if (_cfgWatcher != null)
        {
            _cfgWatcher.EnableRaisingEvents = false;
            _cfgWatcher.Dispose();
            _cfgWatcher = null;
        }
    }

    /// Starts watching the config file. Expected outcome: a save of the .cfg sets the reload flag (or a warning says
    /// edits need a restart).
    internal void Watch()
    {
        try
        {
            string path = _config.ConfigFilePath;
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

    /// Main-thread step: reloads the config a moment after a save (retries while the editor still holds the file).
    internal void Tick()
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
                ModLog.Every("ConfigFileWatcher.Tick:117", Number2,
                    $"ConfigFileWatcher.Tick: returns (line 248) - when _cfgReloadAt <= 0f || " +
                    $"Time.realtimeSinceStartup < _cfgReloadAt: _cfgReloadAt={_cfgReloadAt}, " +
                    $"Time.realtimeSinceStartup={Time.realtimeSinceStartup}");
            }

            return;
        }

        _cfgReloadAt = 0f;
        try
        {
            if (!File.Exists(_config.ConfigFilePath))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("ConfigFileWatcher.Tick:121", Number2,
                        $"ConfigFileWatcher.Tick: returns (line 264) - when !File.Exists(_config.ConfigFilePath): " +
                        $"_config.ConfigFilePath={_config.ConfigFilePath}");
                }

                return;
            }

            // raises SettingChanged for every entry whose value differs (HoseStyle / HoseOpacity ->
            // MaterialFixer.RequestRefresh)
            _config.Reload();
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
}
