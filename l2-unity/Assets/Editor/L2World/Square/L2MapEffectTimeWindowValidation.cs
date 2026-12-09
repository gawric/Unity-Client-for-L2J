#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Batch validation of authored emitter windows through the existing WorldClock.</summary>
public static class L2MapEffectTimeWindowValidation
{
    [MenuItem("Tools/L2 World/Effects/Validate 22_22 WeatherRangeTime 24H")]
    public static void Validate22_22()
    {
        Validate("22_22", true);
    }

    /// <summary>CLI: -executeMethod L2MapEffectTimeWindowValidation.RunFromArgs -l2Map 22_22</summary>
    public static void RunFromArgs()
    {
        string map = "22_22";
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "-l2Map")
                map = args[i + 1];
        }

        try
        {
            Validate(map, false);
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    static void Validate(string map, bool interactive)
    {
        string scenePath = "Assets/Resources/Scenes/" + map + ".unity";
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        WorldClock clock = UnityEngine.Object.FindFirstObjectByType<WorldClock>(FindObjectsInactive.Include);
        if (clock == null)
            clock = new GameObject("L2WeatherValidationClock").AddComponent<WorldClock>();

        L2MapEffectTimeWindow[] windows = UnityEngine.Object.FindObjectsByType<L2MapEffectTimeWindow>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (windows.Length == 0)
            throw new InvalidOperationException(map + " has no generated L2MapEffectTimeWindow components");

        var fires = new List<L2MapEffectTimeWindow>();
        foreach (L2MapEffectTimeWindow window in windows)
        {
            if (IsFire(window))
                fires.Add(window);
        }
        if (fires.Count == 0)
            throw new InvalidOperationException(map + " has no timed fire emitters");
        int deFireEmitterParts = 0;
        foreach (L2MapEffectTimeWindow fire in fires)
        {
            if (IsAdvancedDeFire(fire))
                deFireEmitterParts++;
        }
        if (map == "22_22" && deFireEmitterParts != 11)
            throw new InvalidOperationException(map + " expected 11 advanced DeFire emitter replacements, actual="
                + deFireEmitterParts);

        bool[] everOn = new bool[windows.Length];
        bool[] everOff = new bool[windows.Length];
        const int steps = 2400;
        for (int step = 0; step <= steps; step++)
        {
            float hour = step * (24f / steps);
            clock.SetWorldHours(hour);
            float actualHour = clock.WorldHours;
            for (int i = 0; i < windows.Length; i++)
            {
                windows[i].Apply(actualHour);
                if (windows[i].CurrentRatio > 0f)
                    everOn[i] = true;
                else
                    everOff[i] = true;
            }
        }

        int missingStates = 0;
        for (int i = 0; i < windows.Length; i++)
        {
            if (!everOn[i] || !everOff[i])
                missingStates++;
        }
        if (missingStates != 0)
            throw new InvalidOperationException("Timed emitters without both on/off states: " + missingStates);

        int at17 = ApplyAndCountFires(clock, fires, 17f);
        int at22 = ApplyAndCountFires(clock, fires, 22f);
        int at23 = ApplyAndCountFires(clock, fires, 23f);
        if (at17 != 0 || at22 != 0 || at23 != fires.Count)
        {
            throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                "Unexpected fire states: 17h={0}, 22h={1}, 23h={2}/{3}",
                at17, at22, at23, fires.Count));
        }

        ApplyAndCountFires(clock, fires, 22.002f);
        float fade = fires[0].CurrentRatio;
        if (Mathf.Abs(fade - 0.5f) > 0.001f)
            throw new InvalidOperationException("Expected 0.5 fade at 22.002h, actual=" + fade);

        Debug.Log(string.Format(CultureInfo.InvariantCulture,
            "L2_WEATHER_CHECK map={0} hour=17 fireVisible={1}/{2}", map, at17, fires.Count));
        Debug.Log(string.Format(CultureInfo.InvariantCulture,
            "L2_WEATHER_CHECK map={0} hour=22 fireVisible={1}/{2} strictBoundary=true", map, at22, fires.Count));
        Debug.Log(string.Format(CultureInfo.InvariantCulture,
            "L2_WEATHER_CHECK map={0} hour=23 fireVisible={1}/{2}", map, at23, fires.Count));
        Debug.Log(string.Format(CultureInfo.InvariantCulture,
            "L2_WEATHER_24H map={0} timed={1} fireTimed={2} samples={3} bothOnOff={4} fadeAt22.002={5:F3} deFireEmitterParts={6} failures=0",
            map, windows.Length, fires.Count, steps + 1, windows.Length, fade, deFireEmitterParts));

        if (interactive)
            EditorUtility.DisplayDialog("L2 WeatherRangeTime",
                "24H passed. Fires: 17:00 off, 22:00 boundary off, 23:00 on.", "OK");
    }

    static int ApplyAndCountFires(WorldClock clock, List<L2MapEffectTimeWindow> fires, float hour)
    {
        clock.SetWorldHours(hour);
        int visible = 0;
        foreach (L2MapEffectTimeWindow fire in fires)
        {
            fire.Apply(clock.WorldHours);
            bool isVisible = fire.CurrentRatio > 0f;
            if (isVisible)
                visible++;
            if (IsAdvancedDeFire(fire))
            {
                foreach (Renderer renderer in fire.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.enabled != isVisible)
                        throw new InvalidOperationException(fire.name + " renderer state does not match WeatherRangeTime");
                }
            }
        }
        return visible;
    }

    static bool IsAdvancedDeFire(L2MapEffectTimeWindow window)
    {
        foreach (Renderer renderer in window.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material != null && material.shader != null && material.shader.name == "L2/Maps/DeFire")
                    return true;
            }
        }
        return false;
    }

    static bool IsFire(L2MapEffectTimeWindow window)
    {
        Renderer[] renderers = window.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null)
                continue;
            Material[] materials = renderer.sharedMaterials;
            foreach (Material material in materials)
            {
                if (material == null)
                    continue;
                Texture texture = material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
                string name = texture != null ? texture.name : material.name;
                if (name.IndexOf("fire", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("flame", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
        }
        return false;
    }
}
#endif
