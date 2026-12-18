#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Time-series evidence for the seven persistent Lobby01 background streams.</summary>
public static class L2LobbyPlayModeDiagnostics
{
    const string SessionKey = "L2.Lobby01.PlayModeDiagnostics.Active";
    static readonly float[] SampleTimes = { 0.5f, 1.5f, 3.5f, 4.5f, 8.5f };
    static readonly string[] ActorNames = {
        "Emitter167", "Emitter157", "Emitter168", "Emitter171",
        "Emitter172", "Emitter169", "Emitter173"
    };
    static readonly string[] EffectActorNames = { "Emitter98", "Emitter29", "Emitter111" };
    static readonly int StartTimeId = Shader.PropertyToID("_StartTime");
    static readonly int LifetimeRangeId = Shader.PropertyToID("_LifetimeRange");
    static readonly int OpacityRatioId = Shader.PropertyToID("_OpacityRatio");

    static bool _armed;
    static bool _running;
    static double _deadline;
    static float _startedAt;
    static int _nextSample;

    [InitializeOnLoadMethod]
    static void ResumeAfterDomainReload()
    {
        if (SessionState.GetBool(SessionKey, false))
            Arm();
    }

    /// <summary>CLI without -quit: -executeMethod L2LobbyPlayModeDiagnostics.RunFromArgs.</summary>
    public static void RunFromArgs()
    {
        SessionState.SetBool(SessionKey, true);
        Arm();
        EditorSceneManager.OpenScene(
            "Assets/Resources/Scenes/Lobby01.unity", OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    static void Arm()
    {
        if (_armed)
            return;
        _armed = true;
        _running = false;
        _deadline = EditorApplication.timeSinceStartup + 180.0;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += Update;
    }

    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredPlayMode)
            return;
        _running = true;
        _startedAt = Time.time;
        _nextSample = 0;
        try
        {
            Camera camera = Camera.main;
            Debug.Log("L2_LOBBY_PLAY_BEGIN time=" + F(Time.time)
                + " camera=" + (camera == null ? "none" : camera.name)
                + " clear=" + (camera == null ? "-" : camera.clearFlags.ToString())
                + " background=" + (camera == null ? "-" : camera.backgroundColor.ToString())
                + " skybox=" + (RenderSettings.skybox == null ? "none" : RenderSettings.skybox.name)
                + " controller=" + (CameraController.Instance == null ? "none" : CameraController.Instance.name));
            L2LocalSky localSky = UnityEngine.Object.FindAnyObjectByType<L2LocalSky>();
            Debug.Log("L2_LOBBY_PLAY_SKY active=" + (localSky != null && localSky.isActiveAndEnabled)
                + " zone=" + (localSky == null ? "-" : localSky.SourceZone)
                + " originUE=" + (localSky == null ? "-" : localSky.OriginUnreal.ToString())
                + " position=" + (localSky == null ? "-" : localSky.transform.position.ToString())
                + " passCamera=" + (localSky != null && L2LocalSky.IsActiveCamera(camera)));
            GameObject castle = GameObject.Find("CastleBsp");
            MeshRenderer renderer = castle == null ? null : castle.GetComponent<MeshRenderer>();
            Debug.Log("L2_LOBBY_PLAY_BSP active=" + (castle != null && castle.activeInHierarchy)
                + " bounds=" + (renderer == null ? "-" : renderer.bounds.ToString())
                + " materials=" + (renderer == null ? "-" : MaterialNames(renderer.sharedMaterials)));
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }
    }

    static void Update()
    {
        if (!_armed)
            return;
        if (EditorApplication.timeSinceStartup > _deadline)
        {
            Debug.LogError("L2_LOBBY_PLAY_TIMEOUT");
            Finish(1);
            return;
        }
        if (!_running || !EditorApplication.isPlaying)
            return;

        try
        {
            float elapsed = Time.time - _startedAt;
            while (_nextSample < SampleTimes.Length && elapsed >= SampleTimes[_nextSample])
            {
                Sample(SampleTimes[_nextSample], elapsed);
                _nextSample++;
            }
            if (elapsed >= 9.5f)
            {
                Debug.Log("L2_LOBBY_PLAY_END elapsed=" + F(elapsed));
                Finish(0);
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }
    }

    static void Sample(float requested, float elapsed)
    {
        GameObject root = GameObject.Find("UNR Effects");
        if (root == null)
            throw new InvalidOperationException("UNR Effects root is missing in Play Mode");
        foreach (string actorName in ActorNames)
        {
            Transform actor = root.transform.Find(actorName);
            if (actor == null)
                throw new InvalidOperationException("Missing " + actorName);
            ParticleGroupV2 group = actor.GetComponentInChildren<ParticleGroupV2>(true);
            if (group == null)
                throw new InvalidOperationException(actorName + " has no ParticleGroupV2");
            bool hasActive = group.TryGetActiveParticleSpawnTime(0, out float particleStart);
            Renderer renderer = group.GetComponentInChildren<Renderer>(true);
            if (renderer == null)
                throw new InvalidOperationException(actorName + " has no Renderer");

            Material material = renderer.material;
            if (_nextSample == 0)
                LogGeometry(actorName, group, renderer, material);
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            float instanceStart = material != null && material.HasProperty(StartTimeId)
                ? material.GetFloat(StartTimeId) : float.NaN;
            float blockStart = block.GetFloat(StartTimeId);
            Vector4 life = material != null && material.HasProperty(LifetimeRangeId)
                ? material.GetVector(LifetimeRangeId) : Vector4.zero;
            float opacity = material != null && material.HasProperty(OpacityRatioId)
                ? material.GetFloat(OpacityRatioId) : float.NaN;
            Debug.Log("L2_LOBBY_SAMPLE t=" + requested.ToString("0.0")
                + " actual=" + F(elapsed)
                + " actor=" + actorName
                + " actorActive=" + actor.gameObject.activeInHierarchy
                + " groupEnabled=" + group.isActiveAndEnabled
                + " visible=" + group.EffectiveStreamVisible
                + " mapVisible=" + group.MapStateVisible
                + " spawned=" + group.SpawnedTotal
                + " active=" + hasActive
                + " particleStart=" + F(particleStart)
                + " goActive=" + renderer.gameObject.activeInHierarchy
                + " rendererEnabled=" + renderer.enabled
                + " isVisible=" + renderer.isVisible
                + " start=" + F(instanceStart)
                + " blockStart=" + F(blockStart)
                + " shaderAge=" + F(Time.time - instanceStart)
                + " life=" + life
                + " opacity=" + F(opacity));
        }
        foreach (string actorName in EffectActorNames)
            DumpClassEffect(root, actorName, requested, elapsed, _nextSample == 0);
        CaptureFrame(requested);
    }

    static void DumpClassEffect(GameObject root, string actorName,
            float requested, float elapsed, bool logGeometry)
    {
        Transform actor = root.transform.Find(actorName);
        if (actor == null)
            throw new InvalidOperationException("Missing class effect " + actorName);
        L2LobbyEffectGroup lobbyGroup = actor.GetComponent<L2LobbyEffectGroup>();
        ParticleGroupV2[] groups = actor.GetComponentsInChildren<ParticleGroupV2>(true);
        Debug.Log("L2_LOBBY_CLASS_ACTOR t=" + requested.ToString("0.0")
            + " actor=" + actorName
            + " event=" + (lobbyGroup == null ? -1 : lobbyGroup.EventId)
            + " activeSelf=" + actor.gameObject.activeSelf
            + " active=" + actor.gameObject.activeInHierarchy
            + " groups=" + groups.Length
            + " position=" + V(actor.position)
            + " rotation=" + V(actor.eulerAngles)
            + " scale=" + V(actor.lossyScale));
        foreach (ParticleGroupV2 group in groups)
        {
            Renderer renderer = group.GetComponentInChildren<Renderer>(true);
            Material[] gpuMaterials = group.GpuMaterials;
            Material material = gpuMaterials != null && gpuMaterials.Length > 0
                ? gpuMaterials[0] : renderer == null ? null : renderer.sharedMaterial;
            bool hasActive = group.TryGetActiveParticleSpawnTime(0, out float particleStart);
            Debug.Log("L2_LOBBY_CLASS_PART actual=" + F(elapsed)
                + " actor=" + actorName
                + " part=" + group.name
                + " gpu=" + group.IsGpuDraw
                + " gpuMaterials=" + (gpuMaterials == null ? 0 : gpuMaterials.Length)
                + " enabled=" + group.isActiveAndEnabled
                + " visible=" + group.EffectiveStreamVisible
                + " mapVisible=" + group.MapStateVisible
                + " spawned=" + group.SpawnedTotal
                + " active=" + hasActive
                + " particleStart=" + F(particleStart)
                + " rendererActive=" + (renderer != null && renderer.gameObject.activeInHierarchy)
                + " rendererEnabled=" + (renderer != null && renderer.enabled)
                + " isVisible=" + (renderer != null && renderer.isVisible)
                + " texture=" + (material == null || material.GetTexture("_MainTex") == null
                    ? "none" : material.GetTexture("_MainTex").name)
                + " bounds=" + (renderer == null ? "-" : renderer.bounds.ToString()));
            if (!logGeometry || renderer == null)
                continue;
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            Mesh mesh = filter == null ? null : filter.sharedMesh;
            Debug.Log("L2_LOBBY_CLASS_GEOMETRY actor=" + actorName
                + " part=" + group.name
                + " position=" + V(renderer.transform.position)
                + " rotation=" + V(renderer.transform.eulerAngles)
                + " lossyScale=" + V(renderer.transform.lossyScale)
                + " localToWorld=" + renderer.localToWorldMatrix
                + " mesh=" + (mesh == null ? "none" : mesh.name)
                + " vertices=" + (mesh == null ? 0 : mesh.vertexCount)
                + " shader=" + (material == null ? "none" : material.shader.name)
                + " queue=" + (material == null ? 0 : material.renderQueue)
                + " blend=" + (material == null ? "-" : F(material.GetFloat("_SrcBlend"))
                    + "/" + F(material.GetFloat("_DstBlend")))
                + " ztest=" + (material == null ? "-" : F(material.GetFloat("_ZTest")))
                + " cull=" + (material == null ? "-" : F(material.GetFloat("_Cull"))));
            DumpEffectMaterial(actorName, group.name, material);
            if (gpuMaterials != null)
            {
                for (int i = 1; i < Math.Min(3, gpuMaterials.Length); i++)
                    DumpEffectMaterial(actorName, group.name + "[" + i + "]", gpuMaterials[i]);
            }
        }
    }

    static void DumpEffectMaterial(string actorName, string partName, Material material)
    {
        if (material == null)
            return;
        string[] vectorNames = {
            "_SizeRange", "_SizeRangeXUc", "_SizeRangeYUc", "_SizeRangeZUc",
            "_StartSizeRangeXUc", "_StartSizeRangeYUc", "_StartSizeRangeZUc",
            "_StartVelocityRangeXUc", "_StartVelocityRangeYUc", "_StartVelocityRangeZUc",
            "_StartLocationRangeXUc", "_StartLocationRangeYUc", "_StartLocationRangeZUc",
            "_StartLocationOffsetUc", "_PolarThetaRangeUc", "_PolarPhiRangeUc",
            "_PolarRadiusRangeUc", "_AccelerationUc", "_LifetimeRange", "_InitialDelayRange",
            "_SizeKey0", "_SizeKey1", "_SizeKey2", "_SizeKey3", "_SizeKey4"
        };
        string[] floatNames = {
            "_StartTime", "_SpawnDeltaTime", "_OrientationMode", "_SizeMode", "_UseSizeScale",
            "_SizeScaleRepeats", "_SizeScaleCount", "_UseRegularSizeScale", "_SpawnMode",
            "_MotionMode", "_FullTlsShape", "_HeLocationShape", "_L2FxWorldCalibration",
            "_L2FxMapCoordinates", "_CoordinateSystem", "_VertMeshAnimEnable",
            "_VertMeshFrameCount", "_VertMeshSeqRate"
        };
        var text = new StringBuilder("L2_LOBBY_RUNTIME_MATERIAL actor=")
            .Append(actorName).Append(" part=").Append(partName)
            .Append(" material=").Append(material.name);
        foreach (string name in vectorNames)
        {
            if (material.HasProperty(name))
                text.Append(' ').Append(name).Append('=')
                    .Append(material.GetVector(name).ToString("G9", CultureInfo.InvariantCulture));
        }
        foreach (string name in floatNames)
        {
            if (material.HasProperty(name))
                text.Append(' ').Append(name).Append('=').Append(F(material.GetFloat(name)));
        }
        Debug.Log(text.ToString());
    }

    static void CaptureFrame(float requested)
    {
        string directory = Environment.GetEnvironmentVariable("L2_LOBBY_CAPTURE_DIR");
        if (string.IsNullOrWhiteSpace(directory))
            return;
        Camera camera = Camera.main;
        if (camera == null)
            throw new InvalidOperationException("Cannot capture without the main camera");
        Directory.CreateDirectory(directory);
        RenderTexture target = RenderTexture.GetTemporary(1280, 720, 24,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Texture2D image = null;
        RenderTexture previousActive = RenderTexture.active;
        float previousAspect = camera.aspect;
        L2LobbyCamera lobbyCamera = camera.GetComponent<L2LobbyCamera>();
        try
        {
            camera.aspect = (float)target.width / target.height;
            if (lobbyCamera != null)
                lobbyCamera.RefreshProjection();
            Debug.Log("L2_LOBBY_CAPTURE_CAMERA aspect=" + F(camera.aspect)
                + " target=" + target.width + "x" + target.height
                + " m00=" + F(camera.projectionMatrix.m00)
                + " m11=" + F(camera.projectionMatrix.m11));
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            if (!RenderPipeline.SupportsRenderRequest(camera, request))
                throw new NotSupportedException("URP SingleCameraRequest is not supported");
            RenderPipeline.SubmitRenderRequest(camera, request);
            image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            image.Apply();
            string path = Path.Combine(directory,
                "frame-" + requested.ToString("0.0", CultureInfo.InvariantCulture) + ".png");
            File.WriteAllBytes(path, image.EncodeToPNG());
            Debug.Log("L2_LOBBY_CAPTURE time=" + requested.ToString("0.0") + " path=" + path);
        }
        finally
        {
            RenderTexture.active = previousActive;
            if (image != null)
                UnityEngine.Object.DestroyImmediate(image);
            camera.aspect = previousAspect;
            if (lobbyCamera != null)
                lobbyCamera.RefreshProjection();
            RenderTexture.ReleaseTemporary(target);
        }
    }

    static void LogGeometry(string actorName, ParticleGroupV2 group,
            Renderer renderer, Material material)
    {
        Camera camera = Camera.main;
        if (camera == null)
            throw new InvalidOperationException("Main camera is missing during geometry diagnostics");
        Debug.Log("L2_LOBBY_CAMERA name=" + camera.name
            + " position=" + V(camera.transform.position)
            + " rotation=" + V(camera.transform.eulerAngles)
            + " fov=" + F(camera.fieldOfView)
            + " aspect=" + F(camera.aspect)
            + " near=" + F(camera.nearClipPlane)
            + " far=" + F(camera.farClipPlane)
            + " rect=" + camera.rect
            + " target=" + (camera.targetTexture == null ? "screen" : camera.targetTexture.name)
            + " mask=" + camera.cullingMask
            + " screen=" + Screen.width + "x" + Screen.height
            + " pixelRect=" + camera.pixelRect
            + " projection=" + camera.projectionMatrix
            + " gpuProjection=" + GL.GetGPUProjectionMatrix(camera.projectionMatrix, false));
        foreach (Camera sceneCamera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            Debug.Log("L2_LOBBY_SCENE_CAMERA name=" + sceneCamera.name
                + " enabled=" + sceneCamera.isActiveAndEnabled
                + " depth=" + F(sceneCamera.depth)
                + " mask=" + sceneCamera.cullingMask
                + " target=" + (sceneCamera.targetTexture == null ? "screen" : sceneCamera.targetTexture.name));
        }

        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        Mesh mesh = filter == null ? null : filter.sharedMesh;
        if (mesh == null)
            throw new InvalidOperationException(actorName + " has no MeshFilter/sharedMesh");
        if (material == null)
            throw new InvalidOperationException(actorName + " has no runtime material");
        Vector3 sizeX = material.GetVector("_StartSizeRangeXUc");
        Vector3 sizeY = material.GetVector("_StartSizeRangeYUc");
        Vector3 sizeZ = material.GetVector("_StartSizeRangeZUc");
        float calibration = material.GetFloat("_L2FxWorldCalibration");
        Vector3 meshScale = Vector3.Scale(new Vector3(sizeY.x, sizeZ.x, sizeX.x),
            Vector3.one * calibration);
        Debug.Log("L2_LOBBY_GEOMETRY actor=" + actorName
            + " gpu=" + group.IsGpuDraw
            + " mesh=" + mesh.name
            + " vertices=" + mesh.vertexCount
            + " subMeshes=" + mesh.subMeshCount
            + " localToWorld=" + renderer.localToWorldMatrix
            + " lossyScale=" + V(renderer.transform.lossyScale)
            + " priority=" + renderer.rendererPriority
            + " sortingOrder=" + renderer.sortingOrder
            + " bounds=" + renderer.bounds
            + " sortDistance=" + F((renderer.bounds.center - camera.transform.position).sqrMagnitude)
            + " layer=" + renderer.gameObject.layer
            + " shader=" + material.shader.name
            + " texture=" + (material.GetTexture("_MainTex") == null ? "none" : material.GetTexture("_MainTex").name)
            + " queue=" + material.renderQueue
            + " blend=" + F(material.GetFloat("_SrcBlend")) + "/" + F(material.GetFloat("_DstBlend"))
            + " zwrite=" + F(material.GetFloat("_ZWrite"))
            + " cull=" + F(material.GetFloat("_Cull"))
            + " sizeMode=" + F(material.GetFloat("_SizeMode"))
            + " spawnMode=" + F(material.GetFloat("_SpawnMode"))
            + " transformMode=" + F(material.GetFloat("_TransformMode"))
            + " mapCoordinates=" + F(material.GetFloat("_L2FxMapCoordinates"))
            + " calibration=" + F(calibration)
            + " sizeX=" + V(sizeX)
            + " sizeY=" + V(sizeY)
            + " sizeZ=" + V(sizeZ)
            + " meshScale=" + V(meshScale)
            + " opacity=" + F(material.GetFloat("_Opacity"))
            + " opacityRatio=" + F(material.GetFloat("_OpacityRatio"))
            + " textureFactor=" + material.GetColor("_TextureFactor")
            + " color0=" + material.GetColor("_ColorKey0")
            + " alphaClip=" + F(material.GetFloat("_AlphaClipThreshold"))
            + " ztest=" + F(material.GetFloat("_ZTest"))
            + " ignoreAlpha=" + F(material.GetFloat("_IgnoreMainTexAlpha"))
            + " rgbBoost=" + F(material.GetFloat("_RgbBoost"))
            + " textureContrast=" + F(material.GetFloat("_TextureContrast"))
            + " textureFloor=" + F(material.GetFloat("_TextureFloor"))
            + " mainST=" + material.GetVector("_MainTex_ST")
            + " secondTex=" + material.IsKeywordEnabled("_USE_SECOND_TEX")
            + " imported=" + DescribeImportedTexture(material.GetTexture("_MainTex")));

        Matrix4x4 worldToClip = camera.projectionMatrix * camera.worldToCameraMatrix;
        Vector3[] vertices = mesh.vertices;
        Vector2[] uv = mesh.uv;
        for (int i = 0; i < Math.Min(4, vertices.Length); i++)
        {
            Vector3 local = Vector3.Scale(vertices[i], meshScale);
            Vector3 world = renderer.transform.TransformPoint(local);
            Vector4 clip = worldToClip * new Vector4(world.x, world.y, world.z, 1f);
            Vector2 ndc = Math.Abs(clip.w) > 1e-8f
                ? new Vector2(clip.x / clip.w, clip.y / clip.w) : Vector2.zero;
            Debug.Log("L2_LOBBY_VERTEX actor=" + actorName
                + " index=" + i
                + " mesh=" + V(vertices[i])
                + " uv=" + (uv.Length > i ? V(uv[i]) : "none")
                + " local=" + V(local)
                + " world=" + V(world)
                + " clip=" + clip.ToString("G9")
                + " ndc=" + V(ndc));
        }
    }

    static string DescribeImportedTexture(Texture texture)
    {
        if (texture == null)
            return "none";
        string path = AssetDatabase.GetAssetPath(texture);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        return "path=" + path + " size=" + texture.width + "x" + texture.height
            + " format=" + texture.graphicsFormat
            + " importer=" + (importer == null ? "none"
                : "alphaSource=" + importer.alphaSource
                + " alphaTransparency=" + importer.alphaIsTransparency
                + " srgb=" + importer.sRGBTexture
                + " mipmaps=" + importer.mipmapEnabled
                + " compression=" + importer.textureCompression);
    }

    static string MaterialNames(Material[] materials)
    {
        if (materials == null)
            return "none";
        var names = new StringBuilder();
        foreach (Material material in materials)
        {
            if (names.Length > 0)
                names.Append(",");
            names.Append(material == null ? "null" : material.name);
        }
        return names.ToString();
    }

    static string F(float value)
    {
        return float.IsNaN(value) ? "NaN" : value.ToString("G9", CultureInfo.InvariantCulture);
    }

    static string V(Vector3 value)
    {
        return "(" + F(value.x) + "," + F(value.y) + "," + F(value.z) + ")";
    }

    static string V(Vector2 value)
    {
        return "(" + F(value.x) + "," + F(value.y) + ")";
    }

    static void Finish(int exitCode)
    {
        SessionState.SetBool(SessionKey, false);
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.update -= Update;
        _armed = false;
        EditorApplication.Exit(exitCode);
    }
}
#endif
