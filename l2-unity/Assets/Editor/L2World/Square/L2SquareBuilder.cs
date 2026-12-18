#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds one map square from the JSON L2Unpacker wrote.
/// A new kind is a new part class plus one line in Dispatch.
/// build.json next to square.json names the scene objects and which roots to keep.
/// </summary>
public static class L2SquareBuilder {
    const float DefaultUu = 52.5f;

    [MenuItem("Tools/L2 World/Build square 20_18")]
    public static void Build20_18() {
        RunBuild("20_18");
    }

    [MenuItem("L2/Maps/Build Lobby01 Character Select")]
    public static void BuildLobby01CharacterSelect() {
        RunBuild("Lobby01");
    }

    /// <summary>Batch entry point: -executeMethod L2SquareBuilder.BuildFromArgs -l2Map Lobby01.</summary>
    public static void BuildFromArgs() {
        string[] args = Environment.GetCommandLineArgs();
        string id = null;
        for (int i = 0; i + 1 < args.Length; i++) {
            if (args[i] == "-l2Map") {
                id = args[i + 1];
                break;
            }
        }
        if (string.IsNullOrEmpty(id)) {
            throw new ArgumentException("Missing -l2Map <id>; example: -l2Map Lobby01");
        }
        if (id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || id.Contains("/") || id.Contains("\\")) {
            throw new ArgumentException("Invalid -l2Map id: " + id);
        }
        RunBuild(id);
    }

    static void RunBuild(string id) {
        try {
            Build(id);
            if (Application.isBatchMode) {
                EditorApplication.Exit(0);
            }
        } catch (Exception exception) {
            Debug.LogError(exception);
            if (Application.isBatchMode) {
                EditorApplication.Exit(1);
            } else {
                throw;
            }
        }
    }

    public static void Build(string id) {
        string dir = "Assets/Resources/Data/Maps/" + id;
        SquareManifest manifest = Read<SquareManifest>(dir + "/square.json");
        if (manifest.parts == null || manifest.parts.Count == 0) {
            throw new InvalidOperationException(dir + "/square.json has no parts");
        }
        BuildFile build = File.Exists(Abs(dir + "/build.json"))
                ? Read<BuildFile>(dir + "/build.json")
                : new BuildFile();
        float uu = manifest.uuPerMeter > 0f ? manifest.uuPerMeter : DefaultUu;

        string scenePath = "Assets/Resources/Scenes/" + id + ".unity";
        Scene scene = EditorSceneManager.GetSceneByPath(scenePath);
        bool opened = false;
        if (!scene.isLoaded) {
            if (File.Exists(Abs(scenePath))) {
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            } else {
                // Batch starts with an unsaved untitled scene; Unity rejects additive NewScene in that state.
                // Interactive builds stay additive so they never replace the user's open scenes.
                NewSceneMode mode = Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive;
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
                Directory.CreateDirectory(Path.GetDirectoryName(Abs(scenePath)));
                if (!EditorSceneManager.SaveScene(scene, scenePath)) {
                    throw new InvalidOperationException("Could not save new square scene: " + scenePath);
                }
            }
            opened = true;
        }

        Keep(scene, build.preserve);
        var ctx = new L2SquareContext(id, dir, uu, scene);
        L2SquareLocalSky.Prepare(ctx);
        foreach (PartFile part in manifest.parts) {
            if (part == null || string.IsNullOrEmpty(part.kind) || string.IsNullOrEmpty(part.file)) {
                continue;
            }
            PartSettings settings = Find(build, part.kind);
            string dataFile = dir + "/" + part.file;
            if (!File.Exists(Abs(dataFile))) {
                throw new FileNotFoundException("Square part is missing", dataFile);
            }
            Dispatch(ctx, part, dataFile, settings);
        }
        if (ctx.RequiresSunMasks && !ctx.SunMasksApplied) {
            throw new InvalidOperationException(
                    dir + " contains sun-affected trees but has no staticMeshSunMasks part");
        }
        L2SquareMesh.ApplyTerrain(ctx);
        L2SquareLocalSky.Finish(ctx);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) {
            throw new InvalidOperationException("Could not save built square scene: " + scenePath);
        }
        EnsureSceneInBuildSettings(scenePath);
        AssetDatabase.SaveAssets();
        if (opened && !Application.isBatchMode) {
            EditorSceneManager.CloseScene(scene, true);
        }
        Debug.Log("Square " + id + " built");
    }

    static void EnsureSceneInBuildSettings(string scenePath) {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        bool changed = false;
        int existing = scenes.FindIndex(scene =>
                string.Equals(scene.path, scenePath, StringComparison.OrdinalIgnoreCase));
        if (existing >= 0) {
            if (!scenes[existing].enabled) {
                scenes[existing].enabled = true;
                changed = true;
            }
        } else {
            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            changed = true;
        }
        if (changed) {
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("Square scene enabled in Build Settings: " + scenePath);
        }
    }

    static void Dispatch(L2SquareContext ctx, PartFile part, string dataFile, PartSettings settings) {
        switch (part.kind) {
            case "bspWalls":
                L2SquareMesh.PlaceTriangles(ctx, dataFile, settings, "CastleBsp", "StaticMesh", true);
                break;
            case "floors":
                L2SquareMesh.PlaceTriangles(ctx, dataFile, settings, "CastleFloors", "Terrain", true);
                break;
            case "zoneEnvironments":
                L2SquareZones.Place(ctx, dataFile);
                break;
            case "staticMeshes":
                L2SquareActors.Place(ctx, dataFile, settings);
                break;
            case "staticMeshSunMasks":
                L2SquareSunMasks.Apply(ctx, dataFile, part.vertices);
                ctx.SunMasksApplied = true;
                break;
            case "terrain":
                L2SquareTerrain.Apply(ctx, dataFile);
                break;
            case "terrainLayers":
                L2SquareTerrainLayers.Apply(ctx, dataFile);
                break;
            case "terrainShadows":
                L2SquareTerrainShadows.Apply(ctx, dataFile);
                break;
            case "lights":
                L2SquareLights.Place(ctx, dataFile);
                break;
            case "effects":
                L2SquareEffects.Place(ctx, dataFile);
                break;
            case "lobbyScenes":
                L2SquareLobby.Place(ctx, dataFile);
                break;
            default:
                Debug.LogWarning("Square part is not built yet: " + part.kind + " (" + dataFile + ")");
                break;
        }
    }

    static void Keep(Scene scene, List<string> preserve) {
        var keep = new HashSet<string>();
        if (preserve != null) {
            foreach (string name in preserve) {
                keep.Add(name);
            }
        }
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++) {
            if (!keep.Contains(roots[i].name)) {
                UnityEngine.Object.DestroyImmediate(roots[i]);
            }
        }
    }

    static PartSettings Find(BuildFile build, string kind) {
        if (build.parts == null) {
            return new PartSettings();
        }
        foreach (PartSettings settings in build.parts) {
            if (settings != null && settings.kind == kind) {
                return settings;
            }
        }
        return new PartSettings();
    }

    public static T Read<T>(string assetPath) where T : class {
        return JsonUtility.FromJson<T>(File.ReadAllText(Abs(assetPath)));
    }

    public static string Abs(string assetPath) {
        return Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length));
    }
}

public sealed class L2SquareContext {
    public readonly string Id;
    public readonly string Dir;
    public readonly float Uu;
    public readonly Scene Scene;
    public bool RequiresSunMasks;
    public bool SunMasksApplied;
    public readonly HashSet<int> SkyNodes = new HashSet<int>();
    public L2ZoneEnvironment.ZoneRow SkyZone;
    public int SkyTriangleCount;
    public readonly List<L2SquareDeFireActor> DeFireActors = new List<L2SquareDeFireActor>();

    public L2SquareContext(string id, string dir, float uu, Scene scene) {
        Id = id;
        Dir = dir;
        Uu = uu;
        Scene = scene;
    }
}

[Serializable]
public class SquareManifest {
    public int format;
    public string id;
    public float uuPerMeter;
    public List<PartFile> parts;
}

[Serializable]
public class PartFile {
    public string kind;
    public string file;
    public string vertices;
}

[Serializable]
public class BuildFile {
    public List<string> preserve;
    public List<PartSettings> parts;
}

[Serializable]
public class PartSettings {
    public string kind;
    public string objectName;
    public string layer;
    public string texturePackage;
    public string materialDir;
    public bool twoSided;
    public int selfAmbientByte;
    public List<string> packages;
    public float[] min;
    public float[] max;
}
#endif
