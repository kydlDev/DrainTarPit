// KyViewerRig.Lights.cs - The two studio lights of the shared 3D viewer, on only while its camera renders

using UnityEngine;
using UnityEngine.Rendering;

namespace KydlCore.Ui;

/// <summary>The two studio lights of the shared 3D viewer, on only while its camera renders.</summary>
internal sealed partial class KyViewerRig
{
    private void AddLight(Transform parent, string name, Vector3 euler, float intensity)
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.AddLight(parent={parent}, name={name}, euler={euler}, intensity={intensity})");
        }

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localRotation = Quaternion.Euler(euler);
        Light light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.color = new Color(1f, 0.96f, 0.9f);
        light.shadows = LightShadows.None;
        light.cullingMask = 1 << _layer; // lights the model only, never the world
        light.renderMode = LightRenderMode.ForcePixel;
        // D-077 F-1 / F-2: a light that stays on can light the WORLD (the game's main camera does not honour the mask);
        // RenderLit switches it on for one render only
        light.enabled = false;
        _lights.Add(light);
    }

    // The scene's ambient light and fog belong to the world (night = dark, mist = grey): for this one render they are
    // set to a fixed studio look and put back right after, so the model looks the same at any time of day.
    private int SwitchLightsOff()
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose("KyViewerRig.SwitchLightsOff()");
        }

        int stillOn = 0;
        for (int i = 0; i < _lights.Count; i++)
        {
            if (_lights[i] == null)
            {
                continue;
            }

            _lights[i].enabled = false;
            if (_lights[i].enabled)
            {
                stillOn++;
            }
        }

        int switchLightsOff = stillOn;
        if (UiLog.IsOn())
        {
            UiLog.Verbose($"KyViewerRig.SwitchLightsOff: returns {switchLightsOff}");
        }

        return switchLightsOff;
    }

    private void RenderLit()
    {
        if (UiLog.IsOn())
        {
            UiLog.Verbose("KyViewerRig.RenderLit()");
        }

        AmbientMode mode = RenderSettings.ambientMode;
        Color ambient = RenderSettings.ambientLight;
        float intensity = RenderSettings.ambientIntensity;
        bool fog = RenderSettings.fog;
        try
        {
            // intensities read every render: KyViewerSettings can change while the view is open (Tunables in game)
            if (_lights.Count > 0 && _lights[0] != null)
            {
                _lights[0].intensity = _settings.KeyLight;
            }

            if (_lights.Count > 1 && _lights[1] != null)
            {
                _lights[1].intensity = _settings.FillLight;
            }

            for (int i = 0; i < _lights.Count; i++)
            {
                if (_lights[i] != null)
                {
                    _lights[i].enabled = true;
                }
            }

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight =
                new Color(_settings.Ambient, _settings.Ambient * Ambient0_95,
                    _settings.Ambient * AmbientBlue); // slightly warm grey
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;
            _camera.Render();
        }
        finally
        {
            int stillOn = SwitchLightsOff();
            float now = Time.realtimeSinceStartup;
            if (now - _lastLightLog >= _lastLightLog2)
            {
                _lastLightLog = now;
                Log("KyViewerRig: lights " + _lights.Count + " switched on for this render only, " + stillOn +
                    " still on after it (expect 0); ambient put back to " + mode + " / " + ambient + " x" + intensity +
                    ", fog " + fog);
            }

            RenderSettings.ambientMode = mode;
            RenderSettings.ambientLight = ambient;
            RenderSettings.ambientIntensity = intensity;
            RenderSettings.fog = fog;
        }
    }
}
