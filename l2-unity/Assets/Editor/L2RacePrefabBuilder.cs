#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Builds / repairs every player-race prefab set from the FBX + clip data:
/// {Race}_anim_user, {Race}_anim_player, Faces, Hair, armor pieces and the
/// User_/Player_/Pawn_ containers that ModelTable loads by resource path.
///
///   Unity.exe -batchmode -quit -projectPath . -executeMethod L2RacePrefabBuilder.BuildAll
///
/// Path rules (must match ModelTable):
///   runtime folder = Data/Animations/{CharacterRaceParser.ParseRace(raceId)}/{raceId}
///   armor prefabs  = Data/Animations/{Armorgrp package}/{asset}
/// Shaman is parsed as CharacterRace.Orc, so its runtime assets live in Orc/MShaman
/// while the meshes/materials stay in the Shaman package.
/// </summary>
public static class L2RacePrefabBuilder
{
    const string AnimRoot = "Assets/Resources/Data/Animations";
    const string PlayerOverride = "Assets/Resources/Data/Animations/Animator/Player";
    const string PlayerBasic = "Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.controller";
    const string SysTexRoot = "Assets/Resources/Data/SysTextures";
    const string FaceTexFolder = "Assets/Resources/Data/SysTextures/LineageFaceTex";

    const int StubSize = 20000;

    // ---- race table -------------------------------------------------------
    sealed class RaceInfo
    {
        public string Race;        // prefab stem
        public int RaceId;
        public string ArmorPackage; // package that holds {Race}_mXXX_*.fbx + armor prefabs
        public string RuntimeRace;  // CharacterRace folder used by ModelTable

        public RaceInfo(string race, int raceId, string armorPackage, string runtimeRace)
        {
            Race = race;
            RaceId = raceId;
            ArmorPackage = armorPackage;
            RuntimeRace = runtimeRace;
        }

        public string RuntimeFolder => $"{AnimRoot}/{RuntimeRace}/{Race}";
        public string ArmorFolder => $"{AnimRoot}/{ArmorPackage}";
    }

    static readonly RaceInfo[] AllRaces =
    {
        new RaceInfo("FElf", 0, "Elf", "Elf"),
        new RaceInfo("MElf", 1, "Elf", "Elf"),
        new RaceInfo("MDarkElf", 2, "DarkElf", "DarkElf"),
        new RaceInfo("FDarkElf", 3, "DarkElf", "DarkElf"),
        new RaceInfo("FDwarf", 4, "Dwarf", "Dwarf"),
        new RaceInfo("MDwarf", 5, "Dwarf", "Dwarf"),
        new RaceInfo("MShaman", 6, "Shaman", "Orc"),
        new RaceInfo("FShaman", 7, "Shaman", "Orc"),
        new RaceInfo("MOrc", 8, "Orc", "Orc"),
        new RaceInfo("FOrc", 9, "Orc", "Orc"),
        new RaceInfo("FMagic", 10, "Magic", "Human"),
        new RaceInfo("MMagic", 11, "Magic", "Human"),
        new RaceInfo("FFighter", 12, "Fighter", "Human"),
        new RaceInfo("MFighter", 13, "Fighter", "Human"),
    };

    // ---------------------------------------------------------------- entry
    [MenuItem("L2/Races/Build All Missing Race Content")]
    public static void BuildAllMenu() => BuildAll();

    public static void BuildAll()
    {
        var log = new List<string>();
        try
        {
            // Overrides first: CreateAnimPrefab needs the controller asset to exist.
            BuildPlayerOverrides(log);

            for (int i = 0; i < AllRaces.Length; i++)
                BuildRace(AllRaces[i], log);

            RepairContainers(log);
            RebindAnimControllers(log);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RACE_PREFAB] done\n" + string.Join("\n", log));
        }
        catch (Exception ex)
        {
            Debug.LogError("[RACE_PREFAB] " + ex);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>Creates only absent armor and shield prefabs; rigs, clips and containers are untouched.</summary>
    [MenuItem("L2/Races/Build Missing Armor And Shields Only")]
    public static void BuildMissingArmorMenu() => BuildMissingArmor(false);

    public static void BuildMissingArmorFromCommandLine() => BuildMissingArmor(true);

    static void BuildMissingArmor(bool exitEditor)
    {
        int exitCode = 0;
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var log = new List<string>();
            int built = 0;
            for (int i = 0; i < AllRaces.Length; i++)
            {
                RaceInfo race = AllRaces[i];
                int count = BuildArmorPrefabs(race, log);
                built += count;
                log.Add($"{race.Race}: armor prefabs built={count}");
            }

            int shields = BuildMissingShieldPrefabs(log);
            built += shields;
            log.Add($"LineageNPCWeapons: shield prefabs built={shields}");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[RACE_PREFAB] missing armor done built={built}\n" + string.Join("\n", log));
        }
        catch (Exception ex)
        {
            Debug.LogError("[RACE_PREFAB] missing armor " + ex);
            exitCode = 1;
        }
        finally
        {
            if (exitEditor)
                EditorApplication.Exit(exitCode);
        }
    }

    static int BuildMissingShieldPrefabs(List<string> log)
    {
        const string folder = AnimRoot + "/LineageNPCWeapons";
        const string matFolder = SysTexRoot + "/LineageMonstersTex7/Materials";
        string[,] required =
        {
            { "centaur_warload_sheild", "centaurs_warload_t02" },
            { "tigar_jewel_m00_wp", "tigar_jewel_t00" },
            { "tigar_shield_m00_wp", "tigar_shield_t00" },
            { "tigar_sigil_m00_wp", "tigar_sigil_t00" },
        };

        int built = 0;
        for (int i = 0; i < required.GetLength(0); i++)
        {
            string asset = required[i, 0];
            string prefabPath = $"{folder}/{asset}.prefab";
            if (File.Exists(prefabPath) && new FileInfo(prefabPath).Length > 400)
                continue;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>($"{matFolder}/{required[i, 1]}.mat");
            if (mat == null)
            {
                log.Add($"  SHIELD-MAT-MISS {asset}");
                continue;
            }

            string fbxPath = $"{folder}/{asset}.fbx";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath) == null)
            {
                log.Add($"  SHIELD-FBX-MISS {asset}");
                continue;
            }

            BuildWrappedMeshPrefab(asset, fbxPath, mat, prefabPath, "User");
            if (File.Exists(prefabPath))
                built++;
        }
        return built;
    }

    /// <summary>Repairs only MFighter's local-player rig; no other race assets are rebuilt.</summary>
    public static void RepairMFighterPlayerFromCommandLine()
    {
        int exitCode = 0;
        try
        {
            RaceInfo race = null;
            for (int i = 0; i < AllRaces.Length; i++)
            {
                if (AllRaces[i].Race == "MFighter")
                {
                    race = AllRaces[i];
                    break;
                }
            }
            if (race == null)
                throw new InvalidOperationException("MFighter race definition is missing");

            string animFbx = FindAnimFbx(race);
            if (animFbx == null)
                throw new InvalidOperationException("MFighter anim FBX is missing");

            // Player_MFighter references the historical Fighter-package prefab by GUID.
            // Rebuilding the shorter Human runtime path creates an unused duplicate.
            string playerPath = $"{race.ArmorFolder}/{race.Race}/{race.Race}_anim_player.prefab";
            if (!File.Exists(playerPath))
                playerPath = $"{race.RuntimeFolder}/{race.Race}_anim_player.prefab";
            CreateAnimPrefab(race, animFbx, playerPath, LoadOverride(race.Race), true);

            string unusedRuntimeCopy = $"{race.RuntimeFolder}/{race.Race}_anim_player.prefab";
            if (!string.Equals(unusedRuntimeCopy, playerPath, StringComparison.OrdinalIgnoreCase) &&
                File.Exists(unusedRuntimeCopy))
                AssetDatabase.DeleteAsset(unusedRuntimeCopy);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[RACE_PREFAB] MFighter player rig rebuilt at " + playerPath + " from " + animFbx);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            exitCode = 1;
        }
        finally
        {
            EditorApplication.Exit(exitCode);
        }
    }

    // ------------------------------------------------------------- one race
    static void BuildRace(RaceInfo race, List<string> log)
    {
        EnsureFolder(race.RuntimeFolder);
        EnsureFolder($"{race.RuntimeFolder}/Faces");
        EnsureFolder($"{race.RuntimeFolder}/Hair");

        int armor = BuildArmorPrefabs(race, log);
        bool anim = BuildAnimPrefabs(race, log);
        int faces = BuildFacePrefabs(race, log);
        int hair = BuildHairPrefabs(race, log);
        bool containers = BuildContainers(race, log);

        log.Add($"{race.Race} id={race.RaceId} armor={armor} anim={anim} faces={faces} hair={hair} containers={containers}");
    }

    // --------------------------------------------------------------- armor
    static int BuildArmorPrefabs(RaceInfo race, List<string> log)
    {
        string armorFolder = race.ArmorFolder;
        if (!Directory.Exists(armorFolder))
            return 0;

        int built = 0;
        string[] files = Directory.GetFiles(armorFolder, race.Race + "_*.fbx");
        for (int i = 0; i < files.Length; i++)
        {
            string fbx = files[i].Replace('\\', '/');
            string asset = Path.GetFileNameWithoutExtension(fbx);
            if (!IsArmorPiece(asset, race.Race))
                continue;

            string prefabPath = $"{armorFolder}/{asset}.prefab";
            if (File.Exists(prefabPath) && new FileInfo(prefabPath).Length > 400)
                continue;

            Material mat = FindArmorMaterial(race.Race, asset);
            if (mat == null)
            {
                log.Add($"  MAT-MISS {asset}");
                continue;
            }

            BuildWrappedMeshPrefab(asset, fbx, mat, prefabPath, "User");
            built++;
        }
        return built;
    }

    static bool IsArmorPiece(string asset, string race)
    {
        if (!asset.StartsWith(race, StringComparison.OrdinalIgnoreCase))
            return false;
        // face meshes are wrapped by BuildFacePrefabs
        if (asset.EndsWith("_f", StringComparison.OrdinalIgnoreCase))
            return false;
        // hair meshes are wrapped by BuildHairPrefabs
        if (asset.IndexOf("_m00_", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        return true;
    }

    /// {Race}_m{NNN}_{slot} -> {Race}_m{NNN}_t{TT}_{slot}.mat
    /// Naked skin pieces use t1000 (the colour-independent skin texture).
    static Material FindArmorMaterial(string race, string asset)
    {
        string matDir = $"{SysTexRoot}/{race}/Materials";
        if (!Directory.Exists(matDir))
            return null;

        string[] parts = asset.Split('_');
        if (parts.Length < 3)
            return null;
        string mesh = parts[1];   // m000 / m001
        string slot = parts[2];   // b / u / l / g

        Material naked = AssetDatabase.LoadAssetAtPath<Material>(
            $"{matDir}/{race}_{mesh}_t1000_{slot}.mat");
        if (naked != null)
            return naked;

        // Preferred starter armour texture, then anything that exists.
        int[] order = { 2, 1, 4, 3, 0, 5, 6, 9, 10, 18, 30, 50, 52, 55 };
        for (int i = 0; i < order.Length; i++)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(
                $"{matDir}/{race}_{mesh}_t{order[i]:00}_{slot}.mat");
            if (m != null)
                return m;
        }

        // Last resort: any {Race}_{mesh}_t*_{slot}.mat
        string[] guids = AssetDatabase.FindAssets($"{race}_{mesh}_t", new[] { matDir });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!path.EndsWith($"_{slot}.mat", StringComparison.OrdinalIgnoreCase))
                continue;
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null)
                return m;
        }
        return null;
    }

    // ---------------------------------------------------- anim_user / player
    static bool BuildAnimPrefabs(RaceInfo race, List<string> log)
    {
        string userPath = $"{race.RuntimeFolder}/{race.Race}_anim_user.prefab";
        string playerPath = $"{race.RuntimeFolder}/{race.Race}_anim_player.prefab";

        string existingUser = FindExistingRig(race.Race, false);
        string existingPlayer = FindExistingRig(race.Race, true);

        bool needUser = existingUser == null;
        // A player rig is NOT optional: Player_ containers nest it and the clips'
        // events plus PlayerSpawner need PlayerAnimationController on the Animator
        // GameObject. FElf only had a user rig, so its Player container reused it
        // and spawning the Elf Mystic threw a NullReferenceException.
        bool needPlayer = IsStubOrMissing(existingPlayer) ||
            (race.Race == "MFighter" && !HasExpectedAnimSkeleton(existingPlayer, race.Race));

        if (!needUser && !needPlayer)
            return false;

        string animFbx = FindAnimFbx(race);
        if (animFbx == null)
        {
            log.Add($"  ANIM-SKIP {race.Race}: no anim fbx");
            return false;
        }

        AnimatorOverrideController ov = LoadOverride(race.Race);
        if (needUser)
        {
            CreateAnimPrefab(race, animFbx, existingUser ?? userPath, ov, false);
            existingUser = userPath;
        }
        if (needPlayer)
        {
            CreateAnimPrefab(race, animFbx, existingPlayer != null && existingPlayer != userPath ? existingPlayer : playerPath, ov, true);
        }
        return true;
    }

    static bool HasExpectedAnimSkeleton(string prefabPath, string race)
    {
        if (IsStubOrMissing(prefabPath))
            return false;
        GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (root == null)
            return false;
        Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < transforms.Length; i++)
        {
            string name = transforms[i].name;
            if (name.EndsWith(".ao", StringComparison.OrdinalIgnoreCase) &&
                name.StartsWith(race + "_", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// Prefab references are by GUID, so an existing rig anywhere in the project is
    /// reusable even when it lives outside the runtime folder (MFighter does).
    static string FindExistingRig(string race, bool isPlayer)
    {
        string want = $"{race}_anim_{(isPlayer ? "player" : "user")}.prefab";
        string[] guids = AssetDatabase.FindAssets($"t:Prefab {race}_anim");
        string best = null;
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!path.EndsWith("/" + want, StringComparison.OrdinalIgnoreCase))
                continue;
            if (IsStubOrMissing(path))
                continue;
            if (best == null || path.Length < best.Length)
                best = path;
        }
        return best;
    }

    static string FindAnimFbx(RaceInfo race)
    {
        string[] candidates =
        {
            $"{race.RuntimeFolder}/Models/anim/{race.Race}_anim.fbx",
            $"{race.RuntimeFolder}/Models/anim/{race.Race}_anim_user.fbx",
            $"{race.RuntimeFolder}/Models/{race.Race}_anim.fbx",
            $"{race.RuntimeFolder}/Models/{race.Race}_anim_user.fbx",
            $"{race.ArmorFolder}/{race.Race}/Models/anim/{race.Race}_anim.fbx",
            $"{race.ArmorFolder}/{race.Race}/Models/anim/{race.Race}_anim_user.fbx",
            $"{race.ArmorFolder}/{race.Race}/Models/{race.Race}_anim.fbx",
            $"{race.ArmorFolder}/{race.Race}/Models/{race.Race}_anim_user.fbx",
        };
        for (int i = 0; i < candidates.Length; i++)
            if (File.Exists(candidates[i]))
                return candidates[i];
        return null;
    }

    static bool IsStubOrMissing(string prefabPath)
    {
        if (!File.Exists(prefabPath))
            return true;
        return new FileInfo(prefabPath).Length < StubSize;
    }

    static AnimatorOverrideController LoadOverride(string race)
    {
        return AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>($"{PlayerOverride}/{race}.overrideController");
    }

    static void CreateAnimPrefab(
        RaceInfo race,
        string animFbx,
        string prefabPath,
        AnimatorOverrideController ov,
        bool isPlayer)
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(animFbx);
        if (model == null)
        {
            Debug.LogError("[RACE_PREFAB] can't load " + animFbx);
            return;
        }

        string stem = race.Race + (isPlayer ? "_anim_player" : "_anim_user");
        GameObject root = new GameObject(stem);
        root.layer = 6;
        root.tag = "User";

        // Object.Instantiate (NOT PrefabUtility.InstantiatePrefab) so the children are
        // plain objects we may re-parent; re-parenting a prefab instance transform is
        // what silently produced the 3 KB stub prefabs before.
        GameObject copy = UnityEngine.Object.Instantiate(model);
        copy.name = stem;

        while (copy.transform.childCount > 0)
        {
            Transform child = copy.transform.GetChild(0);
            // keep the FBX TRS (rotation ~ -90 on X, scale 100) - MFighter relies on it
            child.SetParent(root.transform, false);
        }
        UnityEngine.Object.DestroyImmediate(copy);

        // The anim rig only supplies bones; the armour prefabs draw the body mesh.
        // MFighter keeps m_Mesh = 0 but a full m_Bones list, so capture the bones
        // first, clear the mesh, then restore the bind list.
        SkinnedMeshRenderer[] smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < smrs.Length; i++)
        {
            Transform[] bones = smrs[i].bones;
            Transform rootBone = smrs[i].rootBone;
            Material[] mats = smrs[i].sharedMaterials;

            smrs[i].sharedMesh = null;

            if (bones != null && bones.Length > 0)
                smrs[i].bones = bones;
            if (rootBone != null)
                smrs[i].rootBone = rootBone;
            if (mats != null && mats.Length > 0)
                smrs[i].sharedMaterials = mats;
        }

        // NOTE: UnityEngine.Object overloads == but NOT ??, so do not use the
        // null-coalescing operator on components.
        Animator animator = root.GetComponent<Animator>();
        if (animator == null)
            animator = root.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.avatar = null;
        animator.runtimeAnimatorController = ov;

        if (root.GetComponent<SkinnedMeshSync>() == null)
            root.AddComponent<SkinnedMeshSync>();
        if (root.GetComponent<SurfaceDetector>() == null)
            root.AddComponent<SurfaceDetector>();
        if (isPlayer)
        {
            if (root.GetComponent<PlayerAnimationController>() == null)
                root.AddComponent<PlayerAnimationController>();
        }
        else if (root.GetComponent<CharacterAnimationAudioHandler>() == null)
        {
            root.AddComponent<CharacterAnimationAudioHandler>();
        }

        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    // --------------------------------------------------------------- faces
    static int BuildFacePrefabs(RaceInfo race, List<string> log)
    {
        int built = 0;
        string[] grid = { "m000", "m001" };
        int index = 0;

        for (int g = 0; g < grid.Length && index < 6; g++)
        {
            string fbx = $"{race.RuntimeFolder}/{race.Race}_{grid[g]}_f.fbx";
            if (!File.Exists(fbx))
                fbx = $"{race.ArmorFolder}/{race.Race}/{race.Race}_{grid[g]}_f.fbx";
            if (!File.Exists(fbx))
                continue;

            // every face texture of that mesh becomes one f_N slot
            string matDir = $"{SysTexRoot}/LineageFaceTex/Materials";
            if (!Directory.Exists(matDir))
                break;

            var texIndices = new List<int>();
            string[] guids = AssetDatabase.FindAssets($"{race.Race}_{grid[g]}_t", new[] { matDir });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                string name = Path.GetFileNameWithoutExtension(path);
                if (!name.StartsWith($"{race.Race}_{grid[g]}_t", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!name.EndsWith("_f", StringComparison.OrdinalIgnoreCase))
                    continue;
                string[] p = name.Split('_');
                if (p.Length < 4 || !int.TryParse(p[2].Substring(1), out int ti))
                    continue;
                if (!texIndices.Contains(ti))
                    texIndices.Add(ti);
            }
            texIndices.Sort();

            for (int t = 0; t < texIndices.Count && index < 6; t++)
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(
                    $"{matDir}/{race.Race}_{grid[g]}_t{texIndices[t]:00}_f.mat");
                if (mat == null)
                    continue;

                string prefabPath = $"{race.RuntimeFolder}/Faces/{race.Race}_f_{index}.prefab";
                if (!File.Exists(prefabPath))
                {
                    BuildWrappedMeshPrefab($"{race.Race}_f_{index}", fbx, mat, prefabPath, "User");
                    built++;
                }
                else
                {
                    RepointMaterial(prefabPath, mat);
                }
                index++;
            }
        }
        return built;
    }

    // ---------------------------------------------------------------- hair
    static int BuildHairPrefabs(RaceInfo race, List<string> log)
    {
        // {Race}_m{style}_m00_bh.fbx  (orc / shaman only ship the _bh variant;
        // the _ah slot reuses the same mesh + material, like the dwarf races)
        var styles = new SortedDictionary<int, string>();
        string[] dirs = { race.RuntimeFolder, $"{race.ArmorFolder}/{race.Race}" };
        for (int d = 0; d < dirs.Length; d++)
        {
            if (!Directory.Exists(dirs[d]))
                continue;
            string[] files = Directory.GetFiles(dirs[d], $"{race.Race}_m*_m00_*.fbx");
            for (int i = 0; i < files.Length; i++)
            {
                string stem = Path.GetFileNameWithoutExtension(files[i]);
                string[] p = stem.Split('_');
                if (p.Length < 4)
                    continue;
                if (!int.TryParse(p[1].Substring(1), out int style))
                    continue;
                if (string.Equals(p[p.Length - 1], "ah", StringComparison.OrdinalIgnoreCase))
                    continue; // prefer the bh mesh as the shared source
                if (!styles.ContainsKey(style))
                    styles[style] = files[i].Replace('\\', '/');
            }
        }

        string matDir = $"{SysTexRoot}/{race.Race}/Materials";
        int built = 0;
        foreach (KeyValuePair<int, string> kv in styles)
        {
            for (int color = 0; color < 4; color++)
            {
                Material mat = null;
                for (int t = 0; t < 8 && mat == null; t++)
                {
                    mat = AssetDatabase.LoadAssetAtPath<Material>(
                        $"{matDir}/{race.Race}_m{kv.Key:000}_t{t:00}_m00_bh.mat");
                }
                if (mat == null)
                    continue;

                for (int s = 0; s < 2; s++)
                {
                    string suffix = s == 0 ? "ah" : "bh";
                    string prefabPath = $"{race.RuntimeFolder}/Hair/{race.Race}_h_{kv.Key}_{color}_{suffix}.prefab";
                    if (File.Exists(prefabPath))
                    {
                        RepointMaterial(prefabPath, mat);
                        continue;
                    }
                    BuildWrappedMeshPrefab($"{race.Race}_h_{kv.Key}_{color}_{suffix}",
                        kv.Value, mat, prefabPath, "User");
                    built++;
                }
            }
        }
        return built;
    }

    // ---------------------------------------------------------- wrappers
    static void BuildWrappedMeshPrefab(string name, string fbxPath, Material mat, string prefabPath, string tag)
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (model == null)
        {
            Debug.LogError("[RACE_PREFAB] can't load " + fbxPath);
            return;
        }

        GameObject root = new GameObject(name);
        root.layer = 6;
        root.tag = tag;

        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        inst.name = name;
        inst.transform.SetParent(root.transform, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;

        ApplyMaterial(root, mat);

        EnsureFolderForFile(prefabPath);
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    static void ApplyMaterial(GameObject root, Material mat)
    {
        if (mat == null)
            return;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] slots = renderers[i].sharedMaterials;
            if (slots == null || slots.Length == 0)
            {
                renderers[i].sharedMaterial = mat;
                continue;
            }
            for (int s = 0; s < slots.Length; s++)
                slots[s] = mat;
            renderers[i].sharedMaterials = slots;
        }
    }

    static void RepointMaterial(string prefabPath, Material mat)
    {
        if (mat == null)
            return;
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        bool changed = false;
        try
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] slots = renderers[i].sharedMaterials;
                if (slots == null || slots.Length == 0)
                {
                    if (renderers[i].sharedMaterial != mat)
                    {
                        renderers[i].sharedMaterial = mat;
                        changed = true;
                    }
                    continue;
                }
                bool same = true;
                for (int s = 0; s < slots.Length; s++)
                    if (slots[s] != mat) { same = false; break; }
                if (same)
                    continue;
                for (int s = 0; s < slots.Length; s++)
                    slots[s] = mat;
                renderers[i].sharedMaterials = slots;
                changed = true;
            }
        }
        finally
        {
            if (changed)
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------------------------------------------------------- containers
    static bool BuildContainers(RaceInfo race, List<string> log)
    {
        string userPath = $"{race.RuntimeFolder}/User_{race.Race}.prefab";
        string playerPath = $"{race.RuntimeFolder}/Player_{race.Race}.prefab";
        string pawnPath = $"{race.RuntimeFolder}/Pawn_{race.Race}.prefab";

        string animUser = FindExistingRig(race.Race, false);
        string animPlayer = FindExistingRig(race.Race, true);
        string rig = animPlayer ?? animUser;
        if (animUser == null)
        {
            log.Add($"  CONTAINER-SKIP {race.Race}: no anim rig");
            return false;
        }

        string template = TemplateRace(race.Race);
        bool did = false;

        if (!File.Exists(userPath))
        {
            did |= CloneContainer(template, "User", race, userPath, animUser, log);
            SetRaceId(userPath, race.RaceId);
        }
        if (!File.Exists(playerPath))
        {
            did |= CloneContainer(template, "Player", race, playerPath, rig, log);
            SetRaceId(playerPath, race.RaceId);
        }
        if (!File.Exists(pawnPath))
        {
            did |= CloneContainer(template, "Pawn", race, pawnPath, animUser, log);
            SetRaceId(pawnPath, race.RaceId);
        }
        return did;
    }

    /// Same-body-shape template so the CharacterController proportions stay sensible.
    static string TemplateRace(string race)
    {
        bool female = race.StartsWith("F");
        switch (race)
        {
            case "MOrc": return "MDwarf";
            case "FOrc": return "FDwarf";
            case "MShaman": return "MDarkElf";
            case "FShaman": return "FDarkElf";
            default: return female ? "FDwarf" : "MDwarf";
        }
    }

    static RaceInfo Find(string race)
    {
        for (int i = 0; i < AllRaces.Length; i++)
            if (AllRaces[i].Race == race)
                return AllRaces[i];
        return null;
    }

    static bool CloneContainer(
        string sourceRace,
        string kind,
        RaceInfo race,
        string destPath,
        string nestedPrefabPath,
        List<string> log)
    {
        RaceInfo src = Find(sourceRace);
        if (src == null)
        {
            log.Add($"  FAIL {race.Race}: unknown template {sourceRace}");
            return false;
        }

        string srcPath = $"{src.RuntimeFolder}/{kind}_{sourceRace}.prefab";
        if (!File.Exists(srcPath))
        {
            log.Add($"  FAIL {race.Race}: no template {srcPath}");
            return false;
        }

        GameObject nested = AssetDatabase.LoadAssetAtPath<GameObject>(nestedPrefabPath);
        if (nested == null)
        {
            log.Add($"  FAIL {race.Race}: no nested {nestedPrefabPath}");
            return false;
        }

        EnsureFolderForFile(destPath);
        GameObject root = PrefabUtility.LoadPrefabContents(srcPath);
        try
        {
            root.name = $"{kind}_{race.Race}";

            Transform host = kind == "Player" ? root.transform : root.transform.Find("model");
            if (host == null)
                host = root.transform;

            RemoveAnimRig(host);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(nested);
            inst.name = Path.GetFileNameWithoutExtension(nestedPrefabPath);
            inst.transform.SetParent(host, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            PrefabUtility.SaveAsPrefabAsset(root, destPath);
            log.Add($"  {race.Race} {kind} <= {sourceRace}");
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void RemoveAnimRig(Transform host)
    {
        // Templates carry rigs named exactly like "{Template}_anim" as well as
        // "{Race}_anim_user" / "_anim_player"; remove anything that is a rig.
        for (int i = host.childCount - 1; i >= 0; i--)
        {
            Transform child = host.GetChild(i);
            if (IsAnimRigName(child.name))
                UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
    }

    static bool IsAnimRigName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;
        return name.EndsWith("_anim", StringComparison.OrdinalIgnoreCase) ||
               name.EndsWith("_anim_user", StringComparison.OrdinalIgnoreCase) ||
               name.EndsWith("_anim_player", StringComparison.OrdinalIgnoreCase);
    }

    /// GUID of the prefab asset a child transform was nested from (empty if none).
    static string NestedSourceGuid(Transform child)
    {
        GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject);
        if (source == null)
            return string.Empty;
        string path = AssetDatabase.GetAssetPath(source);
        if (string.IsNullOrEmpty(path))
            return string.Empty;
        return AssetDatabase.AssetPathToGUID(path);
    }

    static void SetRaceId(string prefabPath, int raceId)
    {
        if (!File.Exists(prefabPath))
            return;

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        bool changed = false;
        try
        {
            MonoBehaviour[] behaviours = root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] == null)
                    continue;
                SerializedObject so = new SerializedObject(behaviours[i]);
                SerializedProperty prop = so.FindProperty("_raceId");
                if (prop == null || prop.propertyType != SerializedPropertyType.Enum)
                    continue;
                if (prop.enumValueIndex == raceId)
                    continue;
                prop.enumValueIndex = raceId;
                so.ApplyModifiedPropertiesWithoutUndo();
                changed = true;
            }

            if (changed)
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ------------------------------------------------------- repair pass
    [MenuItem("L2/Races/Repair All Race Containers")]
    public static void RepairAllMenu() => RepairAll();

    public static void RepairAll()
    {
        var log = new List<string>();
        RepairContainers(log);
        RebindAnimControllers(log);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[RACE_PREFAB] repair\n" + string.Join("\n", log));
    }

    static void RepairContainers(List<string> log)
    {
        for (int r = 0; r < AllRaces.Length; r++)
        {
            RaceInfo race = AllRaces[r];
            string[] kinds = { "User", "Player", "Pawn" };
            for (int k = 0; k < kinds.Length; k++)
            {
                string path = $"{race.RuntimeFolder}/{kinds[k]}_{race.Race}.prefab";
                if (!File.Exists(path))
                {
                    log.Add($"  MISSING {kinds[k]}_{race.Race}");
                    continue;
                }

                if (kinds[k] != "Pawn")
                    SetRaceId(path, race.RaceId);

                RebindNestedRig(race, kinds[k], path, log);
            }
        }
    }

    /// Point the container at this race's own anim rig (male containers of
    /// DarkElf / Dwarf were wired to the female rig, and cloned templates kept an
    /// extra "{Template}_anim" child). Matching is done by asset GUID because
    /// nested prefab children can carry an overridden name.
    static void RebindNestedRig(RaceInfo race, string kind, string path, List<string> log)
    {
        string wantedPath = FindExistingRig(race.Race, kind == "Player");
        if (wantedPath == null)
            wantedPath = FindExistingRig(race.Race, false); // Pawn / fallback
        if (wantedPath == null)
            return;

        string wantedName = Path.GetFileNameWithoutExtension(wantedPath);
        string wantedGuid = AssetDatabase.AssetPathToGUID(wantedPath);

        GameObject nested = AssetDatabase.LoadAssetAtPath<GameObject>(wantedPath);
        if (nested == null)
            return;

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        bool changed = false;
        try
        {
            Transform host = kind == "Player" ? root.transform : root.transform.Find("model");
            if (host == null)
                host = root.transform;

            bool present = false;
            for (int i = host.childCount - 1; i >= 0; i--)
            {
                Transform child = host.GetChild(i);
                if (!IsAnimRigName(child.name))
                    continue;

                string guid = NestedSourceGuid(child);
                bool sameAsset = !string.IsNullOrEmpty(guid) && guid == wantedGuid;
                if (sameAsset && !present)
                {
                    present = true;
                    continue;
                }

                UnityEngine.Object.DestroyImmediate(child.gameObject);
                changed = true;
            }

            if (!present)
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(nested);
                inst.name = wantedName;
                inst.transform.SetParent(host, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                changed = true;
            }

            if (changed)
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
                log.Add($"  {kind}_{race.Race} -> {wantedName}");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ------------------------------------------------------------- overrides
    static void BuildPlayerOverrides(List<string> log)
    {
        AnimatorOverrideController master = LoadOverride("MFighter");
        AnimatorController basic = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerBasic);
        if (master == null || basic == null)
        {
            log.Add("FAIL override master missing");
            return;
        }

        var masterPairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        master.GetOverrides(masterPairs);

        for (int i = 0; i < AllRaces.Length; i++)
        {
            RaceInfo race = AllRaces[i];
            string fitted = Path.Combine(AnimatorPath(), race.Race + ".overrideController");
            if (File.Exists(fitted) && race.Race != "MOrc" && race.Race != "FOrc" &&
                race.Race != "MShaman" && race.Race != "FShaman")
                continue; // leave existing hand-tuned overrides untouched

            var clips = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            foreach (string dir in new[] { $"{race.RuntimeFolder}/Clips", $"{race.ArmorFolder}/{race.Race}/Clips" })
            {
                if (!Directory.Exists(dir))
                    continue;
                string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { dir });
                for (int g = 0; g < guids.Length; g++)
                {
                    AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guids[g]));
                    if (clip == null)
                        continue;
                    string action = ActionOf(clip.name, race.Race);
                    if (action != null && !clips.ContainsKey(action))
                        clips[action] = clip;
                }
            }
            if (clips.Count == 0)
                continue;

            AnimatorOverrideController ov = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(fitted);
            if (ov == null)
            {
                EnsureFolder(AnimatorPath());
                ov = new AnimatorOverrideController { runtimeAnimatorController = basic };
                AssetDatabase.CreateAsset(ov, fitted);
            }
            else if (ov.runtimeAnimatorController == null)
            {
                ov.runtimeAnimatorController = basic;
            }

            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            int matched = 0;
            for (int p = 0; p < masterPairs.Count; p++)
            {
                AnimationClip original = masterPairs[p].Key;
                AnimationClip masterClip = masterPairs[p].Value;
                if (original == null)
                    continue;

                string action = masterClip != null ? ActionOf(masterClip.name, "MFighter") : null;
                if (action != null && clips.TryGetValue(action, out AnimationClip raceClip) && raceClip != null)
                {
                    pairs.Add(new KeyValuePair<AnimationClip, AnimationClip>(original, raceClip));
                    matched++;
                }
                else
                {
                    pairs.Add(new KeyValuePair<AnimationClip, AnimationClip>(original, null));
                }
            }

            ov.ApplyOverrides(pairs);
            EditorUtility.SetDirty(ov);
            log.Add($"  override {race.Race} slots={pairs.Count} matched={matched}");
        }
    }

    /// "MOrc_m000_b.ao_Atk01_1HS_MOrc" -> "Atk01_1HS"
    static string ActionOf(string clipName, string race)
    {
        if (string.IsNullOrEmpty(clipName))
            return null;
        int at = clipName.IndexOf(".ao_", StringComparison.Ordinal);
        if (at < 0)
            return null;
        string action = clipName.Substring(at + 4);
        string suffix = "_" + race;
        if (action.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            action = action.Substring(0, action.Length - suffix.Length);
        return action;
    }

    /// Make sure every anim rig prefab actually references its own override
    /// controller (MDwarf_anim_user used to point at the DarkElf controller).
    static void RebindAnimControllers(List<string> log)
    {
        for (int i = 0; i < AllRaces.Length; i++)
        {
            RaceInfo race = AllRaces[i];
            AnimatorOverrideController ov = LoadOverride(race.Race);
            if (ov == null)
                continue;

            for (int k = 0; k < 2; k++)
            {
                bool isPlayerRig = k == 1;
                string path = FindExistingRig(race.Race, isPlayerRig);
                if (path == null)
                    continue;

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                if (root == null)
                    continue;

                bool changed = false;
                try
                {
                    Animator animator = root.GetComponent<Animator>();
                    if (animator == null)
                        animator = root.GetComponentInChildren<Animator>(true);
                    if (animator != null && animator.runtimeAnimatorController != ov)
                    {
                        animator.runtimeAnimatorController = ov;
                        changed = true;
                    }

                    // The controller has to live on the Animator GameObject: it is the
                    // only object receiving clip events, and PlayerSpawner looks it up
                    // with GetComponentInChildren. MFighter/FMagic were rebuilt without
                    // it, so every spawn of those races threw a NullReferenceException.
                    if (isPlayerRig && animator != null &&
                        animator.GetComponent<PlayerAnimationController>() == null)
                    {
                        animator.gameObject.AddComponent<PlayerAnimationController>();
                        changed = true;
                    }

                    if (changed)
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
                if (changed)
                    log.Add($"  controller {Path.GetFileNameWithoutExtension(path)} -> {ov.name}");
            }
        }
    }

    // --------------------------------------------------------------- helpers
    static string AnimatorPath() => PlayerOverride;

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = path.Substring(0, path.LastIndexOf('/'));
        string leaf = path.Substring(path.LastIndexOf('/') + 1);
        if (!AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    static void EnsureFolderForFile(string filePath)
    {
        string dir = Path.GetDirectoryName(filePath).Replace('\\', '/');
        EnsureFolder(dir);
    }
}
#endif
