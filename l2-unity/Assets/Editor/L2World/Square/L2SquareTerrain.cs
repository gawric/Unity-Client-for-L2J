#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Rebuilds the outdoor height sheet from QuadVisibilityBitmap.
/// A bit of 0 is the client's hole: no triangles and no walk on that quad.
/// Vertex height stays the G16 sample. The classic Ground.asset is left alone.
/// </summary>
public static class L2SquareTerrain {
    [Serializable]
    class TerrainFile {
        public int quadsX;
        public int quadsY;
        public string visible;
        public string positions;
    }

    public static void Apply(L2SquareContext ctx, string dataFile) {
        TerrainFile file = L2SquareBuilder.Read<TerrainFile>(dataFile);
        if (file.quadsX <= 0 || file.quadsY <= 0) {
            throw new InvalidOperationException(dataFile + " has no quad grid");
        }
        int verticesX = file.quadsX + 1;
        int verticesY = file.quadsY + 1;
        byte[] bits = Convert.FromBase64String(file.visible);
        byte[] raw = Convert.FromBase64String(file.positions);
        if (bits.Length * 8 < file.quadsX * file.quadsY) {
            throw new InvalidOperationException(dataFile + " visibility is short");
        }
        if (raw.Length != verticesX * verticesY * 12) {
            throw new InvalidOperationException(dataFile + " positions " + raw.Length);
        }

        var vertices = new Vector3[verticesX * verticesY];
        for (int i = 0; i < vertices.Length; i++) {
            int at = i * 12;
            vertices[i] = new Vector3(
                    BitConverter.ToSingle(raw, at),
                    BitConverter.ToSingle(raw, at + 4),
                    BitConverter.ToSingle(raw, at + 8));
        }

        int visible = 0;
        for (int y = 0; y < file.quadsY; y++) {
            for (int x = 0; x < file.quadsX; x++) {
                if (Shown(bits, y * file.quadsX + x)) {
                    visible++;
                }
            }
        }
        var triangles = new int[visible * 6];
        int cursor = 0;
        for (int y = 0; y < file.quadsY; y++) {
            for (int x = 0; x < file.quadsX; x++) {
                if (!Shown(bits, y * file.quadsX + x)) {
                    continue;
                }
                int v00 = y * verticesX + x;
                int v10 = v00 + 1;
                int v01 = v00 + verticesX;
                int v11 = v01 + 1;
                triangles[cursor++] = v00;
                triangles[cursor++] = v10;
                triangles[cursor++] = v01;
                triangles[cursor++] = v10;
                triangles[cursor++] = v11;
                triangles[cursor++] = v01;
            }
        }

        var uvs = new Vector2[vertices.Length];
        for (int y = 0; y < verticesY; y++) {
            for (int x = 0; x < verticesX; x++) {
                uvs[y * verticesX + x] = new Vector2(y / (float)file.quadsY, x / (float)file.quadsX);
            }
        }

        var mesh = new Mesh();
        mesh.name = "Ground";
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        string meshPath = ctx.Dir + "/GroundMesh.asset";
        Mesh stored = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (stored == null) {
            AssetDatabase.CreateAsset(mesh, meshPath);
            stored = mesh;
        } else {
            stored.Clear();
            EditorUtility.CopySerialized(mesh, stored);
            UnityEngine.Object.DestroyImmediate(mesh);
        }

        GameObject ground = null;
        foreach (GameObject root in ctx.Scene.GetRootGameObjects()) {
            if (root.name == "Ground") {
                ground = root;
                break;
            }
        }
        if (ground == null) {
            ground = new GameObject("Ground");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ground, ctx.Scene);
            int terrainLayer = LayerMask.NameToLayer("Terrain");
            ground.layer = terrainLayer < 0 ? 0 : terrainLayer;
            ground.AddComponent<MeshFilter>();
            ground.AddComponent<MeshRenderer>();
        }
        foreach (MeshFilter filter in ground.GetComponentsInChildren<MeshFilter>(true)) {
            filter.sharedMesh = stored;
        }
        MeshCollider[] colliders = ground.GetComponentsInChildren<MeshCollider>(true);
        if (colliders.Length == 0) {
            ground.AddComponent<MeshCollider>().sharedMesh = stored;
        } else {
            foreach (MeshCollider collider in colliders) {
                collider.sharedMesh = stored;
            }
        }
        Debug.Log("Ground quads=" + (file.quadsX * file.quadsY)
                + " hidden=" + (file.quadsX * file.quadsY - visible)
                + " tris=" + visible * 2);
    }

    static bool Shown(byte[] bits, int index) {
        return (bits[index >> 3] & (1 << (index & 7))) != 0;
    }
}
#endif
