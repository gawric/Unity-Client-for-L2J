#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Builds BSP sections belonging to an authored SkyZoneInfo as local sky.</summary>
public static class L2SquareLocalSky
{
    [Serializable]
    sealed class NodeFile
    {
        public List<NodeRow> nodes;
    }

    [Serializable]
    sealed class NodeRow
    {
        public int node;
        public int section;
        public int[] zones;
    }

    sealed class SkyGroup
    {
        public string texture;
        public string textureDir;
        public int flags;
        public bool transparent;
        public readonly List<L2SquareMesh.Triangle> triangles = new List<L2SquareMesh.Triangle>();
    }

    public static void Prepare(L2SquareContext ctx)
    {
        string zonePath = ctx.Dir + "/zone-environments.json";
        string nodePath = ctx.Dir + "/bsp-node-diagnostics.json";
        if (!File.Exists(L2SquareBuilder.Abs(zonePath)) || !File.Exists(L2SquareBuilder.Abs(nodePath)))
            return;

        L2ZoneEnvironment.ZoneFile zoneFile = L2SquareBuilder.Read<L2ZoneEnvironment.ZoneFile>(zonePath);
        if (zoneFile == null || zoneFile.zones == null)
            return;
        foreach (L2ZoneEnvironment.ZoneRow zone in zoneFile.zones)
        {
            if (zone == null || zone.type != "SkyZoneInfo")
                continue;
            // UseDefaultMap only selects a shared SkyLevel when that map exists.
            // The standalone-map builder still owns and separates these BSP nodes.
            ctx.SkyZone = zone;
            break;
        }
        if (ctx.SkyZone == null)
            return;

        NodeFile nodeFile = L2SquareBuilder.Read<NodeFile>(nodePath);
        if (nodeFile == null || nodeFile.nodes == null)
            throw new InvalidOperationException(nodePath + " has no BSP nodes for SkyZoneInfo");
        foreach (NodeRow node in nodeFile.nodes)
        {
            if (node == null || node.zones == null)
                continue;
            for (int i = 0; i < node.zones.Length; i++)
            {
                if (node.zones[i] == ctx.SkyZone.slot)
                {
                    ctx.SkyNodes.Add(node.node);
                    break;
                }
            }
        }
        if (ctx.SkyNodes.Count == 0)
            throw new InvalidOperationException(zonePath + " has SkyZoneInfo but no linked BSP nodes");
    }

    internal static void PlaceTriangles(
        L2SquareContext ctx, string sourceName, List<L2SquareMesh.Triangle> sourceTriangles)
    {
        if (ctx.SkyZone == null || sourceTriangles == null || sourceTriangles.Count == 0)
            return;

        GameObject root = null;
        foreach (GameObject candidate in ctx.Scene.GetRootGameObjects())
        {
            if (candidate.name == "LocalSky")
            {
                root = candidate;
                break;
            }
        }
        if (root == null)
        {
            root = new GameObject("LocalSky");
            SceneManager.MoveGameObjectToScene(root, ctx.Scene);
            root.AddComponent<L2LocalSky>();
        }
        L2FxCompositorLayers.ApplyL2SkyLayer(root);

        var groups = new List<SkyGroup>();
        foreach (L2SquareMesh.Triangle triangle in sourceTriangles)
        {
            if (triangle == null || string.IsNullOrEmpty(triangle.texture))
                continue;
            string textureDir = string.IsNullOrEmpty(triangle.texturePackage)
                ? "Assets/Resources/Data/Textures/"
                : "Assets/Resources/Data/Textures/" + triangle.texturePackage + "/";
            string texturePath = textureDir + triangle.texture + ".png";
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
                throw new FileNotFoundException("Local sky texture is missing", texturePath);
            TextureImporter importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            bool transparent = importer != null && importer.DoesSourceTextureHaveAlpha();

            SkyGroup group = null;
            foreach (SkyGroup candidate in groups)
            {
                if (candidate.texture == triangle.texture && candidate.textureDir == textureDir
                    && candidate.flags == triangle.polyFlags && candidate.transparent == transparent)
                {
                    group = candidate;
                    break;
                }
            }
            if (group == null)
            {
                group = new SkyGroup
                {
                    texture = triangle.texture,
                    textureDir = textureDir,
                    flags = triangle.polyFlags,
                    transparent = transparent
                };
                groups.Add(group);
            }
            group.triangles.Add(triangle);
        }
        groups.Sort((a, b) => a.transparent.CompareTo(b.transparent));

        string objectName = sourceName + "Sky";
        Mesh mesh = BuildMesh(objectName, groups);
        string meshPath = ctx.Dir + "/" + objectName + ".asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, meshPath);
        }
        else
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            mesh = existing;
        }

        var child = new GameObject(objectName);
        child.transform.SetParent(root.transform, false);
        L2FxCompositorLayers.ApplyL2SkyLayer(child);
        child.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = child.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var materials = new Material[groups.Count];
        for (int i = 0; i < groups.Count; i++)
            materials[i] = BuildMaterial(ctx.Dir + "/Materials/LocalSky", groups[i]);
        renderer.sharedMaterials = materials;
        ctx.SkyTriangleCount += sourceTriangles.Count;
    }

    public static void Finish(L2SquareContext ctx)
    {
        if (ctx.SkyZone == null)
            return;
        if (ctx.SkyTriangleCount == 0)
            throw new InvalidOperationException("SkyZoneInfo produced no local sky triangles");

        GameObject root = GameObject.Find("LocalSky");
        L2LocalSky sky = root == null ? null : root.GetComponent<L2LocalSky>();
        if (sky == null)
            throw new InvalidOperationException("LocalSky runtime component is missing");
        Camera camera = Camera.main;
        if (camera == null)
        {
            Camera[] cameras = UnityEngine.Object.FindObjectsByType<Camera>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (cameras.Length > 0)
                camera = cameras[0];
        }
        sky.Configure(ctx.SkyZone.location, ctx.Uu, camera, ctx.SkyZone.name,
            ctx.SkyZone.texUPanSpeed, ctx.SkyZone.texVPanSpeed);
        Debug.Log("UNR LocalSky zone=" + ctx.SkyZone.name + " slot=" + ctx.SkyZone.slot
            + " nodes=" + ctx.SkyNodes.Count + " tris=" + ctx.SkyTriangleCount
            + " originUE=" + sky.OriginUnreal + " pan=" + sky.TexUPanSpeed + "," + sky.TexVPanSpeed);
    }

    static Mesh BuildMesh(string name, List<SkyGroup> groups)
    {
        var mesh = new Mesh { name = name };
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var indices = new List<int>[groups.Count];
        mesh.subMeshCount = groups.Count;
        for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
        {
            indices[groupIndex] = new List<int>();
            foreach (L2SquareMesh.Triangle triangle in groups[groupIndex].triangles)
            {
                AddVertex(triangle.a, vertices, uvs, indices[groupIndex]);
                AddVertex(triangle.b, vertices, uvs, indices[groupIndex]);
                AddVertex(triangle.c, vertices, uvs, indices[groupIndex]);
            }
        }
        mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        for (int i = 0; i < groups.Count; i++)
            mesh.SetTriangles(indices[i], i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void AddVertex(float[] source, List<Vector3> vertices, List<Vector2> uvs, List<int> indices)
    {
        if (source == null || source.Length < 5)
            throw new InvalidOperationException("A local sky vertex needs x y z u v");
        indices.Add(vertices.Count);
        vertices.Add(new Vector3(source[0], source[1], source[2]));
        uvs.Add(new Vector2(source[3], source[4]));
    }

    static Material BuildMaterial(string directory, SkyGroup group)
    {
        const string shaderName = "L2/World/LocalSky";
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
            throw new InvalidOperationException("Shader not found: " + shaderName);
        L2SquareMesh.EnsureFolder(directory);
        string name = group.texture + "__localSky_" + group.flags.ToString("X8");
        string path = directory + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.shaderKeywords = Array.Empty<string>();
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(
            group.textureDir + group.texture + ".png");
        material.SetTexture("_BaseMap", texture);
        material.SetTexture("_MainTex", texture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Cull", 0f);
        material.SetFloat("_SrcBlend", (float)(group.transparent ? BlendMode.SrcAlpha : BlendMode.One));
        material.SetFloat("_DstBlend", (float)(group.transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        material.renderQueue = group.transparent ? 3100 : 3000;
        material.SetOverrideTag("RenderType", group.transparent ? "Transparent" : "Opaque");
        material.enableInstancing = false;
        EditorUtility.SetDirty(material);
        return material;
    }
}
#endif
