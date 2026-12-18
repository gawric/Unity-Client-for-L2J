#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Checks the imported Classic lobby camera and map-local class effect gates.</summary>
public static class L2LobbyValidation
{
    [MenuItem("L2/Maps/Validate Lobby01 Character Select")]
    public static void ValidateOpenScene()
    {
        Validate();
        Debug.Log("L2_LOBBY_CHECK scenes=7 camera=Default_initial_Warp effects=64 backgroundLayers=7 localSkyTris=20 failures=0");
    }

    /// <summary>CLI: -executeMethod L2LobbyValidation.RunFromArgs</summary>
    public static void RunFromArgs()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Resources/Scenes/Lobby01.unity", OpenSceneMode.Single);
            ValidateOpenScene();
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    static void Validate()
    {
        L2LobbyCamera[] cameras = UnityEngine.Object.FindObjectsByType<L2LobbyCamera>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        Check(cameras.Length == 1, "Expected exactly one imported lobby camera");
        L2LobbyCamera lobbyCamera = cameras[0];
        Check(lobbyCamera.Scenes.Length == 7, "Expected seven SceneManager tracks");

        var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (L2LobbySceneData scene in lobbyCamera.Scenes)
            tags.Add(scene.tag);
        string[] required = {
            "LOGON_WARP", "Default_initial_Warp", "Default_Warp", "Dwarf_initial_Warp",
            "Dwarf_Warp", "Orc_initial_Warp", "Orc_Warp"
        };
        foreach (string tag in required)
            Check(tags.Contains(tag), "Missing SceneManager track " + tag);

        Vector3 expectedPosition = new Vector3(-239538.14f, -12694.75f, 150880.03f) / 52.5f;
        Check(Vector3.Distance(lobbyCamera.transform.position, expectedPosition) < 0.001f,
            "Wrong Default_initial_Warp position: " + lobbyCamera.transform.position);
        Quaternion expectedRotation = Quaternion.Euler(-1.8841552734375f, 103.16162109375f, 0f);
        Check(Quaternion.Angle(lobbyCamera.transform.rotation, expectedRotation) < 0.01f,
            "Wrong Default_initial_Warp rotation: " + lobbyCamera.transform.rotation.eulerAngles);
        Check(Mathf.Abs(lobbyCamera.AuthoredFov - 80f) < 0.001f,
            "Wrong horizontal FOV: " + lobbyCamera.AuthoredFov);

        Camera camera = lobbyCamera.GetComponent<Camera>();
        float tangent = Mathf.Tan(80f * Mathf.Deg2Rad * 0.5f);
        float xAspect = Mathf.Clamp(4f / (3f * camera.aspect), 0.2f, 1f);
        Check(Mathf.Abs(camera.projectionMatrix.m00 - xAspect / tangent) < 0.001f,
            "The UE2 horizontal projection was not applied");
        float previousAspect = camera.aspect;
        try
        {
            camera.aspect = 16f / 9f;
            lobbyCamera.RefreshProjection();
            Check(Mathf.Abs(camera.projectionMatrix.m00 - 1f / tangent) < 0.001f,
                "The native wide lobby must preserve the horizontal FOV. aspect=" + camera.aspect
                + " m00=" + camera.projectionMatrix.m00 + " expected=" + (1f / tangent)
                + " m11=" + camera.projectionMatrix.m11 + " pixelRect=" + camera.pixelRect);
            Check(Mathf.Abs(camera.projectionMatrix.m11 - (16f / 9f) / tangent) < 0.001f,
                "The native 16:9 lobby projection was clipped to legacy 4:3");
            // RenderDoc Back vertex 0: NDC=(-0.98391509, -0.55507370).
            // Unity world vertex is its measured counterpart in the original map basis.
            var world = new Vector3(-4514.31689f, -251.259003f, 2897.63135f);
            Vector3 view = camera.worldToCameraMatrix.MultiplyPoint(world);
            Vector2 ndc = new Vector2(
                camera.projectionMatrix.m00 * view.x / -view.z,
                camera.projectionMatrix.m11 * view.y / -view.z);
            Check(Vector2.Distance(ndc, new Vector2(-0.98391509f, -0.55507370f)) < 0.001f,
                "Native Back corner differs from RenderDoc: " + ndc);
        }
        finally
        {
            camera.aspect = previousAspect;
            lobbyCamera.RefreshProjection();
        }

        L2LobbyEffectDirector[] directors = UnityEngine.Object.FindObjectsByType<L2LobbyEffectDirector>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        Check(directors.Length == 1, "Expected exactly one lobby effect director");
        L2LobbyEffectDirector director = directors[0];
        Check(director.GroupCount == 64, "Expected 64 class/race emitter groups; director="
            + director.GroupCount);
        // All class actors start inactive. Batch FindObjectsByType can omit them even
        // with FindObjectsInactive.Include, while the director retains the exact UNR set.
        var serializedDirector = new SerializedObject(director);
        SerializedProperty serializedGroups = serializedDirector.FindProperty("_groups");
        var groups = new L2LobbyEffectGroup[serializedGroups.arraySize];
        for (int i = 0; i < groups.Length; i++)
        {
            groups[i] = serializedGroups.GetArrayElementAtIndex(i).objectReferenceValue
                as L2LobbyEffectGroup;
            Check(groups[i] != null, "Missing class/race emitter group at index " + i);
        }

        var background = new List<GameObject>();
        var backgroundStates = new List<bool>();
        foreach (L2MapEffectSource source in UnityEngine.Object.FindObjectsByType<L2MapEffectSource>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (source.GetComponent<L2LobbyEffectGroup>() != null)
                continue;
            background.Add(source.gameObject);
            backgroundStates.Add(source.gameObject.activeSelf);
        }
        Check(background.Count == 17, "Expected 17 non-class background emitters");
        ValidateBackgroundLayers();
        ValidateLocalSky(lobbyCamera);

        int previousEvent = director.SelectedEventId;
        director.ClearSelection();
        CheckGroups(director, groups, -1, -1);
        CheckBackground(background, backgroundStates);

        director.SelectEvent(18);
        CheckGroups(director, groups, -1, 18);
        CheckBackground(background, backgroundStates);
        director.SelectEvent(18);
        CheckGroups(director, groups, -1, 18);

        director.SelectEvent(3);
        CheckGroups(director, groups, 3, -1);
        CheckBackground(background, backgroundStates);

        // EventId 31 exists twice with different commands: High Elf 31:7 and
        // Dark Fighter 31:8. They must never become visible together.
        director.SelectEvents(31, -1);
        CheckGroups(director, groups, 31, -1);
        director.SelectEvents(-1, 31);
        CheckGroups(director, groups, -1, 31);
        director.SelectEvents(-1, 38);
        CheckGroups(director, groups, -1, 38);

        int[] previewShowEvents = { 0, 18, 31, 38, -1 };
        for (int variant = 1; variant <= 5; variant++)
        {
            director.SelectTestVariant(variant);
            CheckGroups(director, groups, variant == 5 ? 31 : -1, previewShowEvents[variant - 1]);
        }

        if (previousEvent >= 0)
            director.SelectEvent(previousEvent);
        else
            director.ClearSelection();
        CheckBackground(background, backgroundStates);
    }

    static void ValidateBackgroundLayers()
    {
        var expectedTextures = new Dictionary<string, string>
        {
            { "Emitter167", "Lobby_Back_01" },
            { "Emitter157", "Lobby_Middle_01" },
            { "Emitter169", "Lobby_Middle_02" },
            { "Emitter168", "Lobby_Middle_03" },
            { "Emitter171", "Lobby_Near_01" },
            { "Emitter172", "Lobby_River_01" },
            { "Emitter173", "Lobby_end_01" }
        };
        GameObject root = GameObject.Find("UNR Effects");
        Check(root != null, "Missing UNR Effects root");
        foreach (var expected in expectedTextures)
        {
            Transform actor = root.transform.Find(expected.Key);
            Check(actor != null, "Missing background layer " + expected.Key);
            L2MapEffectSource source = actor.GetComponent<L2MapEffectSource>();
            Check(source != null && source.translucentRenderPriority == -1,
                expected.Key + " lost the native Emitter render priority");
            ParticleGroupV2[] particleGroups = actor.GetComponentsInChildren<ParticleGroupV2>(true);
            Check(particleGroups.Length == 1,
                expected.Key + " must contain exactly one ParticleGroupV2");
            Transform part = particleGroups[0].transform;
            Check(Quaternion.Angle(part.localRotation, Quaternion.identity) < 0.01f,
                expected.Key + " must retain the authored actor rotation without a local patch");

            MeshFilter[] filters = part.GetComponentsInChildren<MeshFilter>(true);
            Check(filters.Length > 0, expected.Key + " has no background mesh");
            foreach (MeshFilter filter in filters)
            {
                Check(filter.sharedMesh != null && filter.sharedMesh.name.IndexOf(
                        "Lobby_plane_01", StringComparison.OrdinalIgnoreCase) >= 0,
                    expected.Key + " does not use Lobby_plane_01");
                if (filter.sharedMesh == null)
                    continue;
                Vector2[] uvs = filter.sharedMesh.uv;
                Vector3[] vertices = filter.sharedMesh.vertices;
                Check(uvs.Length == vertices.Length,
                    expected.Key + " mesh has no complete UV channel");
                for (int vertexIndex = 0; vertexIndex < vertices.Length; vertexIndex++)
                {
                    Vector3 vertex = vertices[vertexIndex];
                    Check(Mathf.Abs(vertex.z) < 0.0001f
                            && Mathf.Abs(Mathf.Abs(vertex.x) - 1f) < 0.0001f
                            && Mathf.Abs(Mathf.Abs(vertex.y) - 1f) < 0.0001f,
                        expected.Key + " mesh is not in the L2Unpacker UE(Y,Z,X) basis");
                    if (uvs.Length == vertices.Length)
                    {
                        // RenderDoc Lobby_plane_01: native USX UE(Y,Z)=(-100,-100)
                        // has UV(0,1). UModel PSKX stores that vertex with Y=+100;
                        // the map importer restores the sign, then flips D3D9 V for Unity.
                        float expectedU = (vertex.x + 1f) * 0.5f;
                        float expectedV = (vertex.y + 1f) * 0.5f;
                        Check(Mathf.Abs(uvs[vertexIndex].x - expectedU) < 0.0001f
                                && Mathf.Abs(uvs[vertexIndex].y - expectedV) < 0.0001f,
                            expected.Key + " must preserve native USX orientation and convert D3D9 UV"
                            + " index=" + vertexIndex
                            + " actual=" + uvs[vertexIndex]
                            + " vertex=" + vertex
                            + " expectedU=" + expectedU + " expectedV=" + expectedV
                            + " filter=" + filter.name
                            + " asset=" + AssetDatabase.GetAssetPath(filter.sharedMesh));
                    }
                }
            }

            Renderer[] renderers = part.GetComponentsInChildren<Renderer>(true);
            Check(renderers.Length > 0, expected.Key + " has no renderer");
            foreach (Renderer renderer in renderers)
            {
                Check(renderer.rendererPriority == 0 && renderer.sortingOrder == 0,
                    expected.Key + " must use native queue and back-to-front depth sorting");
                Check(renderer.sharedMaterials.Length > 0, expected.Key + " has no material");
                foreach (Material material in renderer.sharedMaterials)
                {
                    Check(material != null && material.GetTexture("_MainTex") != null
                            && material.GetTexture("_MainTex").name == expected.Value,
                        expected.Key + " must use " + expected.Value);
                    Check(material.HasProperty("_L2FxMapCoordinates")
                            && Mathf.Abs(material.GetFloat("_L2FxMapCoordinates") - 1f) < 0.001f,
                        expected.Key + " material must use the L2Unpacker map basis");
                    Check(material.HasProperty("_L2FxWorldCalibration")
                            && Mathf.Abs(material.GetFloat("_L2FxWorldCalibration") - 1f / (52.5f * 0.01f)) < 0.0001f,
                        expected.Key + " must use raw map-unit mesh scaling");
                    Check(material.renderQueue == (int)RenderQueue.Transparent,
                        expected.Key + " lost the native priority queue");
                    Check(Mathf.Abs(material.GetFloat("_AlphaClipThreshold") - 0.5f / 255f) < 0.000001f,
                        expected.Key + " must use native AlphaTest GREATER AlphaRef=0");
                    Check(material.GetFloat("_ZTest") == (float)CompareFunction.LessEqual,
                        expected.Key + " lost native ZTest=true");
                    float expectedZWrite = expected.Value == "Lobby_River_01" ? 1f : 0f;
                    Check(material.GetFloat("_ZWrite") == expectedZWrite,
                        expected.Key + " has incorrect DrawStyle depth write");
                }
            }
        }
    }

    static void ValidateLocalSky(L2LobbyCamera lobbyCamera)
    {
        GameObject root = GameObject.Find("LocalSky");
        Check(root != null, "Missing SkyZoneInfo LocalSky root");
        L2LocalSky sky = root.GetComponent<L2LocalSky>();
        Check(sky != null, "LocalSky has no runtime component");
        Check(sky.TargetCamera == lobbyCamera.GetComponent<Camera>(),
            "LocalSky must follow the imported lobby camera");
        Check(root.layer == LayerMask.NameToLayer("L2Sky"),
            "LocalSky must use the existing L2Sky render-pass layer");

        GameObject zoneRoot = GameObject.Find("ZoneEnvironments");
        L2ZoneEnvironment environment = zoneRoot == null ? null : zoneRoot.GetComponent<L2ZoneEnvironment>();
        Check(environment != null && environment.zoneFile != null, "Missing source zone environments");
        L2ZoneEnvironment.ZoneFile file = JsonUtility.FromJson<L2ZoneEnvironment.ZoneFile>(
            environment.zoneFile.text);
        L2ZoneEnvironment.ZoneRow source = null;
        foreach (L2ZoneEnvironment.ZoneRow zone in file.zones)
        {
            if (zone != null && zone.type == "SkyZoneInfo")
            {
                source = zone;
                break;
            }
        }
        Check(source != null && source.location != null && source.location.Length >= 3,
            "Missing serialized standalone-map SkyZoneInfo");
        Check(source.name == sky.SourceZone, "LocalSky is linked to the wrong source zone");
        Check(Vector3.Distance(new Vector3(source.location[0], source.location[1], source.location[2]),
                sky.OriginUnreal) < 0.001f, "LocalSky lost the authored SkyZoneInfo.Location");
        Vector3 expectedPosition = lobbyCamera.transform.position - new Vector3(
            source.location[1], source.location[2], source.location[0]) / file.uuPerMeter;
        Check(Vector3.Distance(root.transform.position, expectedPosition) < 0.001f,
            "LocalSky camera-relative origin is wrong: " + root.transform.position);

        var textures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int triangleCount = 0;
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            Check(filter.sharedMesh != null, "LocalSky contains an empty mesh");
            triangleCount += filter.sharedMesh.triangles.Length / 3;
            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            Check(renderer != null, "LocalSky mesh has no renderer");
            foreach (Material material in renderer.sharedMaterials)
            {
                Check(material != null && material.shader != null && material.shader.name == "L2/World/LocalSky",
                    "LocalSky must use the unlit far-plane shader");
                Texture texture = material.GetTexture("_BaseMap");
                Check(texture != null, "LocalSky material has no source texture");
                textures.Add(texture.name);
                bool translucent = texture.name == "WhiteRing";
                Check(material.renderQueue >= 3000, "LocalSky is outside the sky-pass queue");
                Check((material.GetFloat("_DstBlend") == (float)BlendMode.OneMinusSrcAlpha) == translucent,
                    texture.name + " has incorrect source alpha blending");
            }
        }
        Check(triangleCount == 20, "Expected all 20 SkyZoneInfo BSP triangles, got " + triangleCount);
        Check(textures.SetEquals(new[] { "WhiteChip", "WhiteRing", "tTog_FabricA_Mask_Com" }),
            "LocalSky source texture set is incomplete");

        CheckWorldTriangles("CastleBsp", 24);
        CheckWorldTriangles("CastleFloors", 12);
    }

    static void CheckWorldTriangles(string name, int expected)
    {
        GameObject world = GameObject.Find(name);
        Check(world != null, "Missing world mesh " + name);
        MeshFilter filter = world.GetComponent<MeshFilter>();
        Check(filter != null && filter.sharedMesh != null, name + " has no world mesh");
        int actual = filter.sharedMesh.triangles.Length / 3;
        Check(actual == expected, name + " must exclude sky triangles: expected=" + expected + " actual=" + actual);
        MeshRenderer renderer = world.GetComponent<MeshRenderer>();
        foreach (Material material in renderer.sharedMaterials)
        {
            Check(material == null || material.mainTexture == null || (
                    material.mainTexture.name != "WhiteChip"
                    && material.mainTexture.name != "WhiteRing"
                    && material.mainTexture.name != "tTog_FabricA_Mask_Com"),
                name + " still contains a sky material");
        }
    }

    static void CheckGroups(
        L2LobbyEffectDirector director,
        L2LobbyEffectGroup[] groups,
        int selectedPlayEvent,
        int selectedShowEvent)
    {
        bool hasSelection = selectedPlayEvent >= 0 || selectedShowEvent >= 0;
        foreach (L2LobbyEffectGroup group in groups)
        {
            bool expected;
            if (!hasSelection && director.CapturedTestEventId >= 0)
            {
                expected = group.EventId == director.CapturedTestEventId
                    && group.EventCmd == director.CapturedTestEventCmd;
            }
            else
            {
                expected = (group.EventCmd == 7 && group.EventId == selectedPlayEvent)
                    || (group.EventCmd == 8 && group.EventId == selectedShowEvent);
            }
            Check(group.gameObject.activeSelf == expected,
                group.name + " has wrong visibility for play=" + selectedPlayEvent
                + " show=" + selectedShowEvent + " command=" + group.EventCmd);
        }
    }

    static void CheckBackground(List<GameObject> background, List<bool> states)
    {
        for (int i = 0; i < background.Count; i++)
            Check(background[i].activeSelf == states[i],
                background[i].name + " changed with the class effect selection");
    }

    static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
#endif
