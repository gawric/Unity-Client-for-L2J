#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Puts ActorStaticLight bits onto the static meshes the square just placed.
/// The mask file is one bit per original .usx vertex. FBX vertices are matched
/// by the world bake: Blender Z −90, then axis_forward=-Z axis_up=Y, then Unity scale 0.019.
/// </summary>
public static class L2SquareSunMasks {
    const float ActorDistance = 0.05f;
    const float FbxScale = 0.019f;

    struct Basis {
        public readonly string name;
        public readonly int perm;
        public readonly float scale;

        public Basis(string name, int perm, float scale) {
            this.name = name;
            this.perm = perm;
            this.scale = scale;
        }
    }

    static readonly Basis[] Bases = {
        new Basis("world (y, z, x) * 0.019", 0, FbxScale),
        new Basis("world x flip (-y, z, x) * 0.019", 1, FbxScale),
        new Basis("legacy (-x, z, y) * 0.019", 2, FbxScale),
        new Basis("psk (x, z, -y) * 0.019", 3, FbxScale),
        new Basis("world centimeters (y, z, x) * 0.00019", 0, 0.01f * FbxScale),
        new Basis("legacy centimeters (-x, z, y) * 0.00019", 2, 0.01f * FbxScale),
    };

    sealed class Placed {
        public Transform root;
        public MeshFilter[] filters;
    }

    public static void Apply(L2SquareContext ctx, string maskFile, string vertexFile) {
        if (string.IsNullOrEmpty(vertexFile)) {
            throw new InvalidOperationException(maskFile + " has no vertices path");
        }
        string vertexAsset = ctx.Dir + "/" + vertexFile;
        if (!File.Exists(L2SquareBuilder.Abs(vertexAsset))) {
            throw new FileNotFoundException("Square sun-mask vertices are missing", vertexAsset);
        }

        L2StaticMeshSunMaskDatabase.MapData masks =
                JsonUtility.FromJson<L2StaticMeshSunMaskDatabase.MapData>(File.ReadAllText(L2SquareBuilder.Abs(maskFile)));
        L2StaticMeshVertexDatabase.MapData vertices =
                JsonUtility.FromJson<L2StaticMeshVertexDatabase.MapData>(File.ReadAllText(L2SquareBuilder.Abs(vertexAsset)));
        if (masks == null || masks.actors == null) {
            throw new InvalidOperationException(maskFile + " has no actors");
        }
        if (vertices == null || vertices.meshes == null) {
            throw new InvalidOperationException(vertexAsset + " has no meshes");
        }

        var sourceByMesh = new Dictionary<string, L2StaticMeshVertexDatabase.MeshData>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < vertices.meshes.Length; i++) {
            L2StaticMeshVertexDatabase.MeshData mesh = vertices.meshes[i];
            if (mesh != null && string.IsNullOrEmpty(mesh.error) && !string.IsNullOrEmpty(mesh.mesh)) {
                sourceByMesh[mesh.mesh] = mesh;
            }
        }

        var byName = new Dictionary<string, List<Placed>>(StringComparer.OrdinalIgnoreCase);
        GameObject[] roots = ctx.Scene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++) {
            MeshFilter[] filters = roots[r].GetComponentsInChildren<MeshFilter>(true);
            var seen = new HashSet<Transform>();
            for (int i = 0; i < filters.Length; i++) {
                Transform actor = ActorRoot(filters[i].transform, roots[r].transform);
                if (!seen.Add(actor)) {
                    continue;
                }
                var placed = new Placed();
                placed.root = actor;
                placed.filters = actor.GetComponentsInChildren<MeshFilter>(true);
                if (!byName.TryGetValue(actor.name, out List<Placed> list)) {
                    list = new List<Placed>();
                    byName.Add(actor.name, list);
                }
                list.Add(placed);
            }
        }

        string folder = ctx.Dir + "/SunMasks";
        ClearStreams(folder);
        L2SquareMesh.EnsureFolder(folder);

        var used = new HashSet<Transform>();
        var remapByMesh = new Dictionary<Mesh, int[]>();
        int basis = -1;
        int applied = 0;
        int unplaced = 0;
        int missing = 0;
        int noSource = 0;
        int failed = 0;
        int rejected = 0;
        int stream = 0;
        for (int i = 0; i < masks.actors.Length; i++) {
            L2StaticMeshSunMaskDatabase.ActorData actor = masks.actors[i];
            if (actor == null || !actor.HasMasks) {
                continue;
            }
            string shortName = Short(actor.mesh);
            if (!byName.TryGetValue(shortName, out List<Placed> candidates)) {
                unplaced++;
                continue;
            }
            Placed placed = Closest(candidates, actor.UnityPosition, used, out float distance);
            if (placed == null || distance > ActorDistance) {
                missing++;
                continue;
            }
            used.Add(placed.root);
            L2StaticMeshActorLight light = placed.root.GetComponent<L2StaticMeshActorLight>();
            if (light != null && light.unresolvedLighting) {
                rejected++;
                continue;
            }
            if (!sourceByMesh.TryGetValue(actor.mesh, out L2StaticMeshVertexDatabase.MeshData source)) {
                noSource++;
                continue;
            }
            int renderMaskBytes = (source.vertexCount + 7) / 8;
            int reducedMaskBytes = (source.LightingVertexCount + 7) / 8;
            int lightingCount = actor.maskBytes == renderMaskBytes
                    ? source.vertexCount : source.LightingVertexCount;
            int expectedBytes = (lightingCount + 7) / 8;
            int[] sourceToLighting = source.CreateLightingRemap(lightingCount);
            if ((actor.maskBytes != renderMaskBytes && actor.maskBytes != reducedMaskBytes)
                    || sourceToLighting == null) {
                // Do not index stale mask bits as though they belonged to the new mesh.
                rejected++;
                Debug.LogWarning("Sun mask incompatible actor=" + actor.actor + " mesh=" + actor.mesh
                        + " render vertices=" + source.vertexCount + " lighting vertices=" + lightingCount
                        + " expected bytes=" + expectedBytes + " actual bytes=" + actor.maskBytes
                        + " exactRemap=" + (sourceToLighting != null));
                continue;
            }

            byte[][] slots = new byte[L2StaticMeshSunVisibility.SlotCount][];
            for (int slot = 0; slot < slots.Length; slot++) {
                slots[slot] = actor.DecodeMask(slot);
            }
            bool any = false;
            for (int f = 0; f < placed.filters.Length; f++) {
                MeshFilter filter = placed.filters[f];
                Mesh target = filter.sharedMesh;
                if (target == null) {
                    continue;
                }
                if (!remapByMesh.TryGetValue(target, out int[] remap)) {
                    remap = Remap(source, target, ref basis);
                    remapByMesh.Add(target, remap);
                }
                if (remap == null) {
                    continue;
                }
                var visibility = new byte[remap.Length];
                for (int vertex = 0; vertex < remap.Length; vertex++) {
                    int renderVertex = remap[vertex];
                    int sourceVertex = renderVertex >= 0 && renderVertex < sourceToLighting.Length
                            ? sourceToLighting[renderVertex] : -1;
                    byte bits = 0;
                    for (int slot = 0; slot < slots.Length; slot++) {
                        if (sourceVertex >= 0 && sourceVertex < slots[slot].Length * 8 &&
                                (slots[slot][sourceVertex >> 3] & (1 << (sourceVertex & 7))) != 0) {
                            bits |= (byte)(1 << slot);
                        }
                    }
                    visibility[vertex] = bits;
                }
                var packed = new Vector4[visibility.Length];
                for (int v = 0; v < visibility.Length; v++) {
                    packed[v] = new Vector4(visibility[v] / 255f, 0f, 0f, 0f);
                }
                // Keep the mask in the rendered mesh itself. additionalVertexStreams
                // can be absent from the actual draw call after prefab/runtime mesh
                // replacement; the captured fireswamp1 draw had an all-zero TEXCOORD3
                // even though its referenced stream asset contained the right bytes.
                Mesh maskMesh = UnityEngine.Object.Instantiate(target);
                maskMesh.name = target.name + "_L2SunMask";
                maskMesh.SetUVs(3, packed);
                string assetPath = folder + "/" + shortName + "_" + stream + ".asset";
                stream++;
                AssetDatabase.CreateAsset(maskMesh, assetPath);
                filter.sharedMesh = maskMesh;
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                if (renderer != null) {
                    renderer.additionalVertexStreams = null;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    if (filter.GetComponent<L2SquareSunMask>() == null) {
                        filter.gameObject.AddComponent<L2SquareSunMask>();
                    }
                }
                any = true;
            }
            if (any) {
                applied++;
            } else {
                failed++;
                Debug.LogWarning("Sun mask topology failed actor=" + actor.actor
                        + " mesh=" + actor.mesh + " filters=" + placed.filters.Length);
            }
        }

        ValidateTreeMasks(byName);
        string basisName = basis >= 0 ? Bases[basis].name : "none";
        Debug.Log("Sun masks rejected=" + rejected);
        Debug.Log(
                "Sun masks applied=" + applied +
                " unplaced=" + unplaced +
                " missing=" + missing +
                " noSource=" + noSource +
                " failed=" + failed +
                " basis=" + basisName);
    }

    static void ValidateTreeMasks(Dictionary<string, List<Placed>> byName) {
        int trees = 0;
        int noInstance = 0;
        foreach (List<Placed> candidates in byName.Values) {
            foreach (Placed placed in candidates) {
                L2StaticMeshActorLight light = placed.root.GetComponent<L2StaticMeshActorLight>();
                if (light == null || !light.tree || !light.sunAffect) {
                    continue;
                }
                if (light.unresolvedLighting) {
                    // A rejected stale instance must not acquire a guessed sun mask.
                    continue;
                }
                if (!light.hasStaticMeshInstance) {
                    // The native no-instance branch has no ActorStaticLight stream.
                    // Its sun contribution must not be replaced by an invented mask.
                    noInstance++;
                    continue;
                }
                trees++;
                foreach (MeshFilter filter in placed.filters) {
                    if (filter.sharedMesh == null) {
                        continue;
                    }
                    MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                    if (renderer == null || !filter.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord3)) {
                        throw new InvalidOperationException(
                                "Tree " + light.mapActor + " (" + placed.root.name
                                + ") has no baked ActorStaticLight sun mask in TEXCOORD3");
                    }
                }
            }
        }
        Debug.Log("Tree sun masks validated=" + trees + " noInstance=" + noInstance);
    }

    public static int[] MatchVertices(L2StaticMeshVertexDatabase.MeshData source, Mesh target) {
        int basis = -1;
        return Remap(source, target, ref basis);
    }

    static int[] Remap(L2StaticMeshVertexDatabase.MeshData source, Mesh target, ref int basis) {
        Vector3[] rawPos = source.DecodeRawPositions();
        Vector3[] rawNormal = source.DecodeRawNormals();
        Vector2[] uv = source.DecodeUv0();
        int first = basis >= 0 ? basis : 0;
        for (int pass = 0; pass < Bases.Length; pass++) {
            int index = basis >= 0 && pass == 0 ? basis : (first + pass) % Bases.Length;
            if (basis >= 0 && pass > 0 && index == basis) {
                continue;
            }
            Basis candidate = Bases[index];
            var positions = new Vector3[rawPos.Length];
            var normals = new Vector3[rawNormal.Length];
            for (int i = 0; i < rawPos.Length; i++) {
                positions[i] = Convert(rawPos[i], candidate.perm, candidate.scale);
            }
            for (int i = 0; i < rawNormal.Length; i++) {
                normals[i] = Convert(rawNormal[i], candidate.perm, 1f).normalized;
            }
            int[] remap = L2StaticMeshSunMaskRemapper.RemapVertices(
                    positions, normals, uv, target, out float error, out int _);
            if (remap != null) {
                if (basis != index) {
                    basis = index;
                    Debug.Log("Sun mask vertex basis " + candidate.name + " error=" + error.ToString("G6"));
                }
                return remap;
            }
        }
        if (basis < 0) {
            basis = -1;
        }
        return null;
    }

    static Vector3 Convert(Vector3 ue, int perm, float scale) {
        Vector3 value;
        switch (perm) {
            case 0:
                value = new Vector3(ue.y, ue.z, ue.x);
                break;
            case 1:
                value = new Vector3(-ue.y, ue.z, ue.x);
                break;
            case 2:
                value = new Vector3(-ue.x, ue.z, ue.y);
                break;
            default:
                value = new Vector3(ue.x, ue.z, -ue.y);
                break;
        }
        return value * scale;
    }

    static Transform ActorRoot(Transform current, Transform sceneRoot) {
        while (current.parent != null && current.parent != sceneRoot) {
            current = current.parent;
        }
        return current;
    }

    static Placed Closest(List<Placed> candidates, Vector3 position, HashSet<Transform> used, out float bestDistance) {
        Placed best = null;
        bestDistance = float.PositiveInfinity;
        for (int i = 0; i < candidates.Count; i++) {
            Placed candidate = candidates[i];
            if (used.Contains(candidate.root)) {
                continue;
            }
            float distance = Vector3.Distance(candidate.root.position, position);
            if (distance < bestDistance) {
                best = candidate;
                bestDistance = distance;
            }
        }
        return best;
    }

    static string Short(string mesh) {
        if (string.IsNullOrEmpty(mesh)) {
            return "";
        }
        int dot = mesh.LastIndexOf('.');
        return dot >= 0 ? mesh.Substring(dot + 1) : mesh;
    }

    static void ClearStreams(string assetFolder) {
        string abs = L2SquareBuilder.Abs(assetFolder);
        if (!Directory.Exists(abs)) {
            return;
        }
        string[] files = Directory.GetFiles(abs);
        for (int i = 0; i < files.Length; i++) {
            string name = Path.GetFileName(files[i]);
            if (name.EndsWith(".asset") || name.EndsWith(".asset.meta")) {
                File.Delete(files[i]);
            }
        }
        AssetDatabase.Refresh();
    }
}
#endif
