#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class L2NpcCapsuleDiagnostics
{
    [Serializable]
    public class Entry
    {
        public string key;
        public string wait;
        public Vector3 oldCenter;
        public float oldHeight;
        public float oldRadius;
        public float oldBottom;
        public Vector3 rendererMin;
        public Vector3 rendererMax;
        public Vector3 waitMin;
        public Vector3 waitMax;
        public Vector3 waitSize;
        public Vector3 sampledRendererMin;
        public Vector3 sampledRendererMax;
        public Vector3 sampledRendererSize;
        public int weightedVertices;
        public int skippedVertices;
        public float proposedHeight;
        public float proposedRadius;
        public Vector3 proposedCenter;
        public float proposedBottom;
    }

    public static void RunFromCommandLine()
    {
        int exit = 0;
        try
        {
            string pipeline = Environment.GetEnvironmentVariable("L2_NPC_PIPELINE");
            string force = Environment.GetEnvironmentVariable("L2_NPC_FORCE") ?? "lineagemonsters.death_knight_m00";
            var wanted = new HashSet<string>(force.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
            L2NpcAssetBatch.Manifest manifest = JsonUtility.FromJson<L2NpcAssetBatch.Manifest>(
                File.ReadAllText(Path.Combine(pipeline, "unity-npc-manifest.json")));
            var entries = new List<Entry>();
            foreach (L2NpcAssetBatch.MeshPlan mesh in manifest.meshes)
            {
                if (!wanted.Contains(mesh.key) && !wanted.Contains(mesh.mesh)) continue;
                string path = File.Exists(mesh.targetPrefab) ? mesh.targetPrefab :
                    "Assets/Resources/Data/Animations/" + mesh.existingPrefabs[0];
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Entry entry = Inspect(root, mesh);
                    entries.Add(entry);
                    Debug.Log("[L2CAPSULE] " + entry.key + " wait=" + entry.wait +
                        " old={h=" + entry.oldHeight + ",r=" + entry.oldRadius + ",c=" + entry.oldCenter + ",bottom=" + entry.oldBottom + "}" +
                        " rendererMin=" + entry.rendererMin + " waitMin=" + entry.waitMin + " waitSize=" + entry.waitSize +
                        " proposed={h=" + entry.proposedHeight + ",r=" + entry.proposedRadius + ",c=" + entry.proposedCenter + ",bottom=" + entry.proposedBottom + "}");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            File.WriteAllText(Path.Combine(pipeline, "death-knight-debug/capsule-inspection.json"),
                JsonUtility.ToJson(new Wrapper { entries = entries.ToArray() }, true));
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            exit = 1;
        }
        finally
        {
            EditorApplication.Exit(exit);
        }
    }

    [Serializable] public class Wrapper { public Entry[] entries; }

    static Entry Inspect(GameObject root, L2NpcAssetBatch.MeshPlan mesh)
    {
        Animator animator = root.GetComponent<Animator>();
        AnimationClip wait = FindWait(animator);
        Bounds rendererBounds = GetRendererBounds(root);
        int weightedVertices;
        int skippedVertices;
        Bounds waitBounds = GetWaitBounds(root, wait, out weightedVertices, out skippedVertices);
        Bounds sampledRendererBounds = GetRendererBounds(root);
        CharacterController body = root.GetComponent<CharacterController>();
        float height = Mathf.Max(0.25f, waitBounds.size.y);
        float radius = Mathf.Max(0.08f, Mathf.Max(waitBounds.extents.x, waitBounds.extents.z) * 0.55f);
        radius = Mathf.Min(radius, height * 0.5f);
        Vector3 center = new Vector3(0f, waitBounds.min.y + height * 0.5f, 0f);
        return new Entry
        {
            key = mesh.key,
            wait = wait != null ? AssetDatabase.GetAssetPath(wait) : "missing",
            oldCenter = body.center,
            oldHeight = body.height,
            oldRadius = body.radius,
            oldBottom = body.center.y - body.height * 0.5f,
            rendererMin = rendererBounds.min,
            rendererMax = rendererBounds.max,
            waitMin = waitBounds.min,
            waitMax = waitBounds.max,
            waitSize = waitBounds.size,
            sampledRendererMin = sampledRendererBounds.min,
            sampledRendererMax = sampledRendererBounds.max,
            sampledRendererSize = sampledRendererBounds.size,
            weightedVertices = weightedVertices,
            skippedVertices = skippedVertices,
            proposedHeight = height,
            proposedRadius = radius,
            proposedCenter = center,
            proposedBottom = center.y - height * 0.5f,
        };
    }

    static AnimationClip FindWait(Animator animator)
    {
        AnimatorOverrideController ov = animator.runtimeAnimatorController as AnimatorOverrideController;
        AnimatorController basic = ov != null ? ov.runtimeAnimatorController as AnimatorController :
            animator.runtimeAnimatorController as AnimatorController;
        if (basic == null) return null;
        foreach (AnimatorControllerLayer layer in basic.layers)
        {
            foreach (ChildAnimatorState child in layer.stateMachine.states)
            {
                if (child.state.name != "wait") continue;
                AnimationClip original = child.state.motion as AnimationClip;
                if (original == null) continue;
                if (ov != null)
                {
                    AnimationClip replaced = ov[original];
                    if (replaced != null) return replaced;
                }
                return original;
            }
        }
        return null;
    }

    static Bounds GetRendererBounds(GameObject root)
    {
        bool has = false;
        Bounds result = new Bounds();
        foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Bounds local = ToRootBounds(root, skin, skin.bounds);
            if (!has) { result = local; has = true; }
            else result.Encapsulate(local);
        }
        return result;
    }

    static Bounds ToRootBounds(GameObject root, SkinnedMeshRenderer skin, Bounds bounds)
    {
        Vector3 center = root.transform.InverseTransformPoint(bounds.center);
        Vector3 size = root.transform.InverseTransformVector(bounds.size);
        return new Bounds(center, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)));
    }

    static Bounds GetWaitBounds(GameObject root, AnimationClip wait, out int weightedVertices, out int skippedVertices)
    {
        weightedVertices = 0;
        skippedVertices = 0;
        if (wait != null) wait.SampleAnimation(root, 0f);
        bool has = false;
        Bounds result = new Bounds();
        foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh baked = new Mesh();
            Quaternion relativeRotation = Quaternion.Inverse(root.transform.rotation) * skin.transform.rotation;
            Vector3 offset = root.transform.InverseTransformPoint(skin.transform.position);
            try
            {
                skin.BakeMesh(baked);
                Vector3[] vertices = baked.vertices;
                BoneWeight[] weights = skin.sharedMesh != null ? skin.sharedMesh.boneWeights : null;
                for (int i = 0; i < vertices.Length; i++)
                {
                    if (weights != null && weights.Length == vertices.Length)
                    {
                        BoneWeight weight = weights[i];
                        float total = weight.weight0 + weight.weight1 + weight.weight2 + weight.weight3;
                        if (total < 0.5f) { skippedVertices++; continue; }
                    }
                    weightedVertices++;
                    // BakeMesh already contains the imported FBX scale. Keep rotation and
                    // translation, but do not apply the renderer's scale a second time.
                    Vector3 point = offset + relativeRotation * vertices[i];
                    if (!has) { result = new Bounds(point, Vector3.zero); has = true; }
                    else result.Encapsulate(point);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
            }
        }
        return result;
    }
}
#endif
