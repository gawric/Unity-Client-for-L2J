#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Paints TerrainInfo layers onto Ground. Layer 0 is the opaque base.
/// Layers 1..10 are the AlphaMap overlays the terrain stack draws on top.
/// The material is the square's own Ground.mat, so the backup scene keeps its material.
/// </summary>
public static class L2SquareTerrainLayers {
    const int LastLayer = 10;

    [Serializable]
    class LayerFile {
        public float tileUu;
        public List<Layer> layers;
    }

    [Serializable]
    class Layer {
        public int index;
        public string texture;
        public string mask;
        public float u;
        public float v;
        public float panU;
        public float panV;
    }

    public static void Apply(L2SquareContext ctx, string dataFile) {
        LayerFile file = L2SquareBuilder.Read<LayerFile>(dataFile);
        if (file.layers == null || file.layers.Count == 0) {
            throw new InvalidOperationException(dataFile + " has no terrain layers");
        }
        Shader shader = Shader.Find(L2SquareMesh.TerrainShader);
        if (shader == null) {
            throw new InvalidOperationException("Shader not found: " + L2SquareMesh.TerrainShader);
        }

        string materialPath = ctx.Dir + "/Ground.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null) {
            material = new Material(shader);
            material.name = "Ground";
            AssetDatabase.CreateAsset(material, materialPath);
        }
        material.shader = shader;
        material.shaderKeywords = Array.Empty<string>();
        // terrainShadows, when present, is applied after this part.
        material.SetTexture("_L2SquareTerrainIntensity", null);
        material.SetVector("_L2SquareTerrainIntensityOrigin", Vector4.zero);
        if (material.HasProperty("_L2WorldUvPerTileUu")) {
            material.SetFloat("_L2WorldUvPerTileUu", file.tileUu > 0f ? file.tileUu : 128f);
        }
        if (material.HasProperty("_Cull")) {
            material.SetFloat("_Cull", 2f);
        }

        var used = new bool[LastLayer + 1];
        int masks = 0;
        foreach (Layer layer in file.layers) {
            if (layer == null) {
                continue;
            }
            if (layer.index < 0 || layer.index > LastLayer) {
                throw new InvalidOperationException(dataFile + ": unsupported terrain layer index "
                        + layer.index + "; supported range is 0.." + LastLayer);
            }
            Texture2D texture = LoadColor(layer.texture);
            material.SetTexture("_Layer_" + layer.index, texture);
            material.SetVector("_Layer_" + layer.index + "_UV", new Vector4(layer.u, layer.v, layer.panU, layer.panV));
            if (layer.index == 0) {
                material.SetTexture("_BaseMap", texture);
                material.mainTexture = texture;
            } else {
                Texture2D mask = LoadMask(layer.mask);
                material.SetTexture("_LayerMask_" + layer.index, mask);
                material.SetFloat("_Layer_" + layer.index + "_Enabled", 1f);
                masks++;
            }
            used[layer.index] = true;
        }
        for (int i = 1; i <= LastLayer; i++) {
            if (!used[i] && material.HasProperty("_Layer_" + i + "_Enabled")) {
                material.SetFloat("_Layer_" + i + "_Enabled", 0f);
            }
        }
        EditorUtility.SetDirty(material);

        GameObject ground = null;
        foreach (GameObject root in ctx.Scene.GetRootGameObjects()) {
            if (root.name == "Ground") {
                ground = root;
                break;
            }
        }
        if (ground == null) {
            throw new InvalidOperationException("Ground is missing from the square scene");
        }
        foreach (MeshRenderer renderer in ground.GetComponentsInChildren<MeshRenderer>(true)) {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            L2TerrainLayerStack.TryAttach(renderer);
            EditorUtility.SetDirty(renderer);
        }
        Debug.Log("Terrain layers=" + file.layers.Count + " masks=" + masks);
    }

    static Texture2D LoadColor(string path) {
        if (string.IsNullOrEmpty(path)) {
            throw new InvalidOperationException("Terrain layer has no color texture");
        }
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null) {
            throw new FileNotFoundException("Terrain color texture is missing", path);
        }
        return texture;
    }

    static Texture2D LoadMask(string path) {
        if (string.IsNullOrEmpty(path)) {
            throw new InvalidOperationException("Terrain overlay has no mask");
        }
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && (importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed)) {
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null) {
            throw new FileNotFoundException("Terrain mask is missing", path);
        }
        return texture;
    }
}
#endif
