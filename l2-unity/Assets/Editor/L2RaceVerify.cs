#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Verifies that every player race can be resolved exactly the way ModelTable does
/// at runtime: container + faces + hair + animator controller + bone count.
///
///   Unity.exe -batchmode -quit -projectPath . -executeMethod L2RaceVerify.Run
/// </summary>
public static class L2RaceVerify
{
    static readonly string[,] Races =
    {
        { "FElf", "0" }, { "MElf", "1" }, { "MDarkElf", "2" }, { "FDarkElf", "3" },
        { "FDwarf", "4" }, { "MDwarf", "5" }, { "MShaman", "6" }, { "FShaman", "7" },
        { "MOrc", "8" }, { "FOrc", "9" }, { "FMagic", "10" }, { "MMagic", "11" },
        { "FFighter", "12" }, { "MFighter", "13" },
    };

    [MenuItem("L2/Races/Verify Race Assets")]
    public static void Run()
    {
        var sb = new StringBuilder();
        int problems = 0;

        for (int i = 0; i < Races.GetLength(0); i++)
        {
            string race = Races[i, 0];
            int raceId = int.Parse(Races[i, 1]);
            CharacterRaceAnim(raceId, out string folder);

            sb.AppendLine($"--- {raceId,2} {race}  runtimeFolder={folder}");

            for (int k = 0; k < 3; k++)
            {
                string kind = k == 0 ? "User" : k == 1 ? "Player" : "Pawn";
                string path = $"{folder}/{kind}_{race}";
                GameObject go = Resources.Load<GameObject>(path);
                if (go == null)
                {
                    sb.AppendLine($"    {kind}: MISSING ({path})");
                    problems++;
                    continue;
                }

                int bones = CountBones(go);
                int smr = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
                Animator anim = go.GetComponentInChildren<Animator>(true);
                string ctrl = anim == null ? "no-animator"
                    : anim.runtimeAnimatorController == null ? "no-controller"
                    : anim.runtimeAnimatorController.name;
                string raceIdField = ReadRaceId(go);
                // Player_ containers are the local avatar: PlayerSpawner grabs the
                // controller with GetComponentInChildren and PlayerEntity.Initialize
                // dereferences PlayerAnimationController.Instance, so a missing
                // component is a hard login crash (FElf Mystic did exactly that).
                bool hasPlayerCtrl = go.GetComponentInChildren<PlayerAnimationController>(true) != null;
                sb.AppendLine($"    {kind}: bones={bones} smr={smr} ctrl={ctrl} raceId={raceIdField}" +
                              (kind == "Player" ? $" playerCtrl={hasPlayerCtrl}" : string.Empty));
                if (bones < 20) problems++;
                if (ctrl == "no-animator" || ctrl == "no-controller") problems++;
                if (kind == "Player" && !hasPlayerCtrl) problems++;
            }

            int faces = 0;
            for (int f = 0; f < 6; f++)
                if (Resources.Load<GameObject>($"{folder}/Faces/{race}_f_{f}") != null) faces++;
            sb.AppendLine($"    faces={faces}/6");
            if (faces == 0) problems++;

            int hair = 0;
            for (int style = 0; style < 6; style++)
            {
                for (int color = 0; color < 4; color++)
                {
                    if (Resources.Load<GameObject>($"{folder}/Hair/{race}_h_{style}_{color}_ah") != null) hair++;
                    if (Resources.Load<GameObject>($"{folder}/Hair/{race}_h_{style}_{color}_bh") != null) hair++;
                }
            }
            sb.AppendLine($"    hair={hair}/48");
            if (hair == 0) problems++;
        }

        sb.AppendLine($"TOTAL PROBLEMS = {problems}");
        sb.AppendLine();
        VerifyArmorPrefabs(sb);
        int loopProblems = VerifyLocomotionLoops(sb);
        sb.AppendLine($"LOOP PROBLEMS = {loopProblems}");
        sb.AppendLine();
        problems += loopProblems;

        System.IO.File.WriteAllText("Temp/race_verify.txt", sb.ToString());
        Debug.Log("[RACE_VERIFY]\n" + sb);
        if (problems > 0)
            EditorApplication.Exit(2);
    }

    /// <summary>
    /// Locomotion clips (wait_/walk_/run_/atkwait_/Strider) must have Loop Time enabled, otherwise
    /// the state clamps on its last frame and running/walking freezes after a single cycle.
    /// MFighter is the reference: it was the only rig authored with looping enabled.
    /// </summary>
    static int VerifyLocomotionLoops(StringBuilder sb)
    {
        const string root = "Assets/Resources/Data/Animations";
        int problems = 0;

        for (int i = 0; i < Races.GetLength(0); i++)
        {
            string race = Races[i, 0];
            string pkg = ArmorPackageOf(race);
            string dir = $"{root}/{pkg}/{race}/Clips";
            if (!AssetDatabase.IsValidFolder(dir))
            {
                sb.AppendLine($"    {race} LOOP dir missing ({dir})");
                problems++;
                continue;
            }

            int loco = 0;
            int notLooping = 0;
            var offenders = new StringBuilder();

            string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { dir });
            for (int g = 0; g < guids.Length; g++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[g]);
                if (!path.EndsWith(".anim", System.StringComparison.OrdinalIgnoreCase))
                    continue;

                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null)
                    continue;

                string action = ActionOfClip(clip.name, race);
                if (!IsLocomotionAction(action))
                    continue;

                loco++;
                if (AnimationUtility.GetAnimationClipSettings(clip).loopTime)
                    continue;

                notLooping++;
                offenders.Append(' ').Append(action);
            }

            sb.AppendLine($"    {race} LOOP locomotion={loco} notLooping={notLooping}" +
                          (notLooping > 0 ? " ->" + offenders : ""));
            problems += notLooping;
        }

        return problems;
    }

    static bool IsLocomotionAction(string action)
    {
        if (string.IsNullOrEmpty(action))
            return false;

        if (action.StartsWith("atkwait_", System.StringComparison.OrdinalIgnoreCase) ||
            action.StartsWith("wait_", System.StringComparison.OrdinalIgnoreCase) ||
            action.StartsWith("walk_", System.StringComparison.OrdinalIgnoreCase) ||
            action.StartsWith("run_", System.StringComparison.OrdinalIgnoreCase))
            return true;

        return string.Equals(action, "Strider", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(action, "Walk_Cat", System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>{Body}.ao_{Action}_{Race} -> {Action}</summary>
    static string ActionOfClip(string clipName, string race)
    {
        if (string.IsNullOrEmpty(clipName))
            return null;

        int slash = clipName.LastIndexOf('|');
        string bare = slash >= 0 ? clipName.Substring(slash + 1) : clipName;

        const string marker = ".ao_";
        int at = bare.IndexOf(marker, System.StringComparison.OrdinalIgnoreCase);
        string action = at >= 0 ? bare.Substring(at + marker.Length) : bare;

        string suffix = "_" + race;
        if (action.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase))
            action = action.Substring(0, action.Length - suffix.Length);

        return string.IsNullOrEmpty(action) ? null : action;
    }

    /// Every {Race}_mXXX_{b,u,l,g} prefab must have a material with a real texture.
    static void VerifyArmorPrefabs(StringBuilder sb)
    {
        for (int i = 0; i < Races.GetLength(0); i++)
        {
            string race = Races[i, 0];
            string pkg = ArmorPackageOf(race);
            string[] guids = AssetDatabase.FindAssets($"t:Prefab {race}_m", new[] { $"Assets/Resources/Data/Animations/{pkg}" });

            int ok = 0, noMat = 0, noTex = 0, noRenderer = 0;
            for (int g = 0; g < guids.Length; g++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[g]);
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (!name.StartsWith(race + "_m") || name.Contains("_m00_") || name.EndsWith("_f"))
                    continue;

                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null)
                    continue;
                Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) { noRenderer++; continue; }

                bool good = false;
                for (int r = 0; r < rs.Length; r++)
                {
                    Material m = rs[r].sharedMaterial;
                    if (m == null) { noMat++; break; }
                    if (m.mainTexture == null) { noTex++; break; }
                    good = true;
                }
                if (good) ok++;
            }
            sb.AppendLine($"    {race} ARMOR ok={ok} noMaterial={noMat} noTexture={noTex} noRenderer={noRenderer}");
        }
    }

    static string ArmorPackageOf(string race)
    {
        switch (race)
        {
            case "MOrc":
            case "FOrc": return "Orc";
            case "MShaman":
            case "FShaman": return "Shaman";
            case "FElf":
            case "MElf": return "Elf";
            case "MDarkElf":
            case "FDarkElf": return "DarkElf";
            case "FDwarf":
            case "MDwarf": return "Dwarf";
            case "FMagic":
            case "MMagic": return "Magic";
            default: return "Fighter";
        }
    }

    static void CharacterRaceAnim(int raceId, out string folder)
    {
        CharacterRace race = CharacterRaceParser.ParseRace((CharacterRaceAnimation)raceId);
        folder = "Data/Animations/" + race + "/" + (CharacterRaceAnimation)raceId;
    }

    static int CountBones(GameObject go)
    {
        int bones = 0;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (n.StartsWith("bip01", System.StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("Bip01", System.StringComparison.Ordinal) ||
                n.StartsWith("Weapon_", System.StringComparison.Ordinal) ||
                n.StartsWith("Shoulder_", System.StringComparison.Ordinal) ||
                n.StartsWith("Dummy", System.StringComparison.Ordinal))
                bones++;
        }
        return bones;
    }

    static string ReadRaceId(GameObject go)
    {
        MonoBehaviour[] bs = go.GetComponents<MonoBehaviour>();
        for (int i = 0; i < bs.Length; i++)
        {
            if (bs[i] == null) continue;
            SerializedObject so = new SerializedObject(bs[i]);
            SerializedProperty p = so.FindProperty("_raceId");
            if (p != null && p.propertyType == SerializedPropertyType.Enum)
                return p.enumValueIndex.ToString();
        }
        return "n/a";
    }
}
#endif
