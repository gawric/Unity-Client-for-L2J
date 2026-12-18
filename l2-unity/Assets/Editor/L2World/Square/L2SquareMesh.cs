#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// One mesh from triangles that are already Unity meters with UV.
/// BSP walls and brush floors both arrive in this shape. The part decides the layer.
/// </summary>
public static class L2SquareMesh {
    [Serializable]
    class TriangleFile {
        public string kind;
        public string source;
        // Explicit lighting model from the exporter. Never infer it from the map id
        // or from whether the square looks like an interior.
        public string lighting;
        public float lightScale;
        public List<LightmapAtlas> atlases;
        public List<WaterMaterial> waterMaterials;
        public List<Triangle> triangles;
    }

    [Serializable]
    class LightmapAtlas {
        public int index;
        public int variant;
        public string file;
        public int width;
        public int height;
    }

    [Serializable]
    class WaterMaterial {
        public string renderKind;
        public string sourceMaterial;
        public string baseTextureReference;
        public string baseTexturePackage;
        public string baseTexture;
        public string oceanAtlas;
        public string[] oceanFrames;
        public float frameRate;
        public string outputBlending;
        public bool twoSided;
        public bool zWrite;
        public bool alphaTest;
        public int alphaRef;
        public bool modulateStaticLighting2X;
    }

    [Serializable]
    internal sealed class Triangle {
        public string texture;
        public string texturePackage;
        public int node = -1;
        public int waterMaterial = -1;
        public int lightmapTexture = -1;
        public int lightmapVariant = -1;
        public int polyFlags;
        public float[] a;
        public float[] b;
        public float[] c;
    }

    class MeshGroup {
        public string texture;
        public string textureDir;
        public int waterMaterial = -1;
        public int atlas = -1;
        public int variant = -1;
        public int flags;
        public readonly List<float> data = new List<float>();
    }

    public const string BspLightmapShader = "L2/World/BspLightmapModulate2X";

    public static void PlaceTriangles(
            L2SquareContext ctx, string dataFile, PartSettings settings,
            string defaultObject, string defaultLayer, bool twoSidedDefault) {
        TriangleFile file = L2SquareBuilder.Read<TriangleFile>(dataFile);
        if (file.triangles == null || file.triangles.Count == 0) {
            throw new InvalidOperationException(dataFile + " has no triangles");
        }
        string objectName = Name(settings.objectName, defaultObject);
        string layerName = Name(settings.layer, defaultLayer);
        bool twoSided = string.IsNullOrEmpty(settings.kind) ? twoSidedDefault : settings.twoSided;
        string textureDir = TextureDir(settings);
        bool levelModelBsp = file.source == "levelModel"
                && (file.kind == "floors" || file.kind == "bspWalls");
        bool savedBsp = levelModelBsp && file.lighting == "savedBeastBsp";
        if (levelModelBsp && !savedBsp) {
            // URP/Lit is not a valid fallback for original BSP lighting.
            throw new InvalidOperationException(dataFile
                    + " has unsupported levelModel lighting '" + file.lighting
                    + "'; expected 'savedBeastBsp' from BspLightmap export");
        }
        string materialDir = savedBsp
                ? ctx.Dir + (file.kind == "floors" ? "/Materials/Floors" : "/Materials/Walls")
                : MaterialDir(settings, ctx, textureDir);

        var groups = new List<MeshGroup>();
        var skyTriangles = new List<Triangle>();
        foreach (Triangle triangle in file.triangles) {
            if (triangle == null || string.IsNullOrEmpty(triangle.texture)) {
                continue;
            }
            if (ctx.SkyNodes.Contains(triangle.node)) {
                skyTriangles.Add(triangle);
                continue;
            }
            string triangleTextureDir = string.IsNullOrEmpty(triangle.texturePackage)
                    ? textureDir
                    : "Assets/Resources/Data/Textures/" + triangle.texturePackage + "/";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(triangleTextureDir + triangle.texture + ".png") == null) {
                throw new FileNotFoundException(
                        "Square texture is missing", triangleTextureDir + triangle.texture + ".png");
            }
            int waterMaterial = savedBsp ? triangle.waterMaterial : -1;
            if (waterMaterial >= 0) {
                if (file.waterMaterials == null || waterMaterial >= file.waterMaterials.Count
                        || file.waterMaterials[waterMaterial] == null
                        || file.waterMaterials[waterMaterial].renderKind != "bspOcean") {
                    throw new InvalidOperationException(dataFile
                            + " has an invalid BSP water material index " + waterMaterial);
                }
            }
            // BSP ambient drives ocean color. A saved lightmap is not an additional
            // water input, even when the source FBspNode happens to own one.
            int atlas = savedBsp && waterMaterial < 0 ? triangle.lightmapTexture : -1;
            int variant = savedBsp && waterMaterial < 0 ? triangle.lightmapVariant : -1;
            int flags = savedBsp ? triangle.polyFlags : 0;
            MeshGroup group = null;
            foreach (MeshGroup candidate in groups) {
                if (candidate.texture == triangle.texture && candidate.textureDir == triangleTextureDir
                        && candidate.waterMaterial == waterMaterial && candidate.atlas == atlas
                        && candidate.variant == variant && candidate.flags == flags) {
                    group = candidate;
                    break;
                }
            }
            if (group == null) {
                group = new MeshGroup();
                group.texture = triangle.texture;
                group.textureDir = triangleTextureDir;
                group.waterMaterial = waterMaterial;
                group.atlas = atlas;
                group.variant = variant;
                group.flags = flags;
                groups.Add(group);
            }
            Add(group.data, triangle.a);
            Add(group.data, triangle.b);
            Add(group.data, triangle.c);
        }

        if (groups.Count > 0) {
            Mesh mesh = Build(objectName, groups);
            string meshPath = ctx.Dir + "/" + objectName + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing == null) {
                AssetDatabase.CreateAsset(mesh, meshPath);
            } else {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                mesh = existing;
            }

            var materials = new Material[groups.Count];
            var lightmapBindings = new List<L2BspLightmapVariants.Binding>();
            for (int i = 0; i < groups.Count; i++) {
                MeshGroup group = groups[i];
                if (!savedBsp) {
                    materials[i] = Material(materialDir, group.texture, group.textureDir, twoSided);
                    continue;
                }
                if (group.waterMaterial >= 0) {
                    materials[i] = BspOceanMaterial(materialDir, group,
                            file.waterMaterials[group.waterMaterial]);
                    continue;
                }
                LightmapAtlas atlas = group.atlas >= 0
                        ? FindAtlas(file.atlases, group.atlas, group.variant, dataFile)
                        : null;
                string lightmapPath = atlas == null ? null : ctx.Dir + "/" + atlas.file;
                float lightScale = file.lightScale > 0f ? file.lightScale : 2f;
                Texture2D[] lightmapVariants;
                materials[i] = BspLightmapMaterial(
                        materialDir, group, group.textureDir, lightmapPath, file.atlases, ctx.Dir,
                        dataFile, twoSided, lightScale, out lightmapVariants);
                if (lightmapVariants.Length > 1) {
                    lightmapBindings.Add(new L2BspLightmapVariants.Binding {
                        material = materials[i],
                        variants = lightmapVariants
                    });
                }
            }
            GameObject root = Place(ctx.Scene, mesh, materials, objectName, layerName);
            if (lightmapBindings.Count > 0) {
                L2BspLightmapVariants.Configure(root, lightmapBindings);
            }
            Debug.Log(objectName + " tris=" + (file.triangles.Count - skyTriangles.Count)
                    + " skyTris=" + skyTriangles.Count + " submeshes=" + groups.Count
                    + (savedBsp ? " shader=" + BspLightmapShader : ""));
        }
        L2SquareLocalSky.PlaceTriangles(ctx, objectName, skyTriangles);
    }

    static void Add(List<float> group, float[] vertex) {
        if (vertex == null || vertex.Length < 5) {
            throw new InvalidOperationException("A square vertex needs x y z u v");
        }
        for (int i = 0; i < 5; i++) {
            group.Add(vertex[i]);
        }
        group.Add(vertex.Length >= 7 ? vertex[5] : 0f);
        group.Add(vertex.Length >= 7 ? vertex[6] : 0f);
    }

    static Mesh Build(string objectName, List<MeshGroup> groups) {
        var mesh = new Mesh();
        mesh.name = objectName;
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var lightUvs = new List<Vector2>();
        mesh.subMeshCount = groups.Count;
        var triangles = new List<int>[groups.Count];
        for (int s = 0; s < groups.Count; s++) {
            triangles[s] = new List<int>();
            List<float> data = groups[s].data;
            for (int i = 0; i + 6 < data.Count; i += 7) {
                int index = vertices.Count;
                vertices.Add(new Vector3(data[i], data[i + 1], data[i + 2]));
                uvs.Add(new Vector2(data[i + 3], data[i + 4]));
                lightUvs.Add(new Vector2(data[i + 5], data[i + 6]));
                triangles[s].Add(index);
            }
        }
        mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetUVs(1, lightUvs);
        for (int s = 0; s < groups.Count; s++) {
            mesh.SetTriangles(triangles[s], s);
        }
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static LightmapAtlas FindAtlas(List<LightmapAtlas> atlases, int index, int variant, string dataFile) {
        if (atlases != null) {
            foreach (LightmapAtlas atlas in atlases) {
                if (atlas != null && atlas.index == index && atlas.variant == variant) {
                    return atlas;
                }
            }
        }
        throw new InvalidOperationException(
                dataFile + " has no lightmap atlas " + index + " variant " + variant);
    }

    static Material BspLightmapMaterial(
            string materialDir, MeshGroup group, string textureDir, string lightmapPath,
            List<LightmapAtlas> atlasFiles, string mapDir, string dataFile,
            bool twoSided, float lightScale, out Texture2D[] lightmapVariants) {
        Texture2D diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(textureDir + group.texture + ".png");
        string suffix = group.atlas >= 0
                ? "__lm" + group.atlas + "_" + group.variant
                : "__unlit";
        string name = group.texture + suffix + "_" + group.flags.ToString("X8");
        Material material = Finish(materialDir, name, diffuse, BspLightmapShader, twoSided, false);
        material.SetFloat("_L2UseLightmap", group.atlas >= 0 ? 1f : 0f);
        material.SetFloat("_L2LightScale", lightScale);
        material.SetFloat("_AlphaClip", (group.flags & 0x2) != 0 ? 1f : 0f);
        material.SetFloat("_Cutoff", 0.5f);
        lightmapVariants = group.atlas >= 0
                ? LoadLightmapVariants(atlasFiles, group.atlas, mapDir, dataFile)
                : new Texture2D[0];
        if (lightmapPath != null && lightmapVariants.Length > 0) {
            material.SetTexture("_LightMap", lightmapVariants[0]);
        } else {
            material.SetTexture("_LightMap", null);
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    static Material BspOceanMaterial(string materialDir, MeshGroup group, WaterMaterial water) {
        if (water.outputBlending != "OB_Normal" || !water.modulateStaticLighting2X
                || water.oceanFrames == null || water.oceanFrames.Length != 20
                || Mathf.Abs(water.frameRate - 9f) > 0.001f
                || water.baseTexture != group.texture || water.baseTexturePackage + "/" != group.textureDir.Substring(
                        "Assets/Resources/Data/Textures/".Length)) {
            throw new InvalidOperationException("Unsupported BSP ocean profile: " + water.sourceMaterial);
        }
        string atlasPath = "Assets/Resources/Data/Textures/" + water.oceanAtlas;
        Texture2D atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);
        if (atlas == null) {
            throw new FileNotFoundException(
                    "The authored BSP ocean atlas is missing; do not substitute a static texture",
                    atlasPath);
        }
        Texture2D diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(
                group.textureDir + group.texture + ".png");
        string name = group.texture + "__bspOcean" + group.waterMaterial
                + "_" + group.flags.ToString("X8");
        Material material = Finish(materialDir, name, diffuse, WaterShader, water.twoSided, true);
        material.SetTexture("_WaterMap", atlas);
        material.SetTexture("_DetailMap", diffuse);
        material.SetTextureScale("_BaseMap", Vector2.one);
        material.SetTextureOffset("_BaseMap", Vector2.zero);
        material.SetTextureScale("_WaterMap", Vector2.one);
        material.SetTextureOffset("_WaterMap", Vector2.zero);
        material.SetTextureScale("_DetailMap", Vector2.one);
        material.SetTextureOffset("_DetailMap", Vector2.zero);
        material.SetFloat("_L2UseTexPanner", 0f);
        material.SetVector("_L2PanVector", Vector2.zero);
        material.SetTexture("_AnimNextFrames", null);
        material.SetFloat("_AnimNextFrameCount", 0f);
        material.SetFloat("_AnimNextFrameRate", 0f);
        material.SetFloat("_AnimNextOneTime", 0f);
        material.SetFloat("_L2Opacity", 1f);
        material.SetFloat("_L2ZWrite", water.zWrite ? 1f : 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_L2AdditiveFog", 0f);
        material.SetFloat("_Cutoff", water.alphaTest ? Mathf.Clamp01(water.alphaRef / 255f) : 0f);
        material.SetFloat("_L2HasSunMask", 0f);
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetOverrideTag("RenderType", "Transparent");
        material.enableInstancing = false;
        EditorUtility.SetDirty(material);
        return material;
    }

    static Texture2D[] LoadLightmapVariants(
            List<LightmapAtlas> atlasFiles, int atlasIndex, string mapDir, string dataFile) {
        var matches = new List<LightmapAtlas>();
        foreach (LightmapAtlas atlas in atlasFiles) {
            if (atlas != null && atlas.index == atlasIndex) {
                matches.Add(atlas);
            }
        }
        if (matches.Count == 0) {
            throw new InvalidOperationException(dataFile + " has no variants for atlas " + atlasIndex);
        }
        matches.Sort((a, b) => a.variant.CompareTo(b.variant));
        if (matches.Count > 1) {
            for (int i = 0; i < matches.Count; i++) {
                if (matches[i].variant != i
                        || matches[i].width != matches[0].width
                        || matches[i].height != matches[0].height) {
                    throw new InvalidOperationException(
                            dataFile + " has a non-contiguous or mismatched atlas variant set");
                }
            }
        }
        var textures = new Texture2D[matches.Count];
        for (int i = 0; i < matches.Count; i++) {
            textures[i] = PrepareLightmap(mapDir + "/" + matches[i].file);
        }
        return textures;
    }

    static Texture2D PrepareLightmap(string path) {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null) {
            bool changed = importer.sRGBTexture
                    || importer.mipmapEnabled
                    || importer.wrapMode != TextureWrapMode.Clamp
                    || importer.filterMode != FilterMode.Bilinear
                    || importer.textureCompression != TextureImporterCompression.Uncompressed;
            if (changed) {
                importer.sRGBTexture = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null) {
            throw new FileNotFoundException("Saved BSP lightmap is missing", path);
        }
        return texture;
    }

    static GameObject Place(Scene scene, Mesh mesh, Material[] materials, string objectName, string layerName) {
        GameObject root = new GameObject(objectName);
        SceneManager.MoveGameObjectToScene(root, scene);
        int layer = LayerMask.NameToLayer(layerName);
        root.layer = layer < 0 ? 0 : layer;
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = root.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        root.AddComponent<MeshCollider>().sharedMesh = mesh;
        return root;
    }

    public const string StaticMeshShader = "L2/World/StaticMeshModulate2X";
    public const string StaticMeshUnlitShader = "L2/World/StaticMeshUnlit";
    public const string TreeShader = "L2/World/TreeModulate2X";
    public const string TreeLeafShader = "L2/World/TreeLeafModulate2X";
    public const string WaterShader = "L2/World/WaterModulate2X";
    public const string TerrainShader = "L2/World/TerrainBaseModulate2X";

    public static Material Material(string materialDir, string name, string textureDir, bool twoSided) {
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(textureDir + name + ".png");
        return Finish(materialDir, name, texture, "Universal Render Pipeline/Lit", twoSided, false);
    }

    public static Material Modulate(string materialDir, string name, Texture2D texture) {
        return Modulate(materialDir, name, texture, false, false, false, 0.5f);
    }

    public static Material Modulate(
            string materialDir, string name, Texture2D texture, bool twoSided,
            bool transparent, bool alphaClip, float alphaCutoff,
            Texture2D opacityTexture = null, bool zWrite = true) {
        Material material = Finish(materialDir, name, texture, StaticMeshShader, twoSided, true);
        material.SetTexture("_OpacityTex", opacityTexture);
        material.SetFloat("_UseSeparateOpacity", opacityTexture == null ? 0f : 1f);
        material.SetFloat("_AlphaClip", alphaClip ? 1f : 0f);
        material.SetFloat("_Cutoff", Mathf.Clamp01(alphaCutoff));
        material.SetFloat("_L2AlphaBlend", transparent ? 1f : 0f);
        material.SetFloat("_SrcBlend", transparent
                ? (float)UnityEngine.Rendering.BlendMode.SrcAlpha
                : (float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_DstBlend", transparent
                ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha
                : (float)UnityEngine.Rendering.BlendMode.Zero);
        material.SetFloat("_ZWrite", transparent || !zWrite ? 0f : 1f);
        material.renderQueue = (int)(transparent
                ? RenderQueue.Transparent
                : alphaClip ? RenderQueue.AlphaTest : RenderQueue.Geometry);
        material.SetOverrideTag("RenderType", transparent
                ? "Transparent"
                : alphaClip ? "TransparentCutout" : "Opaque");
        material.enableInstancing = false;
        EditorUtility.SetDirty(material);
        return material;
    }

    public static Material StaticMeshUnlit(
            string materialDir, string name, Texture2D texture, Texture2D opacityTexture,
            bool twoSided, bool transparent, bool alphaClip, float alphaCutoff,
            float opacity, bool zWrite) {
        Material material = Finish(materialDir, name, texture, StaticMeshUnlitShader, twoSided, true);
        material.SetTexture("_OpacityTex", opacityTexture);
        material.SetFloat("_UseSeparateOpacity", opacityTexture == null ? 0f : 1f);
        material.SetFloat("_Opacity", Mathf.Clamp01(opacity));
        material.SetFloat("_AlphaClip", alphaClip ? 1f : 0f);
        material.SetFloat("_Cutoff", Mathf.Clamp01(alphaCutoff));
        material.SetFloat("_SrcBlend", transparent
                ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
        material.SetFloat("_DstBlend", transparent
                ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
        material.SetFloat("_ZWrite", zWrite ? 1f : 0f);
        material.SetFloat("_L2AdditiveFog", 0f);
        material.SetTextureScale("_BaseMap", Vector2.one);
        material.SetTextureOffset("_BaseMap", Vector2.zero);
        material.renderQueue = (int)(transparent
                ? RenderQueue.Transparent
                : alphaClip ? RenderQueue.AlphaTest : RenderQueue.Geometry);
        material.SetOverrideTag("RenderType", transparent
                ? "Transparent" : alphaClip ? "TransparentCutout" : "Opaque");
        material.enableInstancing = false;
        EditorUtility.SetDirty(material);
        return material;
    }

    public static Material StaticMeshSpecular(
            string materialDir, string name, Texture2D specular, Texture2D specularityMask,
            bool twoSided) {
        Material material = Finish(
                materialDir, name, specular, StaticMeshUnlitShader, twoSided, true);
        // FadeColor has no bitmap. Clear a previously reused asset explicitly.
        if (specular == null) {
            material.SetTexture("_BaseMap", null);
            material.SetTexture("_MainTex", null);
        }
        material.SetTexture("_OpacityTex", specularityMask);
        material.SetFloat("_UseSeparateOpacity", specularityMask == null ? 0f : 1f);
        material.SetFloat("_Opacity", 1f);
        material.SetFloat("_AlphaClip", 0f);
        material.SetFloat("_Cutoff", 0.5f);
        // UE2 uses ONE/ONE without SpecularityMask and SRCALPHA/ONE with it.
        material.SetFloat("_SrcBlend", (float)(specularityMask == null ? BlendMode.One : BlendMode.SrcAlpha));
        material.SetFloat("_DstBlend", (float)BlendMode.One);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_L2AdditiveFog", 1f);
        material.SetTextureScale("_BaseMap", Vector2.one);
        material.SetTextureOffset("_BaseMap", Vector2.zero);
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetOverrideTag("RenderType", "Transparent");
        material.enableInstancing = false;
        EditorUtility.SetDirty(material);
        return material;
    }

    public static Material Water(
            string materialDir, string name, Texture2D texture, bool twoSided,
            float panU, float panV, float opacity, bool zWrite, string outputBlending) {
        Material material = Finish(materialDir, name, texture, WaterShader, twoSided, true);
        material.SetFloat("_L2UseTexPanner", 1f);
        material.SetVector("_L2PanVector", new Vector2(panU, panV));
        material.SetTexture("_AnimNextFrames", null);
        material.SetFloat("_AnimNextFrameCount", 0f);
        material.SetFloat("_AnimNextFrameRate", 0f);
        material.SetFloat("_AnimNextOneTime", 0f);
        material.SetFloat("_L2Opacity", Mathf.Clamp01(opacity));
        material.SetFloat("_L2ZWrite", zWrite ? 1f : 0f);
        // D3DMaterialState.cpp OB_Brighten: ONE / INVSRCCOLOR and fog to black.
        bool brighten = outputBlending == "OB_Brighten";
        material.SetFloat("_SrcBlend", (float)(brighten ? BlendMode.One : BlendMode.SrcAlpha));
        material.SetFloat("_DstBlend", (float)(brighten
                ? BlendMode.OneMinusSrcColor : BlendMode.OneMinusSrcAlpha));
        material.SetFloat("_L2AdditiveFog", brighten ? 1f : 0f);
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetOverrideTag("RenderType", "Transparent");
        material.enableInstancing = false;
        EditorUtility.SetDirty(material);
        return material;
    }

    public static Material Tree(string materialDir, string name, Texture2D texture) {
        return Tree(materialDir, name, texture, name);
    }

    public static Material Tree(
            string materialDir, string assetName, Texture2D texture, string originalMaterialName) {
        bool leaf = originalMaterialName.IndexOf("leaf", StringComparison.OrdinalIgnoreCase) >= 0;
        return Tree(materialDir, assetName, texture, null, leaf, leaf, false, 0f, !leaf,
                originalMaterialName);
    }

    public static Material Tree(
            string materialDir, string assetName, Texture2D texture, Texture2D opacityTexture,
            bool twoSided, bool transparent, bool alphaClip, float alphaCutoff, bool zWrite,
            string originalMaterialName = "") {
        // Compatibility for format-4 data exported before Shader.AlphaTest was retained.
        bool legacyLeaf = !transparent && !alphaClip
                && originalMaterialName.IndexOf("leaf", StringComparison.OrdinalIgnoreCase) >= 0;
        bool leaf = transparent || legacyLeaf;
        Material material = Finish(
                materialDir, assetName, texture, leaf ? TreeLeafShader : TreeShader,
                twoSided || legacyLeaf, false);
        material.SetTexture("_OpacityTex", opacityTexture);
        material.SetFloat("_UseSeparateOpacity", opacityTexture == null ? 0f : 1f);
        material.SetFloat("_AlphaClip", alphaClip || leaf ? 1f : 0f);
        material.SetFloat("_Cutoff", Mathf.Clamp01(alphaCutoff));
        material.SetFloat("_ZWrite", leaf || !zWrite ? 0f : 1f);
        material.renderQueue = (int)(leaf
                ? RenderQueue.Transparent
                : alphaClip ? RenderQueue.AlphaTest : RenderQueue.Geometry);
        material.SetOverrideTag("RenderType", leaf
                ? "Transparent" : alphaClip ? "TransparentCutout" : "Opaque");
        material.enableInstancing = false;
        EditorUtility.SetDirty(material);
        return material;
    }

    public static void ApplyTerrain(L2SquareContext ctx) {
        Shader shader = Shader.Find(TerrainShader);
        if (shader == null) {
            throw new InvalidOperationException("Shader not found: " + TerrainShader);
        }
        string materialPath = ctx.Dir + "/Ground.mat";
        GameObject[] roots = ctx.Scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++) {
            if (roots[i].name != "Ground") {
                continue;
            }
            foreach (MeshRenderer renderer in roots[i].GetComponentsInChildren<MeshRenderer>()) {
                Material current = renderer.sharedMaterial;
                Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null) {
                    Texture baseTexture = BaseTexture(current);
                    material = new Material(shader);
                    material.name = "Ground";
                    if (baseTexture != null) {
                        material.SetTexture("_Layer_0", baseTexture);
                        material.SetTexture("_BaseMap", baseTexture);
                    }
                    AssetDatabase.CreateAsset(material, materialPath);
                }
                material.shader = shader;
                material.shaderKeywords = System.Array.Empty<string>();
                Texture texture = BaseTexture(material);
                if (texture == null) {
                    texture = BaseTexture(current);
                }
                if (texture != null) {
                    if (material.HasProperty("_Layer_0")) {
                        material.SetTexture("_Layer_0", texture);
                    }
                    if (material.HasProperty("_BaseMap")) {
                        material.SetTexture("_BaseMap", texture);
                    }
                    material.mainTexture = texture;
                }
                if (material.HasProperty("_Cull")) {
                    material.SetFloat("_Cull", 2f);
                }
                if (material.HasProperty("_L2WorldUvPerTileUu")) {
                    material.SetFloat("_L2WorldUvPerTileUu", 128f);
                }
                EditorUtility.SetDirty(material);
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                L2TerrainLayerStack.TryAttach(renderer);
                EditorUtility.SetDirty(renderer);
            }
        }
    }

    static Texture BaseTexture(Material material) {
        if (material == null) {
            return null;
        }
        if (material.HasProperty("_Layer_0")) {
            Texture texture = material.GetTexture("_Layer_0");
            if (texture != null) {
                return texture;
            }
        }
        if (material.HasProperty("_BaseMap")) {
            Texture texture = material.GetTexture("_BaseMap");
            if (texture != null) {
                return texture;
            }
        }
        return material.mainTexture;
    }

    static Material Finish(
            string materialDir, string name, Texture2D texture, string shaderName, bool twoSided, bool modulate) {
        Shader shader = Shader.Find(shaderName);
        if (shader == null) {
            throw new InvalidOperationException("Shader not found: " + shaderName);
        }
        EnsureFolder(materialDir);
        string path = materialDir + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) {
            material = new Material(shader);
            material.name = name;
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.shaderKeywords = System.Array.Empty<string>();
        if (texture != null) {
            if (material.HasProperty("_BaseMap")) {
                material.SetTexture("_BaseMap", texture);
            }
            if (material.HasProperty("_MainTex")) {
                material.SetTexture("_MainTex", texture);
            }
            material.mainTexture = texture;
        }
        if (material.HasProperty("_BaseColor")) {
            material.SetColor("_BaseColor", Color.white);
        }
        if (material.HasProperty("_Cull")) {
            material.SetFloat("_Cull", twoSided ? 0f : 2f);
        }
        if (modulate) {
            if (material.HasProperty("_L2FloorMode")) {
                material.SetFloat("_L2FloorMode", 0f);
            }
            if (material.HasProperty("_L2WorldUvPerTileUu")) {
                material.SetFloat("_L2WorldUvPerTileUu", 128f);
            }
            if (material.HasProperty("_L2InstanceColor")) {
                material.SetFloat("_L2InstanceColor", 0f);
            }
            if (material.HasProperty("_L2ActorDiffuse")) {
                material.SetFloat("_L2ActorDiffuse", 0f);
            }
            if (material.HasProperty("_L2ActorDiffuseColor")) {
                material.SetColor("_L2ActorDiffuseColor", Color.white);
            }
            if (material.HasProperty("_AlphaClip")) {
                material.SetFloat("_AlphaClip", 0f);
            }
            if (material.HasProperty("_Cutoff")) {
                material.SetFloat("_Cutoff", 0.5f);
            }
        } else {
            if (material.HasProperty("_Smoothness")) {
                material.SetFloat("_Smoothness", 0f);
            }
            if (material.HasProperty("_Metallic")) {
                material.SetFloat("_Metallic", 0f);
            }
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    public static void EnsureFolder(string assetFolder) {
        if (AssetDatabase.IsValidFolder(assetFolder)) {
            return;
        }
        string parent = PathParent(assetFolder);
        string leaf = assetFolder.Substring(parent.Length + 1);
        if (!AssetDatabase.IsValidFolder(parent)) {
            EnsureFolder(parent);
        }
        AssetDatabase.CreateFolder(parent, leaf);
    }

    static string PathParent(string path) {
        int slash = path.LastIndexOf('/');
        return slash < 0 ? "Assets" : path.Substring(0, slash);
    }

    public static string TextureDir(PartSettings settings) {
        string package = string.IsNullOrEmpty(settings.texturePackage) ? "" : settings.texturePackage;
        return "Assets/Resources/Data/Textures/" + package + "/";
    }

    public static string MaterialDir(PartSettings settings, L2SquareContext ctx, string textureDir) {
        if (!string.IsNullOrEmpty(settings.materialDir)) {
            return settings.materialDir.TrimEnd('/');
        }
        return textureDir.TrimEnd('/') + "/Materials";
    }

    public static string Name(string value, string fallback) {
        return string.IsNullOrEmpty(value) ? fallback : value;
    }

    public static float F(string text) {
        return float.Parse(text, CultureInfo.InvariantCulture);
    }
}
#endif
