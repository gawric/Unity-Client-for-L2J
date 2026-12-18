#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Builds the original map Emitter actors as persistent ParticleGroupV2 streams.</summary>
public static class L2SquareEffects {
    [Serializable]
    class EffectFile {
        public int format;
        public List<EffectActorRow> actors;
    }

    [Serializable]
    class EffectActorRow {
        public int @ref;
        public string name;
        public string group;
        public float[] location;
        public int[] rotation;
        public bool rotEmitter;
        public int[] rotPerSecond;
        public bool sunAffect;
        public bool sunAffectSerialized;
        public int translucentRenderPriority = -1;
        public bool translucentRenderPrioritySerialized;
        public float drawScale;
        public float[] drawScale3D;
        public List<EffectGameEventRow> l2GameEvents;
        public int[] zoneRenderStates;
        public List<EffectPartRow> parts;
    }

    [Serializable]
    class EffectGameEventRow {
        public int eventId;
        public int eventCmd;
    }

    [Serializable]
    class EffectPartRow {
        public int @ref;
        public string name;
        public bool automaticInitialSpawning;
        public bool disabled;
        public bool disabledSerialized;
        public UcEmitterDefinition definition;
        public List<UcColorScaleKey> colorScaleKeys;
        public List<UcSizeScaleKey> sizeScaleKeys;
        public string[] unresolvedExportedDefaults;
    }

    const string DrawScaleModePref = "L2.Square.Effects.ApplyDrawScaleAsSetSizeScale";
    const string DrawScaleModeMenu = "Tools/L2 World/Map Effects/Apply DrawScale as native SetSizeScale";

    static bool ApplyDrawScaleAsSetSizeScale {
        get { return EditorPrefs.GetBool(DrawScaleModePref, false); }
    }

    [MenuItem(DrawScaleModeMenu)]
    static void ToggleDrawScaleAsSetSizeScale() {
        EditorPrefs.SetBool(DrawScaleModePref, !ApplyDrawScaleAsSetSizeScale);
    }

    [MenuItem(DrawScaleModeMenu, true)]
    static bool ValidateDrawScaleAsSetSizeScale() {
        Menu.SetChecked(DrawScaleModeMenu, ApplyDrawScaleAsSetSizeScale);
        return true;
    }

    public static void Place(L2SquareContext ctx, string dataFile) {
        EffectFile file = L2SquareBuilder.Read<EffectFile>(dataFile);
        if (file.actors == null) {
            throw new InvalidOperationException(dataFile + " has no effect actors");
        }

        string materialDir = ctx.Dir + "/Effects/Materials";
        L2EffectImportUtil.EnsureFolder(materialDir);
        var root = new GameObject("UNR Effects");
        SceneManager.MoveGameObjectToScene(root, ctx.Scene);
        L2MapEffectBootstrap bootstrap = root.AddComponent<L2MapEffectBootstrap>();
        bool classicLobby = string.Equals(ctx.Id, "Lobby01", StringComparison.OrdinalIgnoreCase);
        L2LobbyEffectDirector lobbyDirector = classicLobby
                ? root.AddComponent<L2LobbyEffectDirector>() : null;
        var lobbyGroups = new List<L2LobbyEffectGroup>();
        L2LegacyMovableStaticMeshActor[] movables = UnityEngine.Object.FindObjectsByType<
                L2LegacyMovableStaticMeshActor>(FindObjectsSortMode.None);

        int sourceParts = 0;
        int actors = 0;
        int groups = 0;
        int slots = 0;
        int adaptedPps = 0;
        int resourceWarnings = 0;
        int emptyMeshParts = 0;
        int unresolvedDefaultParts = 0;
        int deFireEmitterParts = 0;
        int disabledFxMT0089Parts = 0;
        int seasonSkippedActors = 0;
        int seasonSkippedParts = 0;
        int attachedToMovables = 0;
        string seasonGroup = L2SquareSeason.SelectedGroup(dataFile);
        foreach (EffectActorRow actor in file.actors) {
            if (actor == null || actor.location == null || actor.location.Length < 3) {
                continue;
            }
            if (!string.IsNullOrEmpty(seasonGroup) && L2SquareSeason.ShouldSkip(actor.group, seasonGroup)) {
                seasonSkippedActors++;
                seasonSkippedParts += actor.parts == null ? 0 : actor.parts.Count;
                continue;
            }

            var actorObject = new GameObject(string.IsNullOrEmpty(actor.name) ? "Emitter" + actor.@ref : actor.name);
            actorObject.transform.SetParent(root.transform, false);
            actorObject.transform.localPosition = new Vector3(
                    actor.location[1], actor.location[2], actor.location[0]) / ctx.Uu;
            actorObject.transform.localRotation = Rotation(actor.rotation);
            float[] scale = actor.drawScale3D != null && actor.drawScale3D.Length >= 3
                    ? actor.drawScale3D : new[] { 1f, 1f, 1f };
            float draw = actor.drawScale == 0f ? 1f : actor.drawScale;
            // AEmitter uses DrawScale for its visibility bounds, not for particle
            // geometry. SetSizeScale is a separate explicit UnrealScript operation.
            actorObject.transform.localScale = Vector3.one;
            Transform movableParent = FindMovableParent(ctx, actor, movables);
            if (movableParent != null) {
                // Preserve the authored world offset; the parent subsequently supplies
                // the native sway to the complete emitter and all of its particle slots.
                actorObject.transform.SetParent(movableParent, true);
                attachedToMovables++;
            }

            L2MapEffectSource source = actorObject.AddComponent<L2MapEffectSource>();
            source.sourceRef = actor.@ref;
            source.sourceName = actor.name;
            source.unrealLocation = actor.location;
            source.unrealRotation = actor.rotation;
            source.wrappedRotation = WrappedRotation(actor.rotation);
            source.rotEmitter = actor.rotEmitter;
            source.rotPerSecond = actor.rotPerSecond;
            source.sunAffect = actor.sunAffect;
            source.sunAffectSerialized = actor.sunAffectSerialized;
            source.drawScale = draw;
            source.unrealDrawScale3D = scale;
            source.translucentRenderPriority = actor.translucentRenderPriority;
            source.translucentRenderPrioritySerialized = actor.translucentRenderPrioritySerialized;
            source.nativeSizeScale = ApplyDrawScaleAsSetSizeScale ? draw : 1f;

            int groupsBefore = groups;
            if (actor.parts != null) {
                for (int partIndex = 0; partIndex < actor.parts.Count; partIndex++) {
                    EffectPartRow part = actor.parts[partIndex];
                    if (part == null) {
                        continue;
                    }
                    sourceParts++;
                    if (part.unresolvedExportedDefaults != null && part.unresolvedExportedDefaults.Length > 0) {
                        unresolvedDefaultParts++;
                    }
                    UcEmitterDefinition definition = part.definition;
                    if (definition == null) {
                        ResourceWarning(actor, part, "definition is missing");
                        resourceWarnings++;
                        continue;
                    }
                    string texture = definition.TextureReference ?? string.Empty;
                    int packageSeparator = texture.LastIndexOf('.');
                    string textureName = packageSeparator >= 0
                            ? texture.Substring(packageSeparator + 1) : texture;
                    if (string.Equals(textureName, "fx_m_t0089", StringComparison.OrdinalIgnoreCase)) {
                        // This additive smoke sheet has no confirmed original combine.
                        // Do not spawn its bright full-quad background on any season.
                        disabledFxMT0089Parts++;
                        continue;
                    }
                    if (ApplyDrawScaleAsSetSizeScale) {
                        ScaleParticleParameters(definition, draw);
                    }
                    CopyScaleKeys(part, definition);

                    if (IsDeFireSprite(definition)) {
                        var deFireObject = new GameObject("DeFire_" + definition.EmitterName);
                        deFireObject.layer = L2FxCompositorLayers.SkillEffect;
                        deFireObject.transform.SetParent(actorObject.transform, false);
                        PlaceDeFire(deFireObject, definition, ctx.Uu, partIndex);
                        ConfigureTimeWindow(deFireObject, definition);
                        deFireEmitterParts++;
                        groups++;
                        slots++;
                        continue;
                    }

                    bool adapted = !definition.HasInitialParticlesPerSecond && part.automaticInitialSpawning;
                    if (adapted) {
                        adaptedPps++;
                    }
                    int countPerSecond = CountPerSecond(definition, part.automaticInitialSpawning);
                    Mesh slotMesh = ResolveSlotMesh(ctx, definition);
                    if (definition.IsMeshClass && slotMesh == null) {
                        if (string.IsNullOrWhiteSpace(definition.StaticMeshReference)) {
                            // UNR contains configured MeshEmitters with no StaticMesh tag.
                            // They have no renderable geometry; do not report a missing resource.
                            emptyMeshParts++;
                        } else {
                            ResourceWarning(actor, part, "mesh unresolved: " + definition.StaticMeshReference);
                            resourceWarnings++;
                        }
                        continue;
                    }

                    List<Texture2D> textures = L2EffectGeneratorMaterialConfigurator.ResolveTextures(
                            definition, slotMesh);
                    if (textures.Count == 0) {
                        ResourceWarning(actor, part, "texture/material unresolved");
                        resourceWarnings++;
                        continue;
                    }
                    // L2 fixed-function combines the stored texel values directly.
                    // Map effects do not pass through skill-specific import overrides,
                    // so apply the same non-sRGB import rule to every resolved layer.
                    for (int i = 0; i < textures.Count; i++) {
                        L2EffectImportUtil.EnsureSrgbOff(textures[i]);
                    }
                    Shader shader = L2EffectGeneratorMaterialConfigurator.ResolveShader(definition.ClassName);
                    if (shader == null) {
                        ResourceWarning(actor, part, "shader unresolved: " + definition.ClassName);
                        resourceWarnings++;
                        continue;
                    }
                    Material[] materials = CreateMaterials(materialDir, actor, part, slotMesh, textures, shader, ctx.Uu);
                    if (materials == null || materials.Length == 0) {
                        ResourceWarning(actor, part, "material creation failed");
                        resourceWarnings++;
                        continue;
                    }

                    var partObject = new GameObject(string.IsNullOrEmpty(definition.EmitterName)
                            ? part.name : definition.EmitterName);
                    partObject.layer = L2FxCompositorLayers.SkillEffect;
                    partObject.transform.SetParent(actorObject.transform, false);
                    if (IsGiranChurchSymbol(definition)) {
                        partObject.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                        partObject.transform.localScale = Vector3.one * 0.4f;
                    }
                    Renderer[] renderers = CreateSlots(
                            partObject.transform, definition, slotMesh, materials);
                    ConfigureBeamStrip(partObject, definition, slotMesh);
                    ParticleGroupV2 group = partObject.AddComponent<ParticleGroupV2>();
                    ConfigureGroup(group, definition, part.automaticInitialSpawning,
                            countPerSecond, renderers);
                    ConfigureTimeWindow(partObject, definition);
                    groups++;
                    slots += renderers.Length;
                }
            }
            if (movableParent != null) {
                bootstrap.RegisterExternallyParentedEffects(actorObject.transform);
            }
            int eventCount = actor.l2GameEvents != null ? actor.l2GameEvents.Count : 0;
            int zoneStateCount = actor.zoneRenderStates != null ? actor.zoneRenderStates.Length : 0;
            if (eventCount > 0 || zoneStateCount > 0) {
                var bindings = new L2MapEventEffect.Binding[eventCount];
                for (int i = 0; i < bindings.Length; i++) {
                    bindings[i] = new L2MapEventEffect.Binding {
                        EventId = actor.l2GameEvents[i].eventId,
                        EventCmd = actor.l2GameEvents[i].eventCmd
                    };
                }
                actorObject.AddComponent<L2MapEventEffect>().Configure(bindings, actor.zoneRenderStates);
                foreach (EffectGameEventRow gameEvent in actor.l2GameEvents)
                {
                    if (!classicLobby || (gameEvent.eventCmd != 7 && gameEvent.eventCmd != 8))
                        continue;
                    // Classic lobby extensions are not LEC_Show/Play. The native generic
                    // trigger ignores them; the selected lobby profile owns their visibility.
                    var lobbyGroup = actorObject.AddComponent<L2LobbyEffectGroup>();
                    lobbyGroup.Configure(gameEvent.eventId, gameEvent.eventCmd, lobbyDirector);
                    lobbyGroups.Add(lobbyGroup);
                    break;
                }
            }
            if (groups != groupsBefore) {
                actors++;
            }
        }

        if (lobbyDirector != null) {
            lobbyDirector.Configure(lobbyGroups.ToArray());
        }
        Debug.Log("UNR Effects sourceActors=" + file.actors.Count + " sourceParts=" + sourceParts
                + " actors=" + actors + " parts=" + groups + " groups=" + groups
                + " slots=" + slots + " resourceWarnings=" + resourceWarnings
                + " emptyMeshParts=" + emptyMeshParts
                + " adaptedPps=" + adaptedPps + " unresolvedDefaultParts=" + unresolvedDefaultParts
                + " deFireEmitterParts=" + deFireEmitterParts
                + " disabledFxMT0089Parts=" + disabledFxMT0089Parts
                + " seasonGroup=" + (string.IsNullOrEmpty(seasonGroup) ? "none" : seasonGroup)
                + " seasonSkippedActors=" + seasonSkippedActors
                + " seasonSkippedParts=" + seasonSkippedParts
                + " nativeSetSizeScale=" + (ApplyDrawScaleAsSetSizeScale ? "DrawScale" : "off")
                + " attachedToMovables=" + attachedToMovables);
    }

    static Transform FindMovableParent(L2SquareContext ctx, EffectActorRow actor,
            L2LegacyMovableStaticMeshActor[] movables) {
        if (string.IsNullOrEmpty(actor.group)) {
            return null;
        }
        const float maxDistanceSquared = 256f * 256f;
        Transform best = null;
        float bestDistance = maxDistanceSquared;
        foreach (L2LegacyMovableStaticMeshActor movable in movables) {
            if (movable == null || movable.gameObject.scene != ctx.Scene
                    || !string.Equals(actor.group, movable.SourceGroup, StringComparison.Ordinal)) {
                continue;
            }
            float[] location = movable.UnrealLocation;
            if (location == null || location.Length < 3) {
                continue;
            }
            float x = actor.location[0] - location[0];
            float y = actor.location[1] - location[1];
            float z = actor.location[2] - location[2];
            float distance = x * x + y * y + z * z;
            if (distance <= bestDistance) {
                bestDistance = distance;
                best = movable.transform;
            }
        }
        return best;
    }

    // Exact UParticleEmitter::Scale(float) field set. In particular, the fixed
    // StartLocationOffset, acceleration, DrawScale3D and actor transform are not scaled.
    static void ScaleParticleParameters(UcEmitterDefinition definition, float scale) {
        ScaleVectorRange(ref definition.StartLocationRange, scale);
        ScaleVectorRange(ref definition.StartSizeRange, scale);
        ScaleVectorRange(ref definition.StartVelocityRange, scale);
        definition.MaxAbsVelocity *= scale;
        definition.StartLocationPolarRange.Z = ScaleRange(definition.StartLocationPolarRange.Z, scale);
    }

    static void ScaleVectorRange(ref UcVectorRange range, float scale) {
        range.X = ScaleRange(range.X, scale);
        range.Y = ScaleRange(range.Y, scale);
        range.Z = ScaleRange(range.Z, scale);
    }

    static UcRange ScaleRange(UcRange range, float scale) {
        return new UcRange(range.Min * scale, range.Max * scale);
    }

    static bool IsGiranChurchSymbol(UcEmitterDefinition definition) {
        return definition != null
            && string.Equals(
                definition.StaticMeshReference,
                "Giran_Village_S.Church.Giran_Church_Entrance01_Symbol",
                StringComparison.OrdinalIgnoreCase)
            && definition.CustomMaterials != null
            && definition.CustomMaterials.Exists(material =>
                string.Equals(
                    material,
                    "Giran_Village_T.Church.Giran_Church_T_03",
                    StringComparison.OrdinalIgnoreCase));
    }

    static bool IsDeFireSprite(UcEmitterDefinition definition) {
        if (!string.Equals(definition.ClassName, "SpriteEmitter", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(definition.TextureReference, "FX_E_T.Flameset.de_fire_0000",
                        StringComparison.OrdinalIgnoreCase)
                || definition.TextureAnimations == null) {
            return false;
        }
        foreach (UcTextureAnimation animation in definition.TextureAnimations) {
            if (animation != null && animation.Frames != null && animation.Frames.Count == 16
                    && string.Equals(animation.RootTextureReference, "FX_E_T.de_fire_0000",
                            StringComparison.OrdinalIgnoreCase)) {
                return true;
            }
        }
        return false;
    }

    static void PlaceDeFire(GameObject partObject, UcEmitterDefinition definition,
            float uu, int drawOrder) {
        const string flamePath = "Assets/Resources/Data/Effects/de_fire/de_fire.mat";
        const string hazePath = "Assets/Resources/Data/Effects/de_fire/de_fire_haze.mat";
        Material flame = AssetDatabase.LoadAssetAtPath<Material>(flamePath);
        Material haze = AssetDatabase.LoadAssetAtPath<Material>(hazePath);
        if (flame == null || flame.shader == null || flame.shader.name != "L2/Maps/DeFire"
                || flame.GetTexture("_FlameAtlas") == null || flame.GetTexture("_GlowTex") == null
                || haze == null || haze.shader == null || haze.shader.name != "L2/Maps/DeFireHaze"
                || haze.GetTexture("_MainTex") == null) {
            throw new InvalidOperationException("The three-texture DeFire materials are not ready for "
                    + definition.EmitterName);
        }

        // This authored emitter part is one stationary, looping flame. Replace only
        // its generic sprite, preserving the original quad diameter and UE offset.
        // The other emitter parts (sparks, smoke and glow) remain independent.
        float size = Math.Max(0.01f,
                (definition.StartSizeRange.X.Min + definition.StartSizeRange.X.Max) * 0.5f);
        partObject.transform.localPosition = new Vector3(
                definition.StartLocationOffset.y,
                definition.StartLocationOffset.z,
                definition.StartLocationOffset.x) / uu;
        partObject.transform.localScale = Vector3.one * (size / uu);
        MeshFilter filter = partObject.AddComponent<MeshFilter>();
        filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        MeshRenderer renderer = partObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = new[] { flame, haze };
        renderer.rendererPriority = drawOrder;
        renderer.sortingOrder = drawOrder;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        L2FxCompositorLayers.ApplySkillEffectLayer(partObject);
    }

    static void ConfigureTimeWindow(GameObject partObject, UcEmitterDefinition definition) {
        if (definition.WeatherRangeTime == null || definition.WeatherRangeTime.Count == 0) {
            return;
        }
        var windows = new L2MapEffectTimeWindow.Window[definition.WeatherRangeTime.Count];
        for (int i = 0; i < windows.Length; i++) {
            windows[i] = new L2MapEffectTimeWindow.Window {
                Min = definition.WeatherRangeTime[i].Min,
                Max = definition.WeatherRangeTime[i].Max
            };
        }
        partObject.AddComponent<L2MapEffectTimeWindow>().Configure(windows);
    }

    static void CopyScaleKeys(EffectPartRow part, UcEmitterDefinition definition) {
        definition.ColorScaleKeys.Clear();
        if (part.colorScaleKeys != null) {
            definition.ColorScaleKeys.AddRange(part.colorScaleKeys);
        }
        definition.SizeScaleKeys.Clear();
        if (part.sizeScaleKeys != null) {
            definition.SizeScaleKeys.AddRange(part.sizeScaleKeys);
        }
    }

    static int CountPerSecond(UcEmitterDefinition definition, bool automaticInitialSpawning) {
        // Automatic mode is computed in ParticleGroupV2 from MaxParticles and
        // lifetime center. InitialPPS belongs only to the non-automatic branch.
        return !automaticInitialSpawning && definition.HasInitialParticlesPerSecond
                ? Math.Max(0, definition.InitialParticlesPerSecond) : 0;
    }

    static Mesh ResolveSlotMesh(L2SquareContext ctx, UcEmitterDefinition definition) {
        if (definition.IsMeshClass) {
            // Map emitters retain the authored UE plane and pivot. The ground-plane
            // normalization is a skill-viewer heuristic and turns vertical signs flat.
            return string.IsNullOrWhiteSpace(definition.StaticMeshReference)
                    ? null : L2EffectGeneratorViewerImport.TryImportMesh(
                            definition.StaticMeshReference, normalizeGroundPlane: false,
                            mapCoordinates: true);
        }
        if (L2EffectGeneratorMaterialConfigurator.IsBeamEmitter(definition.ClassName)) {
            int points = Mathf.Clamp(definition.HighFrequencyPoints,
                    2, L2BeamEmitterStripBuilder.MaxSegments + 1);
            string directory = ctx.Dir + "/Effects/Meshes";
            L2EffectImportUtil.EnsureFolder(directory);
            string path = directory + "/L2BeamEmitterStrip_HF" + points + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) {
                mesh = L2BeamEmitterStripBuilder.Build(points, 1f, 1f, HideFlags.None);
                AssetDatabase.CreateAsset(mesh, path);
            }
            return mesh;
        }
        return Resources.GetBuiltinResource<Mesh>("Quad.fbx");
    }

    static void ConfigureBeamStrip(GameObject partObject, UcEmitterDefinition definition, Mesh mesh) {
        if (!L2EffectGeneratorMaterialConfigurator.IsBeamEmitter(definition.ClassName)) {
            return;
        }
        L2BeamStripMeshBuilder builder = partObject.AddComponent<L2BeamStripMeshBuilder>();
        var serialized = new SerializedObject(builder);
        serialized.FindProperty("_highFrequencyPoints").intValue = Mathf.Clamp(
                definition.HighFrequencyPoints, 2, L2BeamEmitterStripBuilder.MaxSegments + 1);
        serialized.FindProperty("_beamTextureUScale").floatValue = 1f;
        serialized.FindProperty("_beamTextureVScale").floatValue = 1f;
        serialized.FindProperty("_stripMesh").objectReferenceValue = mesh;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        builder.ApplyToFilters();
    }

    static Material[] CreateMaterials(string directory, EffectActorRow actor, EffectPartRow part,
            Mesh slotMesh, List<Texture2D> textures, Shader shader, float mapUu) {
        UcEmitterDefinition definition = part.definition;
        int count = definition.IsMeshClass && slotMesh != null
                ? Math.Max(1, slotMesh.subMeshCount) : 1;
        var materials = new Material[count];
        for (int i = 0; i < count; i++) {
            string suffix = i == 0 ? string.Empty : "_sub" + i;
            string name = actor.name + "_" + definition.EmitterName + suffix;
            string path = directory + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            Texture2D texture = textures[Math.Min(i, textures.Count - 1)];
            string status = L2EffectGeneratorMaterialConfigurator.Configure(
                    material, definition, slotMesh, texture, null, null, i);
            if (status.IndexOf("unresolved", StringComparison.OrdinalIgnoreCase) >= 0) {
                Debug.LogWarning("L2_MAP_EFFECT_RESOURCE " + actor.name + "/" + part.name + ": " + status);
                return null;
            }
            // Native deferred emitters draw higher TranslucentRenderPriority first.
            // Engine.Emitter's native default -1 retains queue 3000; larger values
            // use lower queues. BackToFront and source actor/part order follow it.
            material.renderQueue = Mathf.Clamp(
                    3000 - (actor.translucentRenderPriority + 1),
                    (int)RenderQueue.Transparent, 5000);
            if (definition.IsMeshClass && material.HasProperty("_L2FxMapCoordinates")) {
                material.SetFloat("_L2FxMapCoordinates", 1f);
                // PSK import stores raw vertices * 0.01. Native map emitters use
                // raw vertices * StartSize in map units, without skill calibration.
                material.SetFloat("_L2FxWorldCalibration", 1f / (mapUu * 0.01f));
            }
            if (L2EffectGeneratorMaterialConfigurator.IsBeamEmitter(definition.ClassName)) {
                // Map actor transforms already use UE(Y,Z,X). Beam geometry must use
                // the same basis and authored UU sizes, not the skill-viewer calibration.
                material.SetFloat("_L2FxMapCoordinates", 1f);
                material.SetFloat("_L2FxWorldCalibration", 1f);
            }
            materials[i] = material;
        }
        return materials;
    }

    static Renderer[] CreateSlots(Transform parent, UcEmitterDefinition definition,
            Mesh slotMesh, Material[] materials) {
        int count = Math.Max(1, definition.MaxParticles);
        string baseName = string.IsNullOrWhiteSpace(definition.ParticleSlotName)
                ? definition.EmitterName : definition.ParticleSlotName;
        var renderers = new Renderer[count];
        for (int i = 0; i < count; i++) {
            string name = i == 0 ? baseName : baseName + " (" + i + ")";
            var slot = new GameObject(name);
            slot.layer = L2FxCompositorLayers.SkillEffect;
            slot.transform.SetParent(parent, false);
            MeshFilter filter = slot.AddComponent<MeshFilter>();
            filter.sharedMesh = slotMesh;
            MeshRenderer renderer = slot.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            // Native deferred emitters sort by TranslucentRenderPriority, then by
            // native bounds-center distance back-to-front. The material queue carries
            // the priority; a synthetic actorRef rendererPriority would override depth.
            renderer.rendererPriority = 0;
            renderer.sortingOrder = 0;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderers[i] = renderer;
        }
        return renderers;
    }

    static void ConfigureGroup(ParticleGroupV2 group, UcEmitterDefinition definition,
            bool automaticInitialSpawning, int countPerSecond, Renderer[] renderers) {
        definition.ResolveLifetimeRange(out float minimum, out float maximum);
        float delay = definition.HasInitialDelayRange
                ? Math.Max(definition.InitialDelayMin, definition.InitialDelayMax) : 0f;
        float lifetime = Math.Max(0.01f, Math.Max(minimum, maximum));
        int maxCount = Math.Max(1, definition.MaxParticles);
        var serialized = new SerializedObject(group);
        SetInt(serialized, "_maxCount", maxCount);
        SetBool(serialized, "_automaticInitialSpawning", automaticInitialSpawning);
        SetFloat(serialized, "_automaticLifetimeCenter",
                Math.Max(0.01f, (minimum + maximum) * 0.5f));
        SetBool(serialized, "_cloneParticlesToMaxCount", maxCount > 1);
        SetInt(serialized, "_cloneParticleLimit", maxCount);
        SetBool(serialized, "_useGpuInstancing", maxCount > 1);
        SetInt(serialized, "_coordinateSystem", (int)definition.ResolveRuntimeCoordinateSystem());
        SetBool(serialized, "_isBurstSpawning", false);
        SetFloat(serialized, "_relativeWarmupTime",
                definition.HasRelativeWarmupTime ? definition.RelativeWarmupTime : 0f);
        SetFloat(serialized, "_warmupTicksPerSecond",
                definition.HasWarmupTicksPerSecond ? definition.WarmupTicksPerSecond : 0f);
        SetFloat(serialized, "_duration", lifetime + delay);
        SetBool(serialized, "_hasFixedDuration", true);
        SetBool(serialized, "_respawnDeadParticles", definition.RespawnDeadParticles);
        SetBool(serialized, "_steadyStart", automaticInitialSpawning && definition.RespawnDeadParticles);
        SetBool(serialized, "_hostOwnedEmission", true);
        SetBool(serialized, "_stretchParticleLifeToWindow", false);
        SetBool(serialized, "_compareLogEnabled", false);
        SetFloat(serialized, "_startDelay", delay);
        SetInt(serialized, "_countPerSecond", countPerSecond);
        SerializedProperty particles = serialized.FindProperty("_particles");
        particles.arraySize = renderers.Length;
        for (int i = 0; i < renderers.Length; i++) {
            particles.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static void ResourceWarning(EffectActorRow actor, EffectPartRow part, string reason) {
        Debug.LogWarning("L2_MAP_EFFECT_RESOURCE " + actor.name + "/" + part.name + ": " + reason);
    }

    static int[] WrappedRotation(int[] value) {
        var result = new int[3];
        for (int i = 0; i < result.Length; i++) {
            result[i] = value != null && value.Length > i ? value[i] & 65535 : 0;
        }
        return result;
    }

    static Quaternion Rotation(int[] value) {
        int[] wrapped = WrappedRotation(value);
        // High Elf's direction table indexes angles modulo 65536; retain the raw value separately.
        return Quaternion.Euler(-360f * wrapped[0] / 65536f,
                360f * wrapped[1] / 65536f, -360f * wrapped[2] / 65536f);
    }

    static void SetBool(SerializedObject serialized, string name, bool value) {
        serialized.FindProperty(name).boolValue = value;
    }

    static void SetInt(SerializedObject serialized, string name, int value) {
        serialized.FindProperty(name).intValue = value;
    }

    static void SetFloat(SerializedObject serialized, string name, float value) {
        serialized.FindProperty(name).floatValue = value;
    }
}
#endif
