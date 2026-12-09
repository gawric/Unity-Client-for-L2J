#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Places the original UNR light actors without applying their light twice.</summary>
public static class L2SquareLights {
    [Serializable]
    class LightFile {
        public int format;
        public List<LightRow> lights;
    }

    [Serializable]
    class LightRow {
        public int @ref;
        public string name;
        public float[] location;
        public int[] rotation;
        public float[] direction;
        public float radius;
        public float authoredRadius;
        public float brightness;
        public int hue;
        public int saturation;
        public int effect;
        public int type;
        public int lightType;
        public int cone;
        public float[] color;
        public bool corona;
        public string coronaSkin;
        public float[] coronaColor;
        public float drawScale = 1f;
        public float[] drawScale3D;
        public float minCoronaSize;
        public float maxCoronaSize = 1000f;
        public float coronaRotation;
        public float coronaRotationOffset;
        public float scaleGlow = 1f;
        public bool useOwnFinalBlend;
    }

    public static void Place(L2SquareContext ctx, string dataFile) {
        LightFile file = L2SquareBuilder.Read<LightFile>(dataFile);
        if (file.lights == null) {
            throw new InvalidOperationException(dataFile + " has no lights");
        }

        var root = new GameObject("UNR Lights");
        SceneManager.MoveGameObjectToScene(root, ctx.Scene);
        var coronaMaterials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        Dictionary<int, List<L2SquareDeFireActor>> deFireAssignments = AssignDeFireActors(ctx, file.lights);
        Mesh coronaQuad = null;
        int enabled = 0;
        int coronas = 0;
        int deFireActors = 0;
        foreach (LightRow row in file.lights) {
            if (row == null || row.location == null || row.location.Length < 3) {
                continue;
            }

            var instance = new GameObject(string.IsNullOrEmpty(row.name) ? "Light" + row.@ref : row.name);
            instance.transform.SetParent(root.transform, false);
            instance.transform.localPosition = new Vector3(
                    row.location[1], row.location[2], row.location[0]) / ctx.Uu;
            instance.transform.localRotation = Rotation(row.rotation);

            Light light = instance.AddComponent<Light>();
            light.type = row.effect == 19 ? LightType.Directional
                    : row.effect == 12 || row.effect == 8 ? LightType.Spot : LightType.Point;
            light.range = row.radius / ctx.Uu;
            light.color = Plane(row.color);
            // LightPlane already includes LightBrightness. Do not multiply it again.
            light.intensity = 1f;
            if (light.type == LightType.Spot) {
                float cosine = Mathf.Clamp(1f - row.cone / 256f, -1f, 1f);
                light.spotAngle = 2f * Mathf.Acos(cosine) * Mathf.Rad2Deg;
                Vector3 direction = UnityDirection(row.direction);
                if (direction.sqrMagnitude > 1e-8f) {
                    instance.transform.localRotation = Quaternion.LookRotation(direction);
                }
            }
            light.enabled = false;

            L2MapLightSource source = instance.AddComponent<L2MapLightSource>();
            source.sourceRef = row.@ref;
            source.sourceName = row.name;
            source.unrealLocation = row.location;
            source.unrealRotation = row.rotation;
            source.unrealDirection = row.direction;
            source.authoredRadius = row.authoredRadius;
            source.sampledRadius = row.radius;
            source.brightness = row.brightness;
            source.hue = row.hue;
            source.saturation = row.saturation;
            source.effect = row.effect;
            source.sampleType = row.type;
            source.lightType = row.lightType;
            source.cone = row.cone;
            source.lightPlane = Plane(row.color);
            if (light.enabled) {
                enabled++;
            }

            if (row.corona && !string.IsNullOrEmpty(row.coronaSkin)) {
                Material material = CoronaMaterial(ctx, row.coronaSkin, coronaMaterials);
                if (coronaQuad == null) {
                    coronaQuad = CoronaQuad(ctx);
                }
                AddCorona(instance, row, material, coronaQuad, ctx.Uu);
                coronas++;
                if (deFireAssignments.TryGetValue(row.@ref, out List<L2SquareDeFireActor> fires)) {
                    AttachDeFireActors(instance, fires);
                    deFireActors += fires.Count;
                }
            }
        }

        Debug.Log("UNR Lights lights=" + root.transform.childCount + " enabled=" + enabled
                + " coronas=" + coronas + " dynamicContribution=0"
                + " deFireLights=" + deFireAssignments.Count + " deFireActors=" + deFireActors);
    }

    // UNR stores Light and Default_Flame01 as independent actors. Associate only
    // nearby authored flames; distant standalone flames remain under StaticMeshes.
    static Dictionary<int, List<L2SquareDeFireActor>> AssignDeFireActors(
            L2SquareContext ctx, List<LightRow> lights) {
        const float maxDistance = 256f;
        var result = new Dictionary<int, List<L2SquareDeFireActor>>();
        foreach (L2SquareDeFireActor flame in ctx.DeFireActors) {
            if (flame == null || flame.Instance == null
                    || flame.UnrealLocation == null || flame.UnrealLocation.Length < 3) {
                continue;
            }
            LightRow nearest = null;
            float nearestDistanceSq = maxDistance * maxDistance;
            foreach (LightRow light in lights) {
                if (!IsDeFireCorona(light)) {
                    continue;
                }
                float dx = flame.UnrealLocation[0] - light.location[0];
                float dy = flame.UnrealLocation[1] - light.location[1];
                float dz = flame.UnrealLocation[2] - light.location[2];
                float distanceSq = dx * dx + dy * dy + dz * dz;
                if (distanceSq < nearestDistanceSq) {
                    nearestDistanceSq = distanceSq;
                    nearest = light;
                }
            }
            if (nearest == null) {
                continue;
            }
            if (!result.TryGetValue(nearest.@ref, out List<L2SquareDeFireActor> assigned)) {
                assigned = new List<L2SquareDeFireActor>();
                result.Add(nearest.@ref, assigned);
            }
            assigned.Add(flame);
        }
        return result;
    }

    static bool IsDeFireCorona(LightRow row) {
        // Exception for torch coronas only: LIGHT_GLOW01 belongs to the authored
        // Default_Flame01/de_fire_glow assembly, so its nearby DeFire must be kept
        // beside the Corona. Other CoronaSkin values are not fire: never add DeFire.
        return row != null && row.corona && string.Equals(row.coronaSkin,
                "FX_E_T.LightGlowSet.LIGHT_GLOW01", StringComparison.OrdinalIgnoreCase);
    }

    static void AttachDeFireActors(GameObject light, List<L2SquareDeFireActor> fires) {
        // Keep flames beside Corona, not below it: L2MapCorona changes its own
        // rotation and scale every frame to face the camera.
        var container = new GameObject("DeFire");
        SceneManager.MoveGameObjectToScene(container, light.scene);
        container.transform.SetParent(light.transform, false);
        foreach (L2SquareDeFireActor fire in fires) {
            fire.Instance.transform.SetParent(container.transform, true);
            fire.Instance.name = "DeFire_" + fire.ActorName;
        }
    }

    static void AddCorona(GameObject parent, LightRow row, Material material, Mesh mesh, float uu) {
        var instance = new GameObject("Corona");
        SceneManager.MoveGameObjectToScene(instance, parent.scene);
        instance.transform.SetParent(parent.transform, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;

        MeshFilter filter = instance.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = instance.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

        L2MapCorona corona = instance.AddComponent<L2MapCorona>();
        corona.uuPerMeter = uu;
        corona.drawScale = row.drawScale;
        float[] scale = row.drawScale3D;
        corona.drawScale3D = scale != null && scale.Length >= 3
                ? new Vector3(scale[0], scale[1], scale[2]) : Vector3.one;
        corona.minCoronaSize = row.minCoronaSize;
        corona.maxCoronaSize = row.maxCoronaSize;
        corona.coronaRotation = row.coronaRotation;
        corona.coronaRotationOffset = row.coronaRotationOffset;
        corona.scaleGlow = row.scaleGlow;
        corona.authoredRadius = row.authoredRadius;
        corona.sampledRadius = row.radius;
        corona.baseColor = Plane(row.coronaColor);
        corona.occlusionMask = L2MapCorona.DefaultOcclusionMask;
    }

    static Material CoronaMaterial(
            L2SquareContext ctx, string skin, Dictionary<string, Material> cache) {
        if (cache.TryGetValue(skin, out Material existing)) {
            return existing;
        }
        int packageSeparator = skin.IndexOf('.');
        int textureSeparator = skin.LastIndexOf('.');
        // CoronaSkin may use either Package.Texture or Package.Group.Texture.
        if (packageSeparator <= 0 || textureSeparator <= 0
                || textureSeparator == skin.Length - 1) {
            throw new InvalidOperationException("Invalid corona skin reference: " + skin);
        }
        string texturePath = "Assets/Resources/Data/Textures/"
                + skin.Substring(0, packageSeparator) + "/"
                + skin.Substring(textureSeparator + 1) + ".png";
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (texture == null) {
            throw new FileNotFoundException("Corona texture is not imported", texturePath);
        }
        Shader shader = Shader.Find("L2/World/Corona");
        if (shader == null) {
            throw new InvalidOperationException("Shader not found: L2/World/Corona");
        }

        string directory = ctx.Dir + "/Materials/Coronas";
        EnsureFolder(directory);
        string name = skin.Replace('.', '_');
        string path = directory + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.shaderKeywords = Array.Empty<string>();
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Brightness", 1f);
        material.renderQueue = (int)RenderQueue.Transparent;
        material.enableInstancing = false;
        EditorUtility.SetDirty(material);
        cache.Add(skin, material);
        return material;
    }

    static Mesh CoronaQuad(L2SquareContext ctx) {
        EnsureFolder(ctx.Dir + "/Meshes");
        string path = ctx.Dir + "/Meshes/CoronaQuad.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) {
            mesh = new Mesh { name = "CoronaQuad" };
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        mesh.vertices = new[] {
            new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f),
            new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f)
        };
        mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
        mesh.normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static void EnsureFolder(string assetDirectory) {
        string[] parts = assetDirectory.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++) {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }

    static Vector3 UnityDirection(float[] value) {
        return value == null || value.Length < 3
                ? Vector3.zero : new Vector3(value[1], value[2], value[0]);
    }

    static Color Plane(float[] value) {
        return value == null || value.Length < 4
                ? Color.white : new Color(value[0], value[1], value[2], value[3]);
    }

    static Quaternion Rotation(int[] value) {
        int pitch = value != null && value.Length > 0 ? value[0] & 65535 : 0;
        int yaw = value != null && value.Length > 1 ? value[1] & 65535 : 0;
        int roll = value != null && value.Length > 2 ? value[2] & 65535 : 0;
        return Quaternion.Euler(-360f * pitch / 65536f,
                360f * yaw / 65536f, -360f * roll / 65536f);
    }
}
#endif
