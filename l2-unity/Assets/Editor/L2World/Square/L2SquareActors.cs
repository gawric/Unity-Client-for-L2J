#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public sealed class L2StaticTextureAnimation {
    public int SlotIndex;
    public string RootTextureReference;
    public List<string> Frames = new List<string>();
    public float MinFrameRate;
    public float MaxFrameRate;
    public int TotalFrameNum;
    public int PrimeCount;
    public bool OneTimeAnimLoop;
}

/// <summary>Authored flame actor awaiting association with a nearby Light corona.</summary>
public sealed class L2SquareDeFireActor {
    public int SourceRef;
    public string ActorName;
    public float[] UnrealLocation;
    public GameObject Instance;
}

/// <summary>
/// StaticMeshActors. Position is (ue.y, ue.z, ue.x) / uu.
/// Format 2 rebuilds High Elf runtime local colors from light records and masks.
/// </summary>
public static class L2SquareActors {
    [Serializable]
    class ActorFile {
        public int format;
        public List<ActorRow> actors;
        public List<L2StaticMeshLocalLighting.LightData> lights;
    }

    [Serializable]
    class ActorRow {
        public int @ref;
        public string name;
        public string group;
        public int[] zoneRenderStates;
        public string package;
        public string mesh;
        public string sourceMesh;
        public string assetMesh;
        // Optional FBX V orientation for synthetic actors without a USX vertex record.
        public float textureVSign;
        // Explicit in format-2 exports; old files use the compatible name fallback.
        public string renderKind;
        public float[] location;
        public int[] rotation;
        public float drawScale;
        public float[] scale3d;
        public L2MovableStaticMeshData movement;
        public L2LegacyMovableStaticMeshData legacyMovement;
        public bool sunAffect;
        public bool sunAffectSerialized;
        public int instanceRef;
        public bool instanceExactFit;
        public int ambientGlow;
        public int zoneRef;
        public int[] selfAmbientColor;
        public float lightIntensity = 1f;
        public float ambientIntensity = 1f;
        public int[] vertexColors;
        public L2StaticMeshLocalLighting.RecordData[] localLights;
    }

    [Serializable]
    class StaticMaterialFile {
        public int format;
        public StaticMaterialMesh[] meshes;
    }

    [Serializable]
    class StaticMaterialMesh {
        public string package;
        public string mesh;
        public StaticMaterialSlot[] slots;
        public L2StaticTextureAnimation[] textureAnimations;
        // FBX omits zero-face materials. Each compact FBX slot maps to this USX slot.
        public int[] fbxSourceSlots;
    }

    [Serializable]
    class StaticFadeColor {
        public string name;
        public int[] color1 = { 0, 0, 0, 0 };
        public int[] color2 = { 0, 0, 0, 0 };
        public float fadePeriod = 1f;
        public float fadePhase;
        public int colorFadeType;
    }

    [Serializable]
    class StaticTextureRotator {
        public string name;
        public int rotationType;
        public int pitch;
        public int yaw;
        public int roll;
        public float uOffset;
        public float vOffset;
    }

    [Serializable]
    class StaticTexturePanner {
        public string name;
        public float panRate;
        public int pitch;
        public int yaw;
        public int roll;
    }

    [Serializable]
    class StaticMaterialSlot {
        public string material;
        public string type;
        public string materialPackage;
        public string texturePackage;
        public string texture;
        // The direct Shader -> TexPanner -> Texture chain used by map water.
        public string renderKind;
        public float panU;
        public float panV;
        public float opacity = 1f;
        public bool twoSided;
        public bool zWrite = true;
        // Direct UE2 Texture surface flags. AlphaTexture without Masked is true
        // SrcAlpha/InvSrcAlpha blending, not an opaque quad and not alpha-cutout.
        public bool alphaClip;
        public float alphaCutoff = 0.5f;
        // UE2 Shader channels. With SelfIllumination and no mask the main pass
        // replaces Diffuse and is unlit; Specular + SpecularityMask is a second draw.
        public string selfIllumination;
        public string selfIlluminationPackage;
        public string selfIlluminationMask;
        public string selfIlluminationMaskPackage;
        public string opacityTexture;
        public string opacityTexturePackage;
        public string specular;
        public string specularPackage;
        public string specularityMask;
        public string specularityMaskPackage;
        public StaticFadeColor specularFade;
        public StaticTextureRotator diffuseRotator;
        public StaticTextureRotator opacityRotator;
        public StaticTextureRotator specularRotator;
        public StaticTextureRotator specularityMaskRotator;
        public StaticTexturePanner specularPanner;
        public StaticTexturePanner specularityMaskPanner;
        public string outputBlending;
        public bool unlit;
        public bool performLightingOnSpecularPass;
    }

    sealed class SpecularLayerRequest {
        public MeshRenderer renderer;
        public Mesh sourceMesh;
        public int compactSlot;
        public int sourceSlot;
        public string assetName;
        public Material material;
    }

    public static void Place(L2SquareContext ctx, string dataFile, PartSettings settings) {
        ActorFile file = L2SquareBuilder.Read<ActorFile>(dataFile);
        if (file.actors == null) {
            throw new InvalidOperationException(dataFile + " has no actors");
        }
        var lights = new Dictionary<int, L2StaticMeshLocalLighting.LightData>();
        if (file.lights != null) {
            foreach (L2StaticMeshLocalLighting.LightData light in file.lights) {
                if (light != null) {
                    lights[light.@ref] = light;
                }
            }
        }

        string objectName = L2SquareMesh.Name(settings.objectName, "StaticMeshes");
        string layerName = L2SquareMesh.Name(settings.layer, "StaticMesh");
        int layer = LayerMask.NameToLayer(layerName);
        if (layer < 0) {
            layer = 0;
        }
        string textureDir = L2SquareMesh.TextureDir(settings);
        string materialDir = L2SquareMesh.MaterialDir(settings, ctx, textureDir);

        GameObject root = new GameObject(objectName);
        SceneManager.MoveGameObjectToScene(root, ctx.Scene);
        root.layer = layer;
        int placed = 0;
        int colored = 0;
        int localActors = 0;
        int localVertices = 0;
        int localSamples = 0;
        int specularLayers = 0;
        int seasonSkippedActors = 0;
        int zoneStateSkippedActors = 0;
        string seasonGroup = L2SquareSeason.SelectedGroup(dataFile);
        var specularMeshes = new Dictionary<string, Mesh>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, L2StaticMeshVertexDatabase.MeshData> sources = VertexSources(ctx);
        Dictionary<string, StaticMaterialMesh> meshMaterials = StaticMaterialSources(ctx);
        foreach (ActorRow actor in file.actors) {
            if (actor == null || string.IsNullOrEmpty(actor.mesh)) {
                continue;
            }
            if (!string.IsNullOrEmpty(seasonGroup) && L2SquareSeason.ShouldSkip(actor.group, seasonGroup)) {
                seasonSkippedActors++;
                continue;
            }
            if (!Inside(actor, settings)) {
                continue;
            }
            string assetMesh = string.IsNullOrEmpty(actor.assetMesh) ? actor.mesh : actor.assetMesh;
            if (!L2MapEventEffect.IsZoneStateVisible(actor.zoneRenderStates, 0)) {
                // Native IsRenderingActorInZone applies the same zone-mask test to every StaticMesh.
                // The High Elf capture rejected all 215 mask-0x10 actors at neutral zone mask 0x1,
                // not only the water materials.
                zoneStateSkippedActors++;
                continue;
            }
            string fbx = "Assets/Resources/Data/StaticMeshes/" + actor.package + "/" + assetMesh + ".fbx";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (prefab == null && assetMesh != actor.mesh) {
                // Compatibility with an already exported, non-colliding FBX.
                fbx = "Assets/Resources/Data/StaticMeshes/" + actor.package + "/" + actor.mesh + ".fbx";
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            }
            if (prefab == null) {
                throw new FileNotFoundException("Square mesh is missing", fbx);
            }
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ctx.Scene);
            // Mask actors still use the original short mesh name, not the asset alias.
            instance.name = actor.mesh;
            instance.transform.SetParent(root.transform, false);
            float[] location = actor.location;
            int[] rotation = actor.rotation == null ? new int[3] : actor.rotation;
            float[] scale3d = actor.scale3d == null ? new[] { 1f, 1f, 1f } : actor.scale3d;
            float draw = actor.drawScale == 0f ? 1f : actor.drawScale;
            instance.transform.localPosition = new Vector3(location[1], location[2], location[0]) / ctx.Uu;
            instance.transform.localRotation = Quaternion.Euler(
                    -360f * rotation[0] / 65536f,
                    360f * rotation[1] / 65536f,
                    -360f * rotation[2] / 65536f);
            instance.transform.localScale = new Vector3(draw * scale3d[1], draw * scale3d[2], draw * scale3d[0]);
            SetLayer(instance, layer);
            // JsonUtility creates a zeroed object for a missing class field.
            if (actor.movement != null && actor.movement.physics == 20) {
                instance.AddComponent<L2MovableStaticMeshActor>().Configure(actor.movement, ctx.Uu);
            }
            if (actor.legacyMovement != null && actor.legacyMovement.physics == 20) {
                instance.AddComponent<L2LegacyMovableStaticMeshActor>().Configure(
                        actor.legacyMovement, actor.@ref, actor.group, actor.location);
            }
            if (actor.renderKind == "collisionOnly") {
                // Shuttle collision meshes are real USX StaticMeshes, not visible actors.
                foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>()) {
                    renderer.enabled = false;
                }
                foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>()) {
                    MeshCollider collider = filter.gameObject.GetComponent<MeshCollider>();
                    if (collider == null) {
                        collider = filter.gameObject.AddComponent<MeshCollider>();
                    }
                    collider.sharedMesh = filter.sharedMesh;
                }
                placed++;
                continue;
            }
            bool tree = IsTree(actor);
            bool hasInstance = file.format < 2 || actor.instanceRef > 0;
            ctx.RequiresSunMasks |= tree && actor.sunAffect && hasInstance;
            string materialKey = actor.package + "." + assetMesh;
            if (!meshMaterials.TryGetValue(materialKey, out StaticMaterialMesh sourceMaterials)) {
                throw new InvalidOperationException("No original StaticMesh materials for " + materialKey);
            }
            List<SpecularLayerRequest> specular = BindTextures(
                    instance, materialDir, tree, sourceMaterials, actor, sources);

            bool compatibleInstance = IsCompatibleInstance(actor, sources, hasInstance, out string rejection);
            bool painted;
            if (file.format >= 2) {
                var stats = new L2StaticMeshLocalLighting.BakeStats();
                int vertexCount = 0;
                painted = compatibleInstance && PaintRuntimeLocalColors(
                        instance, actor, sources, lights, ctx.Uu,
                        stats, out vertexCount);
                if (painted) {
                    localActors++;
                    localVertices += vertexCount;
                    localSamples += stats.enabledSamples;
                }
            } else {
                painted = PaintSerializedVertexColors(instance, actor, sources);
            }
            if (painted) {
                colored++;
            }
            bool flatDiffuse = !actor.sunAffect
                    && (actor.mesh == "silen_statue" || actor.renderKind == "staticMeshNoCollision");
            bool unresolvedNoInstance = file.format >= 2 && !hasInstance
                    && !actor.sunAffectSerialized && !painted && !flatDiffuse;
            bool unresolvedEmptyInstance = file.format >= 2 && hasInstance && compatibleInstance
                    && !actor.sunAffectSerialized && !actor.sunAffect && !painted && !flatDiffuse
                    && (actor.localLights == null || actor.localLights.Length == 0);
            bool rejectedInstance = file.format >= 2 && hasInstance && !compatibleInstance;
            bool rejectedSunInstance = rejectedInstance && actor.sunAffect && actor.sunAffectSerialized;
            if (unresolvedNoInstance || unresolvedEmptyInstance || rejectedInstance) {
                // Never shift stale colors/masks onto a different mesh topology.
                // The native main pass clears its validated instance pointer, but the
                // later ambient branch still sees the actor's original instance ref.
                string reason = rejectedInstance ? rejection
                        : unresolvedEmptyInstance
                        ? "has omitted bSunAffect and no local-light records"
                        : "has no StaticMeshInstance";
                string fallback = rejectedSunInstance
                        ? "; discarding the stale instance and using native half-ambient lighting"
                        : "; using the explicit unlit compatibility fallback";
                Debug.LogWarning(dataFile + ": " + actor.name + " " + reason + fallback);
            }
            if (!actor.sunAffect && !painted && !flatDiffuse
                    && !unresolvedNoInstance && !unresolvedEmptyInstance && !rejectedInstance) {
                string sunProperty = actor.sunAffectSerialized
                        ? "explicit bSunAffect=false"
                        : "omitted bSunAffect (native default unresolved)";
                throw new InvalidOperationException(dataFile + ": " + actor.name + " has "
                        + sunProperty + " but no generated local vertex colors");
            }
            ApplyLight(instance, actor, painted, hasInstance,
                    unresolvedNoInstance || unresolvedEmptyInstance || rejectedInstance,
                    rejectedSunInstance);
            // The visible shuttle mesh owns its horizontal floor. The separate
            // collisionOnly mesh adds only the side/blocking surfaces. Native
            // movable actors are excluded from the static collision world.
            bool nativeMovable = actor.movement != null && actor.movement.physics == 20
                    || actor.legacyMovement != null && actor.legacyMovement.physics == 20;
            if (!nativeMovable) {
                foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>()) {
                    MeshCollider collider = filter.gameObject.GetComponent<MeshCollider>();
                    if (collider == null) {
                        collider = filter.gameObject.AddComponent<MeshCollider>();
                    }
                    collider.sharedMesh = filter.sharedMesh;
                }
            }
            // The second UE2 draw has no collision and must not enter sun-mask or
            // local-light remapping. Add it only after those stages are complete.
            specularLayers += PlaceSpecularLayers(ctx, specular, specularMeshes);
            if (IsDeFire(sourceMaterials)) {
                ctx.DeFireActors.Add(new L2SquareDeFireActor {
                    SourceRef = actor.@ref,
                    ActorName = actor.name,
                    UnrealLocation = actor.location,
                    Instance = instance
                });
            }
            placed++;
        }
        Transform shuttle = root.transform.Find("Cruma_Elevator");
        if (shuttle != null) {
            Transform blocking = root.transform.Find("Cruma_Elevator_C");
            if (blocking == null) {
                throw new InvalidOperationException("Cruma elevator blocking mesh is missing");
            }
            Physics.SyncTransforms();
            Ray ray = new Ray(shuttle.position + Vector3.up * 5f, Vector3.down);
            bool floorFound = false;
            float nearest = float.MaxValue;
            Vector3 floor = Vector3.zero;
            MeshCollider[] floorColliders = shuttle.GetComponentsInChildren<MeshCollider>();
            foreach (MeshCollider collider in floorColliders) {
                if (collider.Raycast(ray, out RaycastHit hit, 10f) && hit.distance < nearest) {
                    nearest = hit.distance;
                    floor = hit.point;
                    floorFound = true;
                }
            }
            if (!floorFound) {
                throw new InvalidOperationException("Cruma elevator has no raycastable horizontal floor");
            }
            foreach (MeshRenderer renderer in blocking.GetComponentsInChildren<MeshRenderer>()) {
                if (renderer.enabled) {
                    throw new InvalidOperationException("Cruma elevator blocking mesh must be invisible");
                }
            }
            Debug.Log("L2_CRUMA_STATIC_SHUTTLE origin=" + shuttle.position
                    + " floor=" + floor + " colliders=" + floorColliders.Length
                    + " blockingColliders=" + blocking.GetComponentsInChildren<MeshCollider>().Length);
        }
        Debug.Log(objectName + " actors=" + placed + " instanceColors=" + colored
                + " localLightActors=" + localActors + " localLightVertices=" + localVertices
                + " localLightSamples=" + localSamples + " lights=" + lights.Count
                + " specularLayers=" + specularLayers
                + " seasonGroup=" + (string.IsNullOrEmpty(seasonGroup) ? "none" : seasonGroup)
                + " seasonSkippedActors=" + seasonSkippedActors
                + " zoneStateSkippedActors=" + zoneStateSkippedActors);
    }

    /// <summary>
    /// Accept either the full render-vertex stream or the native reduced stream
    /// indexed by the second USX index buffer. Local masks must use the same
    /// vertex domain as the actor colors; unrelated stream sizes are rejected.
    /// </summary>
    static bool IsCompatibleInstance(
            ActorRow actor,
            Dictionary<string, L2StaticMeshVertexDatabase.MeshData> sources,
            bool hasInstance,
            out string rejection) {
        rejection = null;
        if (!hasInstance) {
            return false;
        }
        if (!actor.instanceExactFit) {
            rejection = "has an incomplete StaticMeshInstance native tail";
            return false;
        }
        string key = string.IsNullOrEmpty(actor.sourceMesh)
                ? actor.package + "." + actor.mesh : actor.sourceMesh;
        if (!sources.TryGetValue(key, out L2StaticMeshVertexDatabase.MeshData source)) {
            rejection = "has no resolved USX vertex stream for " + key;
            return false;
        }
        int colorCount = actor.vertexColors == null ? 0 : actor.vertexColors.Length / 4;
        int[] sourceToLighting = source.CreateLightingRemap(colorCount);
        if (sourceToLighting == null) {
            rejection = "has a native-incompatible instance color stream (render vertices="
                    + source.vertexCount + ", reduced lighting vertices=" + source.LightingVertexCount
                    + ", instance colors=" + colorCount + ")";
            return false;
        }
        int maskBytes = (colorCount + 7) / 8;
        if (actor.localLights != null) {
            for (int i = 0; i < actor.localLights.Length; i++) {
                L2StaticMeshLocalLighting.RecordData record = actor.localLights[i];
                int actualBytes = record == null || record.mask == null ? 0 : record.mask.Length;
                if (actualBytes != maskBytes) {
                    rejection = "has a native-incompatible local-light mask (mesh vertices="
                            + source.vertexCount + ", expected bytes=" + maskBytes
                            + ", actual bytes=" + actualBytes + ")";
                    return false;
                }
            }
        }
        return true;
    }

    static bool PaintRuntimeLocalColors(
            GameObject instance,
            ActorRow actor,
            Dictionary<string, L2StaticMeshVertexDatabase.MeshData> sources,
            Dictionary<int, L2StaticMeshLocalLighting.LightData> lights,
            float uu,
            L2StaticMeshLocalLighting.BakeStats stats,
            out int paintedVertices) {
        paintedVertices = 0;
        if (actor.localLights == null || actor.localLights.Length == 0) {
            return false;
        }
        string key = string.IsNullOrEmpty(actor.sourceMesh)
                ? actor.package + "." + actor.mesh : actor.sourceMesh;
        if (!sources.TryGetValue(key, out L2StaticMeshVertexDatabase.MeshData source)) {
            Debug.LogWarning(actor.name + " has local lights but no source mesh " + key);
            return false;
        }
        int count = actor.vertexColors == null ? 0 : actor.vertexColors.Length / 4;
        int[] sourceToLighting = source.CreateLightingRemap(count);
        if (sourceToLighting == null) {
            Debug.LogWarning(actor.name + " lighting vertices " + source.LightingVertexCount
                    + " != color stream " + count + ", or the render remap is not exact");
            return false;
        }

        bool painted = false;
        foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>()) {
            Mesh mesh = filter.sharedMesh;
            if (mesh == null) {
                continue;
            }
            int[] remap = L2SquareSunMasks.MatchVertices(source, mesh);
            if (remap == null || remap.Length != mesh.vertexCount) {
                Debug.LogWarning(actor.name + " local-light vertices did not match the FBX");
                continue;
            }
            int[] lightingRemap = ComposeLightingRemap(remap, sourceToLighting);
            Color32[] colors = L2StaticMeshLocalLighting.Bake(
                    mesh,
                    filter.transform,
                    lightingRemap,
                    actor.vertexColors,
                    actor.localLights,
                    lights,
                    uu,
                    actor.lightIntensity,
                    stats,
                    source.DecodeRawPositions(),
                    source.DecodeRawNormals(),
                    actor.location,
                    actor.rotation,
                    actor.drawScale,
                    actor.scale3d);
            Mesh copy = UnityEngine.Object.Instantiate(mesh);
            copy.name = mesh.name + " runtime-local-light";
            copy.SetColors(colors);
            filter.sharedMesh = copy;
            painted = true;
            paintedVertices += copy.vertexCount;
            if (actor.name == "StaticMeshActor34") {
                Debug.Log("L2_LOCAL_ACTOR " + actor.name + " filter=" + filter.name + " " + ColorText(colors));
                Debug.Log("L2_LOCAL_REMAP " + actor.name + " filter=" + filter.name + " " + string.Join(",", remap));
            }
        }
        return painted;
    }

    static int[] ComposeLightingRemap(int[] renderRemap, int[] sourceToLighting) {
        var result = new int[renderRemap.Length];
        for (int i = 0; i < result.Length; i++) {
            int sourceVertex = renderRemap[i];
            result[i] = sourceVertex >= 0 && sourceVertex < sourceToLighting.Length
                    ? sourceToLighting[sourceVertex] : -1;
        }
        return result;
    }

    static string ColorText(Color32[] colors) {
        var parts = new string[colors.Length];
        for (int i = 0; i < colors.Length; i++) {
            parts[i] = colors[i].r + "," + colors[i].g + "," + colors[i].b + "," + colors[i].a;
        }
        return string.Join(";", parts);
    }

    static bool Inside(ActorRow actor, PartSettings settings) {
        if (settings.packages != null && settings.packages.Count > 0) {
            bool found = false;
            foreach (string package in settings.packages) {
                if (package == actor.package) {
                    found = true;
                    break;
                }
            }
            if (!found) {
                return false;
            }
        }
        if (settings.min == null || settings.max == null || settings.min.Length < 3 || settings.max.Length < 3) {
            return true;
        }
        float[] location = actor.location;
        return location[0] >= settings.min[0] && location[0] <= settings.max[0]
                && location[1] >= settings.min[1] && location[1] <= settings.max[1]
                && location[2] >= settings.min[2] && location[2] <= settings.max[2];
    }

    static readonly Color StatueFlatDiffuse = new Color(124f / 255f, 124f / 255f, 124f / 255f, 1f);

    static void ApplyLight(
            GameObject instance, ActorRow actor, bool instanceColor,
            bool hasInstance, bool unresolvedLighting, bool rejectedSunInstance) {
        L2StaticMeshActorLight light = instance.GetComponent<L2StaticMeshActorLight>();
        if (light == null) {
            light = instance.AddComponent<L2StaticMeshActorLight>();
        }
        light.mapActor = actor.name;
        light.sunAffect = actor.sunAffect;
        // Masks and local colors require the validated instance. A rejected serialized
        // instance instead follows the original actor+0x268 half-ambient branch.
        light.hasStaticMeshInstance = hasInstance && !unresolvedLighting;
        light.unresolvedLighting = unresolvedLighting;
        light.rejectedSunInstance = rejectedSunInstance;
        light.tree = IsTree(actor);
        light.ambientGlow = actor.ambientGlow;
        // silen_statue uses its captured byte; the static Interlude shuttle uses
        // the lower-stop ZoneInfo ambient (57 >> 1), not the outdoor sun cycle.
        bool staticShuttle = actor.renderKind == "staticMeshNoCollision"
                && actor.selfAmbientColor != null && actor.selfAmbientColor.Length >= 3;
        light.flatDiffuse = !actor.sunAffect
                && (actor.mesh == "silen_statue" || staticShuttle);
        light.flatDiffuseColor = staticShuttle
                ? new Color(actor.selfAmbientColor[0] / 510f,
                        actor.selfAmbientColor[1] / 510f,
                        actor.selfAmbientColor[2] / 510f, 1f)
                : light.flatDiffuse ? StatueFlatDiffuse : Color.white;
        light.instanceVertexColor = instanceColor && !light.flatDiffuse;
        light.Apply();
    }

    static Dictionary<string, L2StaticMeshVertexDatabase.MeshData> VertexSources(L2SquareContext ctx) {
        var sources = new Dictionary<string, L2StaticMeshVertexDatabase.MeshData>(StringComparer.OrdinalIgnoreCase);
        string path = ctx.Dir + "/static-mesh-vertices.json";
        if (!File.Exists(L2SquareBuilder.Abs(path))) {
            return sources;
        }
        L2StaticMeshVertexDatabase.MapData data = JsonUtility.FromJson<L2StaticMeshVertexDatabase.MapData>(
                File.ReadAllText(L2SquareBuilder.Abs(path)));
        if (data == null || data.meshes == null) {
            return sources;
        }
        for (int i = 0; i < data.meshes.Length; i++) {
            L2StaticMeshVertexDatabase.MeshData mesh = data.meshes[i];
            if (mesh != null && !string.IsNullOrEmpty(mesh.mesh) && string.IsNullOrEmpty(mesh.error)) {
                sources[mesh.mesh] = mesh;
                string[] segments = mesh.mesh.Split('.');
                if (segments.Length > 2) {
                    string actorKey = segments[0] + "." + segments[segments.Length - 1];
                    if (!sources.ContainsKey(actorKey)) {
                        sources.Add(actorKey, mesh);
                    }
                }
            }
        }
        return sources;
    }

    static bool HasColor(int[] colors) {
        if (colors == null || colors.Length < 4 || (colors.Length % 4) != 0) {
            return false;
        }
        for (int i = 0; i < colors.Length; i++) {
            if (colors[i] != 0) {
                return true;
            }
        }
        return false;
    }

    /** Compatibility path for old format-1 exports only. */
    static bool PaintSerializedVertexColors(
            GameObject instance, ActorRow actor,
            Dictionary<string, L2StaticMeshVertexDatabase.MeshData> sources) {
        if (actor.sunAffect || !HasColor(actor.vertexColors)) {
            return false;
        }
        string key = string.IsNullOrEmpty(actor.sourceMesh)
                ? actor.package + "." + actor.mesh : actor.sourceMesh;
        if (!sources.TryGetValue(key, out L2StaticMeshVertexDatabase.MeshData source)) {
            Debug.LogWarning(actor.mesh + " has vertex colors but no source mesh " + key);
            return false;
        }
        int count = actor.vertexColors.Length / 4;
        int[] sourceToLighting = source.CreateLightingRemap(count);
        if (sourceToLighting == null) {
            Debug.LogWarning(actor.mesh + " vertex colors " + count + " lighting vertices "
                    + source.LightingVertexCount + ", or the render remap is not exact");
            return false;
        }
        bool painted = false;
        foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>()) {
            Mesh mesh = filter.sharedMesh;
            if (mesh == null) {
                continue;
            }
            int[] remap = L2SquareSunMasks.MatchVertices(source, mesh);
            if (remap == null || remap.Length != mesh.vertexCount) {
                Debug.LogWarning(actor.mesh + " vertex colors did not match the FBX");
                continue;
            }
            int[] lightingRemap = ComposeLightingRemap(remap, sourceToLighting);
            Mesh copy = UnityEngine.Object.Instantiate(mesh);
            copy.name = mesh.name + " instance-color";
            var colors = new Color32[mesh.vertexCount];
            for (int vertex = 0; vertex < lightingRemap.Length; vertex++) {
                int sourceVertex = lightingRemap[vertex];
                if (sourceVertex < 0 || sourceVertex >= count) {
                    continue;
                }
                int at = sourceVertex * 4;
                colors[vertex] = new Color32(
                        (byte)actor.vertexColors[at],
                        (byte)actor.vertexColors[at + 1],
                        (byte)actor.vertexColors[at + 2],
                        (byte)actor.vertexColors[at + 3]);
            }
            copy.SetColors(colors);
            filter.sharedMesh = copy;
            painted = true;
        }
        return painted;
    }

    static Dictionary<string, StaticMaterialMesh> StaticMaterialSources(L2SquareContext ctx) {
        string path = ctx.Dir + "/static-mesh-materials.json";
        string absolute = L2SquareBuilder.Abs(path);
        if (!File.Exists(absolute)) {
            throw new FileNotFoundException("Original StaticMesh material table is missing", absolute);
        }
        StaticMaterialFile file = JsonUtility.FromJson<StaticMaterialFile>(File.ReadAllText(absolute));
        if (file == null || file.meshes == null) {
            throw new InvalidOperationException("Invalid StaticMesh material table: " + absolute);
        }
        var result = new Dictionary<string, StaticMaterialMesh>(StringComparer.OrdinalIgnoreCase);
        foreach (StaticMaterialMesh mesh in file.meshes) {
            if (mesh != null && !string.IsNullOrEmpty(mesh.package) && !string.IsNullOrEmpty(mesh.mesh)) {
                result[mesh.package + "." + mesh.mesh] = mesh;
            }
        }
        return result;
    }

    static bool IsTree(ActorRow actor) {
        if (!string.IsNullOrEmpty(actor.renderKind)) {
            return actor.renderKind == "tree";
        }
        string packageName = actor.package ?? "";
        string meshName = actor.mesh ?? "";
        return packageName.IndexOf("tree", StringComparison.OrdinalIgnoreCase) >= 0
                || meshName.StartsWith("tree", StringComparison.OrdinalIgnoreCase)
                || meshName.IndexOf("_tree", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static List<SpecularLayerRequest> BindTextures(
            GameObject actor, string materialDir, bool tree, StaticMaterialMesh source,
            ActorRow mapActor, Dictionary<string, L2StaticMeshVertexDatabase.MeshData> sources) {
        var waterPanVSigns = new Dictionary<Mesh, float>();
        var rotatorVSigns = new Dictionary<Mesh, float>();
        var specularLayers = new List<SpecularLayerRequest>();
        if (IsDeFire(source)) {
            BindDeFire(actor, materialDir, source);
            return specularLayers;
        }
        foreach (MeshRenderer renderer in actor.GetComponentsInChildren<MeshRenderer>()) {
            Material[] slots = renderer.sharedMaterials;
            if (source.slots == null) {
                throw new InvalidOperationException(actor.name + ": original material slots are missing");
            }
            int[] sourceSlots = source.fbxSourceSlots;
            if (sourceSlots == null || (sourceSlots.Length == 0 && slots.Length != 0)) {
                // Format 1 contained only meshes whose FBX preserved every source slot.
                if (slots.Length != source.slots.Length) {
                    throw new InvalidOperationException(actor.name + ": FBX material slots=" + slots.Length
                            + ", original slots=" + source.slots.Length + ", fbxSourceSlots is missing");
                }
                sourceSlots = new int[slots.Length];
                for (int i = 0; i < sourceSlots.Length; i++) {
                    sourceSlots[i] = i;
                }
            }
            if (slots.Length != sourceSlots.Length) {
                throw new InvalidOperationException(actor.name + ": FBX material slots=" + slots.Length
                        + ", mapped original slots=" + sourceSlots.Length
                        + ", original slots=" + source.slots.Length);
            }
            var uniqueSourceSlots = new HashSet<int>();
            for (int i = 0; i < slots.Length; i++) {
                int sourceIndex = sourceSlots[i];
                if (sourceIndex < 0 || sourceIndex >= source.slots.Length
                        || !uniqueSourceSlots.Add(sourceIndex)) {
                    throw new InvalidOperationException(actor.name + ": invalid fbxSourceSlots[" + i
                            + "]=" + sourceIndex + ", original slots=" + source.slots.Length);
                }
                StaticMaterialSlot sourceSlot = source.slots[sourceIndex];
                if (sourceSlot == null || string.IsNullOrEmpty(sourceSlot.material)) {
                    continue;
                }
                Texture2D texture = LoadStaticTexture(
                        sourceSlot.texturePackage, sourceSlot.texture, actor.name, "base");
                Texture2D opacityTexture = LoadStaticTexture(
                        sourceSlot.opacityTexturePackage, sourceSlot.opacityTexture,
                        actor.name, "Opacity");
                // Preserve the original USX index in the asset name even when FBX omits zero-face slots.
                string assetName = source.package + "_" + source.mesh + "_" + sourceIndex + "_"
                        + sourceSlot.material;
                if (sourceSlot.renderKind == "staticMeshShaderUnlit") {
                    if (sourceSlot.outputBlending != "OB_Normal"
                            && sourceSlot.outputBlending != "OB_Masked") {
                        throw new InvalidOperationException(actor.name + ": " + sourceSlot.material
                                + " uses unsupported unlit OutputBlending=" + sourceSlot.outputBlending);
                    }
                    bool alphaClip = sourceSlot.alphaClip
                            || sourceSlot.outputBlending == "OB_Masked";
                    bool transparent = !alphaClip && (opacityTexture != null
                            || sourceSlot.opacity < 0.999f || !sourceSlot.zWrite);
                    slots[i] = L2SquareMesh.StaticMeshUnlit(
                            materialDir, assetName, texture, opacityTexture, sourceSlot.twoSided,
                            transparent, alphaClip, sourceSlot.alphaCutoff,
                            sourceSlot.opacity, sourceSlot.zWrite);
                } else if (!tree && sourceSlot.renderKind == "water") {
                    float panVSign = 1f;
                    bool hasPan = Mathf.Abs(sourceSlot.panU) > 0.000001f
                            || Mathf.Abs(sourceSlot.panV) > 0.000001f;
                    if (hasPan) {
                        MeshFilter waterFilter = renderer.GetComponent<MeshFilter>();
                        Mesh mesh = waterFilter == null ? null : waterFilter.sharedMesh;
                        if (mesh == null) {
                            Debug.LogWarning("L2_WATER_UV unresolved actor=" + mapActor.name
                                    + " reason=no MeshFilter/Mesh; exporter panV sign retained");
                        } else if (!waterPanVSigns.TryGetValue(mesh, out panVSign)) {
                            panVSign = WaterPanVSign(mapActor, mesh, sources);
                            waterPanVSigns.Add(mesh, panVSign);
                        }
                    }
                    slots[i] = L2SquareMesh.Water(
                            materialDir, assetName, texture, sourceSlot.twoSided,
                            sourceSlot.panU, sourceSlot.panV * panVSign,
                            sourceSlot.opacity, sourceSlot.zWrite, sourceSlot.outputBlending);
                    L2StaticTextureAnimation animation = FindTextureAnimation(
                            source.textureAnimations, sourceIndex);
                    L2SquareTextureAnimation.Configure(
                            slots[i], animation, actor.name + "/" + assetName,
                            reference => LoadAnimNextTexture(reference, actor.name));
                } else {
                    // D3DMaterialState OB_Normal: a Shader with Opacity uses
                    // SrcAlpha/InvSrcAlpha and disables depth writes even when
                    // UModel classified the bitmap itself as ordinary staticMesh.
                    // OB_Masked remains alpha-cutout, not alpha-blended.
                    bool shaderOpacity = !tree && !sourceSlot.alphaClip
                            && sourceSlot.type == "Shader"
                            && sourceSlot.outputBlending == "OB_Normal"
                            && opacityTexture != null;
                    bool transparent = sourceSlot.renderKind == "staticMeshAlpha" || shaderOpacity;
                    slots[i] = tree
                            ? L2SquareMesh.Tree(
                                    materialDir, assetName, texture, opacityTexture,
                                    sourceSlot.twoSided, transparent, sourceSlot.alphaClip,
                                    sourceSlot.alphaCutoff, sourceSlot.zWrite,
                                    sourceSlot.material)
                            : L2SquareMesh.Modulate(
                                    materialDir, assetName, texture, sourceSlot.twoSided,
                                    transparent, sourceSlot.alphaClip, sourceSlot.alphaCutoff,
                                    opacityTexture, sourceSlot.zWrite);
                }
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                bool hasPanner = HasPanner(sourceSlot.specularPanner)
                        || HasPanner(sourceSlot.specularityMaskPanner);
                bool hasRotator = HasRotator(sourceSlot.diffuseRotator)
                        || HasRotator(sourceSlot.opacityRotator)
                        || HasRotator(sourceSlot.specularRotator)
                        || HasRotator(sourceSlot.specularityMaskRotator);
                float rotatorVSign = 1f;
                if (hasRotator || hasPanner) {
                    if (filter == null || filter.sharedMesh == null) {
                        throw new InvalidOperationException(actor.name + ": " + sourceSlot.material
                                + " has TexModifier but no source mesh");
                    }
                    if (!rotatorVSigns.TryGetValue(filter.sharedMesh, out rotatorVSign)) {
                        rotatorVSign = TextureVSign(mapActor, filter.sharedMesh, sources,
                                hasPanner && !hasRotator ? "L2_PANNER_UV" : "L2_ROTATOR_UV");
                        rotatorVSigns.Add(filter.sharedMesh, rotatorVSign);
                    }
                }
                ConfigureRotator(slots[i], "Base", sourceSlot.diffuseRotator, texture, rotatorVSign);
                ConfigureRotator(slots[i], "Opacity", sourceSlot.opacityRotator, opacityTexture, rotatorVSign);

                if (!string.IsNullOrEmpty(sourceSlot.specular) || HasFadeColor(sourceSlot.specularFade)) {
                    if (sourceSlot.performLightingOnSpecularPass) {
                        throw new InvalidOperationException(actor.name + ": " + sourceSlot.material
                                + " has unsupported PerformLightingOnSpecularPass=true");
                    }
                    Texture2D specular = LoadStaticTexture(
                            sourceSlot.specularPackage, sourceSlot.specular, actor.name, "Specular");
                    Texture2D mask = LoadStaticTexture(
                            sourceSlot.specularityMaskPackage, sourceSlot.specularityMask,
                            actor.name, "SpecularityMask");
                    if (filter == null || filter.sharedMesh == null) {
                        throw new InvalidOperationException(actor.name + ": " + sourceSlot.material
                                + " has Specular but no source mesh");
                    }
                    Material specularMaterial = L2SquareMesh.StaticMeshSpecular(
                            materialDir, assetName + "_Specular", specular, mask,
                            sourceSlot.twoSided);
                    ConfigureFadeColor(specularMaterial, sourceSlot.specularFade);
                    ConfigureRotator(specularMaterial, "Base", sourceSlot.specularRotator, specular, rotatorVSign);
                    ConfigureRotator(specularMaterial, "Opacity", sourceSlot.specularityMaskRotator, mask, rotatorVSign);
                    ConfigurePanner(specularMaterial, "Base", sourceSlot.specularPanner,
                            sourceSlot.specularRotator, rotatorVSign);
                    ConfigurePanner(specularMaterial, "Opacity", sourceSlot.specularityMaskPanner,
                            sourceSlot.specularityMaskRotator, rotatorVSign);
                    specularLayers.Add(new SpecularLayerRequest {
                        renderer = renderer,
                        sourceMesh = filter.sharedMesh,
                        compactSlot = i,
                        sourceSlot = sourceIndex,
                        assetName = assetName,
                        material = specularMaterial
                    });
                }
            }
            renderer.sharedMaterials = slots;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        return specularLayers;
    }

    static bool HasRotator(StaticTextureRotator rotator) {
        // JsonUtility can materialize JSON null as a default Serializable object.
        return rotator != null && !string.IsNullOrEmpty(rotator.name);
    }

    static bool HasPanner(StaticTexturePanner panner) {
        return panner != null && !string.IsNullOrEmpty(panner.name);
    }

    static void ConfigurePanner(
            Material material, string channel, StaticTexturePanner panner,
            StaticTextureRotator rotator, float uvVSign) {
        if (!HasPanner(panner)) {
            panner = null;
        }
        string property = "_" + channel + "PanVector";
        if (panner != null && HasRotator(rotator)) {
            throw new InvalidOperationException(material.name + ": " + channel
                    + " TexPanner + TexRotator chain order is not supported");
        }
        if (!material.HasProperty(property)) {
            if (panner != null) {
                throw new InvalidOperationException(material.name + ": shader has no "
                        + channel + " TexPanner support");
            }
            return;
        }
        Vector2 velocity = Vector2.zero;
        if (panner != null) {
            // FRotator.Vector: roll does not affect the 2D pan direction.
            float pitch = panner.pitch * Mathf.PI / 32768f;
            float yaw = panner.yaw * Mathf.PI / 32768f;
            float pitchCos = Mathf.Cos(pitch);
            velocity = new Vector2(
                    Mathf.Cos(yaw) * pitchCos,
                    Mathf.Sin(yaw) * pitchCos * uvVSign) * panner.panRate;
        }
        material.SetVector(property, velocity);
        EditorUtility.SetDirty(material);
    }

    static bool HasFadeColor(StaticFadeColor fade) {
        return fade != null && !string.IsNullOrEmpty(fade.name);
    }

    static void ConfigureRotator(
            Material material, string channel, StaticTextureRotator rotator, Texture2D texture,
            float uvVSign) {
        if (!HasRotator(rotator)) {
            rotator = null;
        }
        string prefix = "_" + channel + "Rotation";
        string enabledProperty = prefix + "Enabled";
        if (rotator != null && !material.HasProperty(enabledProperty)) {
            throw new InvalidOperationException(material.name + ": shader has no " + channel + " TexRotator support");
        }
        if (!material.HasProperty(enabledProperty)) {
            return;
        }
        material.SetFloat(enabledProperty, rotator == null ? 0f : 1f);
        material.SetFloat(prefix + "Rate", 0f);
        material.SetFloat(prefix + "Phase", 0f);
        material.SetVector(prefix + "Pivot", Vector2.zero);
        if (rotator == null) {
            EditorUtility.SetDirty(material);
            return;
        }
        if (texture == null || texture.width <= 0 || texture.height <= 0) {
            throw new InvalidOperationException(material.name + ": " + channel
                    + " TexRotator has no underlying bitmap; rotator=" + JsonUtility.ToJson(rotator)
                    + "; texture=" + (texture == null ? "<null>" : texture.name));
        }
        if (rotator.rotationType != 0 && rotator.rotationType != 1) {
            throw new InvalidOperationException(material.name + ": unsupported TexRotationType="
                    + rotator.rotationType);
        }
        if (rotator.pitch != 0 || rotator.roll != 0) {
            throw new InvalidOperationException(material.name
                    + ": only yaw-only TexRotator is currently supported");
        }
        float yawRadians = rotator.yaw * Mathf.PI * 2f / 65536f * uvVSign;
        float pivotV = rotator.vOffset / texture.height;
        if (uvVSign < 0f) {
            pivotV = 1f - pivotV;
        }
        material.SetFloat(prefix + "Rate", rotator.rotationType == 1 ? rotator.yaw * uvVSign : 0f);
        material.SetFloat(prefix + "Phase", rotator.rotationType == 0 ? yawRadians : 0f);
        material.SetVector(prefix + "Pivot", new Vector2(
                rotator.uOffset / texture.width, pivotV));
        EditorUtility.SetDirty(material);
    }

    static void ConfigureFadeColor(Material material, StaticFadeColor fade) {
        if (!HasFadeColor(fade)) {
            material.SetFloat("_FadeEnabled", 0f);
            material.SetColor("_FadeColor1", Color.clear);
            material.SetColor("_FadeColor2", Color.clear);
            material.SetFloat("_FadePeriod", 1f);
            material.SetFloat("_FadePhase", 0f);
            material.SetFloat("_FadeType", 0f);
            EditorUtility.SetDirty(material);
            return;
        }
        if (fade.color1 == null || fade.color1.Length != 4
                || fade.color2 == null || fade.color2.Length != 4) {
            throw new InvalidOperationException(material.name + ": FadeColor must contain two RGBA byte colors");
        }
        if (fade.fadePeriod <= 0.000001f) {
            throw new InvalidOperationException(material.name + ": FadePeriod must be positive");
        }
        if (fade.colorFadeType != 0 && fade.colorFadeType != 1) {
            throw new InvalidOperationException(material.name + ": unsupported ColorFadeType="
                    + fade.colorFadeType);
        }
        material.SetFloat("_FadeEnabled", 1f);
        material.SetColor("_FadeColor1", new Color(
                fade.color1[0] / 255f, fade.color1[1] / 255f,
                fade.color1[2] / 255f, fade.color1[3] / 255f));
        material.SetColor("_FadeColor2", new Color(
                fade.color2[0] / 255f, fade.color2[1] / 255f,
                fade.color2[2] / 255f, fade.color2[3] / 255f));
        material.SetFloat("_FadePeriod", fade.fadePeriod);
        material.SetFloat("_FadePhase", fade.fadePhase);
        material.SetFloat("_FadeType", fade.colorFadeType);
        EditorUtility.SetDirty(material);
    }

    static bool IsDeFire(StaticMaterialMesh source) {
        if (source == null || source.slots == null || source.slots.Length != 2
                || source.slots[0] == null || source.slots[1] == null) {
            return false;
        }
        return source.slots[0].material == "Default_Flame_Final"
                && source.slots[0].texture == "de_fire_0000"
                && source.slots[0].outputBlending == "OB_Brighten"
                && source.slots[1].material == "de_fire_glow_shader"
                && source.slots[1].texture == "de_fire_glow"
                && source.slots[1].outputBlending == "OB_Translucent";
    }

    static void BindDeFire(GameObject actor, string materialDir, StaticMaterialMesh source) {
        const string flamePath = "Assets/Resources/Data/Effects/de_fire/de_fire.mat";
        const string hazeTemplatePath = "Assets/Resources/Data/Effects/de_fire/de_fire_haze.mat";
        Material flame = AssetDatabase.LoadAssetAtPath<Material>(flamePath);
        Material hazeTemplate = AssetDatabase.LoadAssetAtPath<Material>(hazeTemplatePath);
        if (flame == null || flame.shader == null || flame.shader.name != "L2/Maps/DeFire"
                || flame.GetTexture("_FlameAtlas") == null || flame.GetTexture("_GlowTex") == null) {
            throw new InvalidOperationException("Valid three-texture de_fire material is missing: " + flamePath);
        }
        if (hazeTemplate == null || hazeTemplate.shader == null
                || hazeTemplate.shader.name != "L2/Maps/DeFireHaze"
                || hazeTemplate.GetTexture("_MainTex") == null) {
            throw new InvalidOperationException("Valid de_fire haze material is missing: " + hazeTemplatePath);
        }

        L2SquareMesh.EnsureFolder(materialDir);
        string hazeName = source.package + "_" + source.mesh + "_DeFireHaze";
        string hazePath = materialDir + "/" + hazeName + ".mat";
        Material haze = AssetDatabase.LoadAssetAtPath<Material>(hazePath);
        if (haze == null) {
            haze = new Material(hazeTemplate) { name = hazeName };
            AssetDatabase.CreateAsset(haze, hazePath);
        } else {
            haze.shader = hazeTemplate.shader;
            haze.CopyPropertiesFromMaterial(hazeTemplate);
        }
        // The original second quad already has its authored glow bounds. Unlike
        // the normalized de_fire prefab, do not enlarge it another 3.2 times.
        haze.SetFloat("_HazeScale", 1f);
        EditorUtility.SetDirty(haze);

        foreach (MeshRenderer renderer in actor.GetComponentsInChildren<MeshRenderer>()) {
            if (renderer.sharedMaterials.Length != 2) {
                throw new InvalidOperationException(actor.name
                        + ": Default_Flame01 must preserve its two original quad slots");
            }
            renderer.sharedMaterials = new[] { flame, haze };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        L2FxCompositorLayers.ApplySkillEffectLayer(actor);
    }

    static Texture2D LoadStaticTexture(string package, string name, string actor, string channel) {
        if (string.IsNullOrEmpty(package) && string.IsNullOrEmpty(name)) {
            return null;
        }
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(name)) {
            throw new InvalidOperationException(actor + ": incomplete " + channel + " texture reference");
        }
        string path = "Assets/Resources/Data/Textures/" + package + "/" + name + ".png";
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null) {
            throw new FileNotFoundException("StaticMesh " + channel + " texture is missing", path);
        }
        return texture;
    }

    static L2StaticTextureAnimation FindTextureAnimation(
            L2StaticTextureAnimation[] animations, int sourceSlot) {
        if (animations == null) {
            return null;
        }
        foreach (L2StaticTextureAnimation animation in animations) {
            if (animation != null && animation.SlotIndex == sourceSlot) {
                return animation;
            }
        }
        return null;
    }

    static Texture2D LoadAnimNextTexture(string reference, string actor) {
        int separator = string.IsNullOrEmpty(reference) ? -1 : reference.LastIndexOf('.');
        if (separator <= 0 || separator >= reference.Length - 1) {
            throw new InvalidOperationException(actor + ": invalid AnimNext texture reference " + reference);
        }
        return LoadStaticTexture(
                reference.Substring(0, separator), reference.Substring(separator + 1),
                actor, "AnimNext");
    }

    static int PlaceSpecularLayers(
            L2SquareContext ctx, List<SpecularLayerRequest> requests,
            Dictionary<string, Mesh> cache) {
        int placed = 0;
        foreach (SpecularLayerRequest request in requests) {
            string sourcePath = AssetDatabase.GetAssetPath(request.sourceMesh);
            if (string.IsNullOrEmpty(sourcePath)) {
                throw new InvalidOperationException(request.assetName
                        + ": Specular source mesh is not a persisted FBX asset");
            }
            string key = sourcePath + "|" + request.sourceMesh.name + "|" + request.compactSlot;
            if (!cache.TryGetValue(key, out Mesh mesh)) {
                string meshName = request.assetName + "_" + SafeAssetPart(request.sourceMesh.name)
                        + "_Specular";
                string meshDir = ctx.Dir + "/Meshes/StaticMeshSpecular";
                L2SquareMesh.EnsureFolder(meshDir);
                string meshPath = meshDir + "/" + meshName + ".asset";
                Mesh copy = UnityEngine.Object.Instantiate(request.sourceMesh);
                copy.name = meshName;
                copy.subMeshCount = 1;
                copy.SetTriangles(request.sourceMesh.GetTriangles(request.compactSlot), 0, false);
                copy.RecalculateBounds();
                mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (mesh == null) {
                    mesh = copy;
                    AssetDatabase.CreateAsset(mesh, meshPath);
                } else {
                    mesh.Clear();
                    EditorUtility.CopySerialized(copy, mesh);
                    UnityEngine.Object.DestroyImmediate(copy);
                    EditorUtility.SetDirty(mesh);
                }
                cache.Add(key, mesh);
            }

            var layer = new GameObject(request.assetName + "_Specular");
            layer.transform.SetParent(request.renderer.transform, false);
            layer.transform.localPosition = Vector3.zero;
            layer.transform.localRotation = Quaternion.identity;
            layer.transform.localScale = Vector3.one;
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = layer.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = request.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            L2FxCompositorLayers.ApplySkillEffectLayer(layer);
            placed++;
        }
        return placed;
    }

    static string SafeAssetPart(string value) {
        if (string.IsNullOrEmpty(value)) {
            return "Mesh";
        }
        var chars = value.ToCharArray();
        for (int i = 0; i < chars.Length; i++) {
            if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '_' && chars[i] != '-') {
                chars[i] = '_';
            }
        }
        return new string(chars);
    }

    static float WaterPanVSign(
            ActorRow actor, Mesh mesh,
            Dictionary<string, L2StaticMeshVertexDatabase.MeshData> sources) {
        return TextureVSign(actor, mesh, sources, "L2_WATER_UV");
    }

    static float TextureVSign(
            ActorRow actor, Mesh mesh,
            Dictionary<string, L2StaticMeshVertexDatabase.MeshData> sources,
            string logTag) {
        if (actor.textureVSign < 0f || actor.textureVSign > 0f) {
            Debug.Log(logTag + " actor=" + actor.name + " mesh=" + actor.sourceMesh
                    + " orientation=exported vSign=" + actor.textureVSign);
            return actor.textureVSign;
        }
        string key = string.IsNullOrEmpty(actor.sourceMesh)
                ? actor.package + "." + actor.mesh : actor.sourceMesh;
        if (!sources.TryGetValue(key, out L2StaticMeshVertexDatabase.MeshData source)) {
            Debug.LogWarning(logTag + " unresolved actor=" + actor.name
                    + " mesh=" + key + " reason=no USX source; direct UV retained");
            return 1f;
        }
        int[] remap = L2SquareSunMasks.MatchVertices(source, mesh);
        Vector2[] originalUv = source.DecodeUv0();
        Vector2[] fbxUv = mesh.uv;
        if (remap == null || remap.Length != fbxUv.Length || originalUv == null) {
            Debug.LogWarning(logTag + " unresolved actor=" + actor.name
                    + " mesh=" + key + " reason=UV/remap mismatch; direct UV retained");
            return 1f;
        }
        double direct = 0.0;
        double flipped = 0.0;
        for (int vertex = 0; vertex < remap.Length; vertex++) {
            int sourceVertex = remap[vertex];
            if (sourceVertex < 0 || sourceVertex >= originalUv.Length) {
                Debug.LogWarning(logTag + " unresolved actor=" + actor.name
                        + " mesh=" + key + " reason=source UV index; direct UV retained");
                return 1f;
            }
            direct += Math.Abs(fbxUv[vertex].y - originalUv[sourceVertex].y);
            flipped += Math.Abs(fbxUv[vertex].y - (1f - originalUv[sourceVertex].y));
        }
        int count = Math.Max(1, remap.Length);
        direct /= count;
        flipped /= count;
        if (Math.Abs(direct - flipped) < 0.000001) {
            Debug.LogWarning(logTag + " unresolved actor=" + actor.name
                    + " mesh=" + key + " reason=ambiguous V; direct UV retained");
            return 1f;
        }
        bool isFlipped = flipped < direct;
        float sign = isFlipped ? -1f : 1f;
        Debug.Log(logTag + " actor=" + actor.name + " mesh=" + key
                + " vertices=" + remap.Length
                + " directError=" + direct.ToString("G6", System.Globalization.CultureInfo.InvariantCulture)
                + " flippedError=" + flipped.ToString("G6", System.Globalization.CultureInfo.InvariantCulture)
                + " orientation=" + (isFlipped ? "flipped" : "direct")
                + " vSign=" + sign);
        return sign;
    }

    static void SetLayer(GameObject actor, int layer) {
        actor.layer = layer;
        for (int i = 0; i < actor.transform.childCount; i++) {
            SetLayer(actor.transform.GetChild(i).gameObject, layer);
        }
    }
}
#endif
