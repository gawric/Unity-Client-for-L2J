using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Copies the MFighter clip set out of a race ao_full.fbx, one take at a time.
/// Unity.exe -batchmode -nographics -quit -executeMethod ExtractRaceClips.ExtractMissing
/// </summary>
public static class ExtractRaceClips
{
    struct Job
    {
        public string Race;
        public string Fbx;
        public string Body;
    }

    static readonly Job[] Jobs =
    {
        new Job
        {
            Race = "MElf",
            Fbx = "Assets/Resources/Data/Animations/Elf/MElf/Models/MElf_m000_b_ao_full.fbx",
            Body = "MElf_m000_b"
        },
        new Job
        {
            Race = "FElf",
            Fbx = "Assets/Resources/Data/Animations/Elf/FElf/Models/FElf_m000_b_ao_full.fbx",
            Body = "FElf_m000_b"
        },
        new Job
        {
            Race = "MDarkElf",
            Fbx = "Assets/Resources/Data/Animations/DarkElf/MDarkElf/Models/MDarkElf_m000_b_ao_full.fbx",
            Body = "MDarkElf_m000_b"
        },
        new Job
        {
            Race = "MDwarf",
            Fbx = "Assets/Resources/Data/Animations/Dwarf/MDwarf/Models/MDwarf_m000_b.ao_full.fbx",
            Body = "MDwarf_m000_b"
        },
        new Job
        {
            Race = "MOrc",
            Fbx = "Assets/Resources/Data/Animations/Orc/MOrc/Models/MOrc_m000_b_ao_full.fbx",
            Body = "MOrc_m000_b"
        },
        new Job
        {
            Race = "FOrc",
            Fbx = "Assets/Resources/Data/Animations/Orc/FOrc/Models/FOrc_m000_b_ao_full.fbx",
            Body = "FOrc_m000_b"
        },
        new Job
        {
            Race = "MShaman",
            Fbx = "Assets/Resources/Data/Animations/Shaman/MShaman/Models/MShaman_m000_b_ao_full.fbx",
            Body = "MShaman_m000_b"
        },
        new Job
        {
            Race = "FShaman",
            Fbx = "Assets/Resources/Data/Animations/Shaman/FShaman/Models/FShaman_m000_b_ao_full.fbx",
            Body = "FShaman_m000_b"
        }
    };

    public static void ExtractMissing()
    {
        try
        {
            HashSet<string> actions = FighterActions();
            Debug.Log("[RACE_CLIP] fighter actions=" + actions.Count);
            for (int i = 0; i < Jobs.Length; i++)
                Extract(Jobs[i], actions);
            Debug.Log("[RACE_CLIP] done");
        }
        catch (Exception ex)
        {
            Debug.LogError("[RACE_CLIP] " + ex);
            EditorApplication.Exit(1);
        }
    }

    static void Extract(Job job, HashSet<string> actions)
    {
        if (!File.Exists(job.Fbx))
        {
            Debug.LogWarning("[RACE_CLIP] missing fbx " + job.Fbx);
            return;
        }

        string destDir = Path.GetDirectoryName(job.Fbx).Replace("\\", "/");
        destDir = destDir.Substring(0, destDir.LastIndexOf('/')) + "/Clips";
        if (!AssetDatabase.IsValidFolder(destDir))
        {
            string parent = destDir.Substring(0, destDir.LastIndexOf('/'));
            AssetDatabase.CreateFolder(parent, "Clips");
        }

        var importer = UnityEditor.AssetImporter.GetAtPath(job.Fbx) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("[RACE_CLIP] no importer " + job.Fbx);
            return;
        }

        ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
        var chosen = new List<ModelImporterClipAnimation>();
        if (defaults != null)
        {
            for (int i = 0; i < defaults.Length; i++)
            {
                if (Matches(defaults[i].name, job.Race, actions, out _))
                    chosen.Add(defaults[i]);
            }
        }

        Debug.Log("[RACE_CLIP] " + job.Race + " takes=" +
                  (defaults != null ? defaults.Length : 0) + " kept=" + chosen.Count);
        if (chosen.Count == 0)
            return;

        ModelImporterClipAnimation[] previous = importer.clipAnimations;
        importer.clipAnimations = chosen.ToArray();
        importer.SaveAndReimport();

        int written = 0;
        int skipped = 0;
        var best = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(job.Fbx);
        for (int i = 0; i < assets.Length; i++)
        {
            var clip = assets[i] as AnimationClip;
            if (clip == null)
                continue;
            if (!Matches(clip.name, job.Race, actions, out _))
                continue;

            string bare = Bare(clip.name);
            // Orc / Shaman takes are ao_Atk01_1HS_MOrc; the destination convention is
            // {Body}.ao_{Action}_{Race} exactly like the fighter set, so drop the duplicate prefix.
            if (bare.StartsWith("ao_", StringComparison.OrdinalIgnoreCase))
                bare = bare.Substring(3);
            string destName = job.Body + ".ao_" + bare;
            if (!best.TryGetValue(destName, out AnimationClip current) || CurveCount(clip) > CurveCount(current))
                best[destName] = clip;
        }

        foreach (var pair in best)
        {
            AnimationClip clip = pair.Value;
            string destPath = destDir + "/" + pair.Key + ".anim";
            int curves = CurveCount(clip);
            if (File.Exists(destPath) && new FileInfo(destPath).Length > 20000)
            {
                skipped++;
                continue;
            }

            if (written == 0)
            {
                Debug.Log("[RACE_CLIP] " + job.Race + " sample " + clip.name +
                          " len=" + clip.length.ToString("F3") +
                          " fps=" + clip.frameRate.ToString("F0") +
                          " curves=" + curves);
            }

            if (File.Exists(destPath))
                AssetDatabase.DeleteAsset(destPath);

            var copy = new AnimationClip();
            copy.name = pair.Key;
            copy.frameRate = clip.frameRate;
            AnimationUtility.SetAnimationClipSettings(copy, AnimationUtility.GetAnimationClipSettings(clip));
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            for (int b = 0; b < bindings.Length; b++)
                AnimationUtility.SetEditorCurve(copy, bindings[b], AnimationUtility.GetEditorCurve(clip, bindings[b]));
            EditorCurveBinding[] refs = AnimationUtility.GetObjectReferenceCurveBindings(clip);
            for (int b = 0; b < refs.Length; b++)
                AnimationUtility.SetObjectReferenceCurve(copy, refs[b], AnimationUtility.GetObjectReferenceCurve(clip, refs[b]));
            AssetDatabase.CreateAsset(copy, destPath);
            written++;
        }

        importer.clipAnimations = previous ?? Array.Empty<ModelImporterClipAnimation>();
        importer.SaveAndReimport();
        AssetDatabase.SaveAssets();
        Debug.Log("[RACE_CLIP] " + job.Race + " wrote=" + written + " skipped=" + skipped);
    }

    static HashSet<string> FighterActions()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string[] guids = AssetDatabase.FindAssets(
            "t:AnimationClip",
            new[] { "Assets/Resources/Data/Animations/Fighter/MFighter/Clips" });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            string name = Path.GetFileNameWithoutExtension(path);
            const string mark = ".ao_";
            int at = name.IndexOf(mark, StringComparison.Ordinal);
            if (at < 0)
                continue;
            string seq = name.Substring(at + mark.Length);
            const string suffix = "_MFighter";
            if (seq.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                set.Add(seq.Substring(0, seq.Length - suffix.Length));
        }
        return set;
    }

    static bool Matches(string takeName, string race, HashSet<string> actions, out string action)
    {
        action = null;
        string bare = Bare(takeName);
        string suffix = "_" + race;
        if (!bare.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            return false;
        action = bare.Substring(0, bare.Length - suffix.Length);
        if (actions.Contains(action))
            return true;
        // Orc / Shaman takes keep the "ao_" prefix (ao_Atk01_1HS_MOrc) while the
        // fighter set drops it (Atk01_1HS_MFighter); normalise both directions.
        const string prefix = "ao_";
        if (action.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            action = action.Substring(prefix.Length);
            if (actions.Contains(action))
                return true;
        }
        else
        {
            string prefixed = prefix + action;
            if (actions.Contains(prefixed))
            {
                action = prefixed;
                return true;
            }
        }
        action = null;
        return false;
    }

    static int CurveCount(AnimationClip clip)
    {
        if (clip == null)
            return 0;
        return AnimationUtility.GetCurveBindings(clip).Length;
    }

    static string Bare(string takeName)
    {
        if (string.IsNullOrEmpty(takeName))
            return "";
        int bar = takeName.LastIndexOf('|');
        return bar >= 0 ? takeName.Substring(bar + 1) : takeName;
    }
}
