#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class L2BspDiagnostics {
    [MenuItem("Tools/L2 World/Diagnose BSP 20_18")]
    public static void Dump20_18() {
        int exitCode = 0;
        try {
            const string scenePath = "Assets/Resources/Scenes/20_18.unity";
            Scene scene = EditorSceneManager.GetSceneByPath(scenePath);
            if (!scene.isLoaded) {
                scene = EditorSceneManager.OpenScene(scenePath,
                        Application.isBatchMode ? OpenSceneMode.Single : OpenSceneMode.Additive);
            }
            GameObject target = null;
            foreach (GameObject root in scene.GetRootGameObjects()) {
                if (root.name == "CastleFloors") {
                    target = root;
                    break;
                }
            }
            if (target == null) {
                throw new InvalidOperationException("CastleFloors not found");
            }
            MeshFilter filter = target.GetComponent<MeshFilter>();
            MeshRenderer renderer = target.GetComponent<MeshRenderer>();
            Mesh mesh = filter == null ? null : filter.sharedMesh;
            Debug.Log("BSP_DIAG object active=" + target.activeInHierarchy
                    + " layer=" + target.layer + " position=" + target.transform.position);
            Debug.Log("BSP_DIAG renderer enabled=" + renderer.enabled
                    + " visibleBounds=" + renderer.bounds);
            bool hidden = SceneVisibilityManager.instance.IsHidden(target);
            SceneView view = SceneView.lastActiveSceneView;
            Camera viewCamera = view == null ? null : view.camera;
            int cullingMask = viewCamera == null ? 0 : viewCamera.cullingMask;
            Debug.Log("BSP_DIAG sceneHidden=" + hidden
                    + " cameraMask=" + cullingMask
                    + " layerIncluded=" + ((cullingMask & (1 << target.layer)) != 0));
            if (view != null) {
                Debug.Log("BSP_DIAG frameResult=" + view.Frame(renderer.bounds, false));
            }
            Debug.Log("BSP_DIAG mesh=" + mesh + " vertices=" + mesh.vertexCount
                    + " triangles=" + (mesh.triangles.Length / 3)
                    + " submeshes=" + mesh.subMeshCount + " bounds=" + mesh.bounds
                    + " uv=" + mesh.uv.Length + " uv2=" + mesh.uv2.Length);
            Shader expected = Shader.Find("L2/World/BspLightmapModulate2X");
            Debug.Log("BSP_DIAG expectedShader=" + expected + " supported="
                    + expected.isSupported + " hasError=" + ShaderUtil.ShaderHasError(expected));
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) {
                Material material = materials[i];
                Shader shader = material.shader;
                Texture diffuse = material.GetTexture("_BaseMap");
                Texture lightmap = material.GetTexture("_LightMap");
                Debug.Log("BSP_DIAG material[" + i + "]=" + material.name
                        + " shader=" + shader.name + " supported=" + shader.isSupported
                        + " hasError=" + ShaderUtil.ShaderHasError(shader)
                        + " passes=" + material.passCount
                        + " useLm=" + material.GetFloat("_L2UseLightmap")
                        + " cull=" + material.GetFloat("_Cull")
                        + " diffuse=" + TextureInfo(diffuse)
                        + " lightmap=" + TextureInfo(lightmap));
            }
        } catch (Exception exception) {
            exitCode = 1;
            Debug.LogError(exception);
        } finally {
            if (Application.isBatchMode) {
                EditorApplication.Exit(exitCode);
            }
        }
    }

    static string TextureInfo(Texture texture) {
        return texture == null ? "null" : texture.name + " " + texture.width + "x" + texture.height;
    }
}
#endif
