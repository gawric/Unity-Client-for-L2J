#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Read-only MFighter geometry diagnostics. Instantiates temporary objects only;
/// does not save or modify project assets.
/// </summary>
public static class L2PlayerScaleDiagnostics
{
    [Serializable]
    public class RendererSnapshot
    {
        public string path;
        public string mesh;
        public int vertexCount;
        public int boneCount;
        public int missingBones;
        public string rootBone;
        public string ao;
        public Vector3 rendererLocalScale;
        public Vector3 rendererLossyScale;
        public Vector3 rootBoneLocalScale;
        public Vector3 rootBoneLossyScale;
        public Vector3 aoLocalScale;
        public Vector3 aoLossyScale;
        public Vector3 rendererBoundsCenter;
        public Vector3 rendererBoundsSize;
        public Vector3 bakedRootMin;
        public Vector3 bakedRootMax;
        public Vector3 bakedRootSize;
        public bool bakeSucceeded;
    }

    [Serializable]
    public class Snapshot
    {
        public string label;
        public List<RendererSnapshot> renderers = new List<RendererSnapshot>();
    }

    [Serializable]
    public class CaseReport
    {
        public string name;
        public string assetPath;
        public string rigName;
        public List<string> missingAnimationBindings = new List<string>();
        public List<Snapshot> snapshots = new List<Snapshot>();
    }

    [Serializable]
    public class Report
    {
        public string clipPath;
        public List<CaseReport> cases = new List<CaseReport>();
        public List<string> errors = new List<string>();
    }

    static Report _report;
    static AnimationClip _clip;

    public static void RunFromCommandLine()
    {
        int exitCode = 0;
        try
        {
            Run();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            if (_report != null)
                _report.errors.Add(exception.ToString());
            exitCode = 1;
        }
        finally
        {
            string output = Environment.GetEnvironmentVariable("L2_PLAYER_SCALE_REPORT");
            if (!string.IsNullOrEmpty(output) && _report != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllText(output, JsonUtility.ToJson(_report, true));
                Debug.Log("[L2PLAYER_SCALE] report=" + output);
            }
            EditorApplication.Exit(exitCode);
        }
    }

    static void Run()
    {
        _report = new Report();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        _clip = FindAsset<AnimationClip>("MFighter_m000_b.ao_wait_Hand_MFighter", ".anim");
        _report.clipPath = _clip == null ? null : AssetDatabase.GetAssetPath(_clip);
        if (_clip == null)
            throw new InvalidOperationException("MFighter wait animation was not found");

        InspectFullFbx();
        InspectContainer("User_MFighter");
        InspectContainer("Pawn_MFighter");
        InspectContainer("Player_MFighter");

        Debug.Log("[L2PLAYER_SCALE] complete cases=" + _report.cases.Count +
                  " errors=" + _report.errors.Count);
    }

    static void InspectFullFbx()
    {
        GameObject asset = FindAsset<GameObject>("MFighter_m000_b_ao_full", ".fbx");
        var result = BeginCase("FullFbx", asset);
        GameObject root = null;
        try
        {
            root = UnityEngine.Object.Instantiate(asset);
            root.name = "DIAG_FullFbx";
            root.SetActive(true);
            Capture(result, root, "before");
            _clip.SampleAnimation(root, 0f);
            RecordMissingBindings(result, root);
            Capture(result, root, "after wait t=0");
        }
        catch (Exception exception)
        {
            _report.errors.Add(result.name + ": " + exception);
            Debug.LogException(exception);
        }
        finally
        {
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            _report.cases.Add(result);
        }
    }

    static void InspectContainer(string containerName)
    {
        GameObject containerAsset = FindAsset<GameObject>(containerName, ".prefab");
        GameObject armorAsset = FindAsset<GameObject>("MFighter_m000_u", ".prefab");
        var result = BeginCase(containerName, containerAsset);
        GameObject root = null;
        GameObject armor = null;
        try
        {
            root = UnityEngine.Object.Instantiate(containerAsset);
            root.name = "DIAG_" + containerName;
            root.SetActive(true);

            SkinnedMeshSync sync = root.GetComponentInChildren<SkinnedMeshSync>(true);
            result.rigName = sync == null ? null : sync.name;

            armor = UnityEngine.Object.Instantiate(armorAsset);
            armor.name = "DIAG_Armor";
            armor.transform.SetParent(root.transform, false);
            armor.SetActive(true);

            Capture(result, root, "armor before sync");
            if (sync == null)
                throw new InvalidOperationException("SkinnedMeshSync was not found");
            sync.SyncMesh();
            Capture(result, root, "armor after sync");

            _clip.SampleAnimation(sync.gameObject, 0f);
            RecordMissingBindings(result, sync.gameObject);
            Capture(result, root, "after sync + wait t=0");
        }
        catch (Exception exception)
        {
            _report.errors.Add(result.name + ": " + exception);
            Debug.LogException(exception);
        }
        finally
        {
            if (root != null)
                UnityEngine.Object.DestroyImmediate(root);
            else if (armor != null)
                UnityEngine.Object.DestroyImmediate(armor);
            _report.cases.Add(result);
        }
    }

    static CaseReport BeginCase(string name, GameObject asset)
    {
        if (asset == null)
            throw new InvalidOperationException("Asset not found: " + name);
        return new CaseReport
        {
            name = name,
            assetPath = AssetDatabase.GetAssetPath(asset)
        };
    }

    static void Capture(CaseReport result, GameObject root, string label)
    {
        var snapshot = new Snapshot { label = label };
        SkinnedMeshRenderer[] renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (SkinnedMeshRenderer renderer in renderers)
        {
            if (renderer.sharedMesh == null)
                continue;
            snapshot.renderers.Add(CaptureRenderer(root, renderer));
        }
        result.snapshots.Add(snapshot);

        foreach (RendererSnapshot renderer in snapshot.renderers)
        {
            Debug.Log("[L2PLAYER_SCALE] case=" + result.name + " state=" + label +
                      " renderer=" + renderer.path +
                      " bakedSize=" + F(renderer.bakedRootSize) +
                      " rendererScale=" + F(renderer.rendererLossyScale) +
                      " rootBone=" + renderer.rootBone +
                      " bones=" + renderer.boneCount +
                      " missingBones=" + renderer.missingBones);
        }
    }

    static RendererSnapshot CaptureRenderer(GameObject root, SkinnedMeshRenderer renderer)
    {
        Transform ao = renderer.transform;
        while (ao != null && ao != root.transform && !ao.name.EndsWith(".ao", StringComparison.OrdinalIgnoreCase))
            ao = ao.parent;

        var value = new RendererSnapshot
        {
            path = GetPath(root.transform, renderer.transform),
            mesh = renderer.sharedMesh.name,
            vertexCount = renderer.sharedMesh.vertexCount,
            boneCount = renderer.bones == null ? 0 : renderer.bones.Length,
            missingBones = renderer.bones == null ? 0 : renderer.bones.Count(bone => bone == null),
            rootBone = renderer.rootBone == null ? null : GetPath(root.transform, renderer.rootBone),
            ao = ao == null ? null : GetPath(root.transform, ao),
            rendererLocalScale = renderer.transform.localScale,
            rendererLossyScale = renderer.transform.lossyScale,
            rootBoneLocalScale = renderer.rootBone == null ? Vector3.zero : renderer.rootBone.localScale,
            rootBoneLossyScale = renderer.rootBone == null ? Vector3.zero : renderer.rootBone.lossyScale,
            aoLocalScale = ao == null ? Vector3.zero : ao.localScale,
            aoLossyScale = ao == null ? Vector3.zero : ao.lossyScale,
            rendererBoundsCenter = renderer.bounds.center,
            rendererBoundsSize = renderer.bounds.size
        };

        Mesh baked = new Mesh();
        try
        {
            // useScale=false: renderer.localToWorldMatrix below applies the actual
            // hierarchy scale exactly once, including the deliberate scale 100.
            renderer.BakeMesh(baked, false);
            Vector3[] vertices = baked.vertices;
            if (vertices.Length > 0)
            {
                Matrix4x4 toRoot = root.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                Vector3 min = toRoot.MultiplyPoint3x4(vertices[0]);
                Vector3 max = min;
                for (int i = 1; i < vertices.Length; i++)
                {
                    Vector3 point = toRoot.MultiplyPoint3x4(vertices[i]);
                    min = Vector3.Min(min, point);
                    max = Vector3.Max(max, point);
                }
                value.bakedRootMin = min;
                value.bakedRootMax = max;
                value.bakedRootSize = max - min;
                value.bakeSucceeded = true;
            }
        }
        catch (Exception exception)
        {
            _report.errors.Add(GetPath(root.transform, renderer.transform) + " bake: " + exception.Message);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(baked);
        }
        return value;
    }

    static void RecordMissingBindings(CaseReport result, GameObject root)
    {
        var missing = new HashSet<string>();
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(_clip))
        {
            if (binding.type != typeof(Transform))
                continue;
            if (string.IsNullOrEmpty(binding.path))
                continue;
            if (root.transform.Find(binding.path) == null)
                missing.Add(binding.path);
        }
        result.missingAnimationBindings = missing.OrderBy(path => path).ToList();
        Debug.Log("[L2PLAYER_SCALE] case=" + result.name +
                  " missingAnimationBindings=" + result.missingAnimationBindings.Count);
    }

    static T FindAsset<T>(string exactName, string extension) where T : UnityEngine.Object
    {
        string[] guids = AssetDatabase.FindAssets(exactName);
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!string.Equals(Path.GetFileName(path), exactName + extension, StringComparison.OrdinalIgnoreCase))
                continue;
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;
        }
        return null;
    }

    static string GetPath(Transform root, Transform target)
    {
        if (target == null)
            return null;
        var parts = new List<string>();
        Transform current = target;
        while (current != null && current != root)
        {
            parts.Add(current.name);
            current = current.parent;
        }
        parts.Reverse();
        return string.Join("/", parts);
    }

    static string F(Vector3 value)
    {
        return value.ToString("F6");
    }
}
#endif
