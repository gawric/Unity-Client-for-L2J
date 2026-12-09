using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Mirrors AnimationClip "Loop Time" from the known-good MFighter reference set to every other
/// race clip set, limited to the locomotion families.
/// <para>
/// Why: <see cref="ExtractRaceClips"/> copies curves and clip settings from the source FBX take, but
/// the ported races were imported with loopTime disabled. Locomotion states (wait_*, walk_*, run_*,
/// atkwait_*, Strider) then clamp on their last frame instead of wrapping, so running/walking plays a
/// single cycle and freezes. MFighter - the only verified rig - has loopTime enabled for all of them.
/// </para>
/// Combat / magic clips (Atk*, SpAtk*, Cast*, Magic*) are deliberately left untouched: their length
/// drives attack timing and they carry OnAnimationComplete events that must fire once per swing.
/// <para>
/// Unity.exe -batchmode -nographics -quit -executeMethod L2ClipLoopSync.Run
/// Unity.exe -batchmode -nographics -quit -executeMethod L2ClipLoopSync.Verify
/// </para>
/// </summary>
public static class L2ClipLoopSync
{
    const string AnimRoot = "Assets/Resources/Data/Animations";

    /// <summary>Reference race - the only rig that is verified working in game.</summary>
    const string ReferenceRace = "MFighter";

    /// <summary>
    /// Player races only. NPC clip folders live under the same root and must not be touched.
    /// </summary>
    static readonly string[] PlayerRaces =
    {
        "FFighter", "MFighter",
        "FElf", "MElf",
        "FDarkElf", "MDarkElf",
        "FDwarf", "MDwarf",
        "FOrc", "MOrc",
        "FShaman", "MShaman",
        "FMagic", "MMagic",
    };

    /// <summary>Actions that must wrap: idle, walk, run and the post-attack idle.</summary>
    static readonly string[] LoopFamilyPrefixes =
    {
        "atkwait_", // before wait_
        "wait_",
        "walk_",
        "run_",
    };

    static readonly string[] LoopFamilyExact =
    {
        "strider",
        "walk_cat",
    };

    struct ClipEntry
    {
        public string Path;
        public string Race;
        public string Action;
        public AnimationClip Clip;
        public bool Loop;
    }

    public static void Run()
    {
        try
        {
            int changed = Sync(false);
            Debug.Log("[CLIP_LOOP] run done changed=" + changed);
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogError("[CLIP_LOOP] " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static void Verify()
    {
        try
        {
            Sync(true);
            Debug.Log("[CLIP_LOOP] verify done");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogError("[CLIP_LOOP] " + ex);
            EditorApplication.Exit(1);
        }
    }

    static int Sync(bool dryRun)
    {
        List<ClipEntry> all = Collect();
        var byRace = new Dictionary<string, List<ClipEntry>>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < all.Count; i++)
        {
            ClipEntry e = all[i];
            if (!byRace.TryGetValue(e.Race, out List<ClipEntry> list))
            {
                list = new List<ClipEntry>();
                byRace[e.Race] = list;
            }
            list.Add(e);
        }

        if (!byRace.TryGetValue(ReferenceRace, out List<ClipEntry> reference))
        {
            Debug.LogError("[CLIP_LOOP] reference set " + ReferenceRace + " not found");
            return 0;
        }

        // Reference value per locomotion action. All are expected to be true; the dictionary keeps
        // the tool honest if the reference set ever changes.
        var refLoop = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        int refLocomotion = 0;
        for (int i = 0; i < reference.Count; i++)
        {
            if (!IsLoopFamilyAction(reference[i].Action))
                continue;

            refLoop[reference[i].Action] = reference[i].Loop;
            refLocomotion++;
            if (!reference[i].Loop)
                Debug.LogWarning("[CLIP_LOOP] reference " + reference[i].Action + " is NOT looping");
        }

        Debug.Log("[CLIP_LOOP] reference " + ReferenceRace +
                  " total=" + reference.Count +
                  " locomotion=" + refLocomotion +
                  " looped=" + CountTrue(refLoop));

        int changed = 0;
        int untouched = 0;
        var report = new StringBuilder();

        foreach (var pair in byRace)
        {
            string race = pair.Key;
            List<ClipEntry> clips = pair.Value;
            int raceChanged = 0;

            for (int i = 0; i < clips.Count; i++)
            {
                ClipEntry e = clips[i];
                if (!IsLoopFamilyAction(e.Action))
                {
                    untouched++;
                    continue;
                }

                // Locomotion must wrap; MFighter is the source of truth when it has the action.
                bool wanted = !refLoop.TryGetValue(e.Action, out bool referenceValue) || referenceValue;

                if (e.Loop == wanted)
                    continue;

                report.Append("  ").Append(race).Append(' ').Append(e.Action)
                      .Append(' ').Append(e.Loop ? "1" : "0").Append("->")
                      .Append(wanted ? "1" : "0").Append('\n');

                if (!dryRun)
                    Apply(e.Clip, wanted);

                raceChanged++;
            }

            if (raceChanged > 0)
                Debug.Log("[CLIP_LOOP] " + race + " changed=" + raceChanged);

            changed += raceChanged;
        }

        if (report.Length > 0)
            Debug.Log("[CLIP_LOOP] changes:\n" + report.ToString().TrimEnd('\n'));

        if (!dryRun && changed > 0)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        Debug.Log("[CLIP_LOOP] " + (dryRun ? "DRY " : "") +
                  "clips=" + all.Count +
                  " locomotion_changed=" + changed +
                  " non_locomotion_untouched=" + untouched);

        if (dryRun && changed > 0)
            Debug.LogWarning("[CLIP_LOOP] " + changed + " locomotion clips still differ from " + ReferenceRace);

        return changed;
    }

    static bool IsPlayerRace(string race)
    {
        for (int i = 0; i < PlayerRaces.Length; i++)
        {
            if (string.Equals(PlayerRaces[i], race, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    static bool IsLoopFamilyAction(string action)
    {
        if (string.IsNullOrEmpty(action))
            return false;

        for (int i = 0; i < LoopFamilyPrefixes.Length; i++)
        {
            if (action.StartsWith(LoopFamilyPrefixes[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }

        for (int i = 0; i < LoopFamilyExact.Length; i++)
        {
            if (string.Equals(action, LoopFamilyExact[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    static void Apply(AnimationClip clip, bool loop)
    {
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;

        // The reference set keeps every blend flag off; wrapping is a hard time wrap.
        if (loop)
        {
            settings.loopBlend = false;
            settings.loopBlendOrientation = false;
            settings.loopBlendPositionY = false;
            settings.loopBlendPositionXZ = false;
        }

        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
    }

    static int CountTrue(Dictionary<string, bool> map)
    {
        int n = 0;
        foreach (var pair in map)
        {
            if (pair.Value)
                n++;
        }
        return n;
    }

    static List<ClipEntry> Collect()
    {
        var result = new List<ClipEntry>();

        // Locate every ".../Clips" folder that holds a per-race clip set.
        string[] clipGuids = AssetDatabase.FindAssets("t:AnimationClip", new[] { AnimRoot });
        var seenFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < clipGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(clipGuids[i]);
            if (!path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase))
                continue;

            string dir = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(dir) || !seenFolders.Add(dir))
                continue;

            string race = RaceOfFolder(dir);
            if (race == null || !IsPlayerRace(race))
                continue;

            string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { dir });
            for (int g = 0; g < guids.Length; g++)
            {
                string clipPath = AssetDatabase.GUIDToAssetPath(guids[g]);
                if (!clipPath.EndsWith(".anim", StringComparison.OrdinalIgnoreCase))
                    continue;

                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (clip == null)
                    continue;

                string action = ActionOfClip(clip.name, race);
                if (action == null)
                {
                    Debug.LogWarning("[CLIP_LOOP] cannot parse action from " + clip.name);
                    continue;
                }

                result.Add(new ClipEntry
                {
                    Path = clipPath,
                    Race = race,
                    Action = action,
                    Clip = clip,
                    Loop = AnimationUtility.GetAnimationClipSettings(clip).loopTime,
                });
            }
        }

        return result;
    }

    /// <summary>Race id == name of the folder that contains the Clips folder (e.g. MDwarf).</summary>
    static string RaceOfFolder(string clipsFolder)
    {
        int slash = clipsFolder.LastIndexOf('/');
        if (slash <= 0)
            return null;

        string parent = clipsFolder.Substring(0, slash);
        int prev = parent.LastIndexOf('/');
        string race = prev >= 0 ? parent.Substring(prev + 1) : parent;
        return string.IsNullOrEmpty(race) ? null : race;
    }

    /// <summary>{Body}.ao_{Action}_{Race} -> {Action}</summary>
    static string ActionOfClip(string clipName, string race)
    {
        if (string.IsNullOrEmpty(clipName))
            return null;

        int slash = clipName.LastIndexOf('|');
        string bare = slash >= 0 ? clipName.Substring(slash + 1) : clipName;

        const string marker = ".ao_";
        int at = bare.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        string action = at >= 0 ? bare.Substring(at + marker.Length) : bare;

        string suffix = "_" + race;
        if (action.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            action = action.Substring(0, action.Length - suffix.Length);

        return string.IsNullOrEmpty(action) ? null : action;
    }
}
