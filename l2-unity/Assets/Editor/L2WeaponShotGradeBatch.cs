#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Builds original D/C/B/A soulshot charge and normal-impact assets.</summary>
public static class L2WeaponShotGradeBatch
{
    sealed class GradeSpec
    {
        public string Name;
        public int EffectNumber;
        public int SkillId;
        public int ImpactId;
    }

    static readonly GradeSpec[] Grades =
    {
        new GradeSpec { Name = "D", EffectNumber = 506, SkillId = 2150, ImpactId = 99994 },
        new GradeSpec { Name = "C", EffectNumber = 507, SkillId = 2151, ImpactId = 99993 },
        new GradeSpec { Name = "B", EffectNumber = 508, SkillId = 2152, ImpactId = 99992 },
        new GradeSpec { Name = "A", EffectNumber = 509, SkillId = 2153, ImpactId = 99991 },
    };

    const string EffectsRoot = "Assets/Resources/Data/Effects";
    const string NgStickRoot = EffectsRoot + "/soul_N_stick";
    const string NgImpactComposite = EffectsRoot + "/shot_N_atk_v1/shot_N_atk_v1_composite.prefab";
    const string NgImpactPartGuid = "a548f34d1122b374aa0019a1f48670d9";
    static readonly string[] StickVariantSuffixes = { "", "_hand", "_dual", "_throw", "_book", "_dualfist" };

    public static void GenerateFromCommandLine()
    {
        int exit = 0;
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (GradeSpec grade in Grades)
                GenerateGrade(grade);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Validate();
            Debug.Log("[L2GRADE] generated D/C/B/A charges, weapon variants and normal impacts");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            exit = 1;
        }
        finally
        {
            EditorApplication.Exit(exit);
        }
    }

    static void GenerateGrade(GradeSpec grade)
    {
        string stickName = "soul_" + grade.Name + "_stick";
        string bowName = "soul_" + grade.Name + "_bow";
        string hitName = "shot_" + grade.Name + "_atk_v1";
        GenerateComposite(stickName, stickName, grade.SkillId, true);
        CreateStickVariants(stickName);
        GenerateComposite(bowName, bowName, grade.SkillId, false);
        GenerateImpact(grade, hitName);
        ConfigureRows(grade);
    }

    static void GenerateComposite(string folderName, string effectName, int skillId, bool bind)
    {
        string folder = EffectsRoot + "/" + folderName;
        L2EffectGeneratorFolderBuilder.BuildResult result =
            L2EffectGeneratorFolderBuilder.CreateFromFolder(folder, effectName, skillId, bind);
        Log(result);
        if (!result.Success)
            throw new InvalidOperationException(effectName + ": " + result.ErrorMessage);
    }

    static void CreateStickVariants(string effectName)
    {
        string folder = EffectsRoot + "/" + effectName;
        string basePartPath = folder + "/" + effectName + "/" + effectName + ".prefab";
        BaseEffect basePart = AssetDatabase.LoadAssetAtPath<BaseEffect>(basePartPath);
        if (basePart == null)
            throw new InvalidOperationException("Charge part missing: " + basePartPath);
        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                basePart, out string baseGuid, out long baseFileId))
            throw new InvalidOperationException("Charge part local id missing: " + basePartPath);

        string staticPath = folder + "/" + effectName + "_static.prefab";
        GameObject staticRoot = PrefabUtility.InstantiatePrefab(basePart) as GameObject;
        if (staticRoot == null)
            throw new InvalidOperationException("Cannot instantiate " + basePartPath);
        try
        {
            PrefabUtility.UnpackPrefabInstance(
                staticRoot, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (WeaponTransientChargeBinder binder in
                     staticRoot.GetComponentsInChildren<WeaponTransientChargeBinder>(true))
                UnityEngine.Object.DestroyImmediate(binder, true);
            PrefabUtility.SaveAsPrefabAsset(staticRoot, staticPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(staticRoot);
        }
        AssetDatabase.ImportAsset(staticPath, ImportAssetOptions.ForceSynchronousImport);
        BaseEffect staticPart = AssetDatabase.LoadAssetAtPath<BaseEffect>(staticPath);
        if (staticPart == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                staticPart, out string staticGuid, out long staticFileId))
            throw new InvalidOperationException("Static charge GUID/local id missing: " + staticPath);

        foreach (string suffix in StickVariantSuffixes)
        {
            string templatePath = NgStickRoot + "/soul_N_stick_composite" + suffix + ".prefab";
            if (!File.Exists(templatePath))
                throw new FileNotFoundException("NG charge template missing", templatePath);

            // GUID alone is insufficient: every generated prefab has its own local
            // BaseEffect fileID. Select the expected target by variant instead of
            // inheriting stale local ids (or stale static GUIDs) from the template.
            bool useStatic = suffix != "" && suffix != "_dual";
            string partGuid = useStatic ? staticGuid : baseGuid;
            long partFileId = useStatic ? staticFileId : baseFileId;
            string partReference = "prefab: {fileID: " + partFileId +
                                   ", guid: " + partGuid + ", type: 3}";
            string text = File.ReadAllText(templatePath).Replace("soul_N_stick", effectName);
            text = System.Text.RegularExpressions.Regex.Replace(
                text,
                @"prefab: \{fileID: \d+, guid: [0-9a-f]+, type: 3\}",
                partReference);
            string output = folder + "/" + effectName + "_composite" + suffix + ".prefab";
            File.WriteAllText(output, text);
            AssetDatabase.ImportAsset(output, ImportAssetOptions.ForceSynchronousImport);
        }
        Debug.Log("[L2GRADE] " + effectName + ": base/dual plus static hand/throw/book/dualfist variants");
    }

    static void GenerateImpact(GradeSpec grade, string effectName)
    {
        string folder = EffectsRoot + "/" + effectName;
        string className = "shot_" + grade.Name + "_atk";
        L2EffectGeneratorFolderBuilder.BuildResult result =
            L2EffectGeneratorFolderBuilder.CreateDecoFromFolder(folder, className);
        Log(result);
        if (!result.Success)
            throw new InvalidOperationException(className + ": " + result.ErrorMessage);

        string partPath = folder + "/" + className + ".prefab";
        BaseEffect part = AssetDatabase.LoadAssetAtPath<BaseEffect>(partPath);
        if (part == null)
            throw new InvalidOperationException("Impact part missing: " + partPath);
        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(part, out string partGuid, out long partFileId))
            throw new InvalidOperationException("Impact part local id missing: " + partPath);

        // A Unity prefab reference needs both the asset GUID and the BaseEffect local fileID.
        // Replacing only the GUID leaves the NG local id and produces an empty composite.
        const long ngImpactPartFileId = 456056669239086103;
        string oldReference = "fileID: " + ngImpactPartFileId + ", guid: " + NgImpactPartGuid;
        string newReference = "fileID: " + partFileId + ", guid: " + partGuid;
        string text = File.ReadAllText(NgImpactComposite)
            .Replace("shot_N_atk_v1", effectName)
            .Replace(oldReference, newReference);
        string compositePath = folder + "/" + effectName + "_composite.prefab";
        File.WriteAllText(compositePath, text);
        AssetDatabase.ImportAsset(compositePath, ImportAssetOptions.ForceSynchronousImport);

        if (!L2EffectGeneratorSkillBinder.TryBindComposite(
                grade.ImpactId, compositePath, out string log, out string error))
            throw new InvalidOperationException(error ?? log);
        Debug.Log("[L2GRADE] impact " + grade.Name + " id=" + grade.ImpactId + " " + log);
    }

    static void ConfigureRows(GradeSpec grade)
    {
        EffectDatabase database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(
            L2EffectGeneratorSkillBinder.EffectDatabaseAssetPath);
        if (database == null)
            throw new InvalidOperationException("GlobalEffect database missing");
        EffectDatabase.EffectData chargeDonor = database.effects.Find(row => row != null && row.id == 2039);
        EffectDatabase.EffectData impactDonor = database.effects.Find(row => row != null && row.id == 99998);

        EffectDatabase.EffectData charge = database.effects.Find(
            row => row != null && row.id == grade.SkillId);
        if (charge == null)
            throw new InvalidOperationException("GlobalEffect charge row missing: " + grade.SkillId);
        string stickName = "soul_" + grade.Name + "_stick";
        string compositePath = EffectsRoot + "/" + stickName + "/" + stickName + "_composite.prefab";
        BaseEffect composite = AssetDatabase.LoadAssetAtPath<BaseEffect>(compositePath);
        if (composite == null)
            throw new InvalidOperationException("Charge composite missing: " + compositePath);
        charge.prefab = composite;
        charge.useWeaponShot = true;
        charge.spiritShot = false;
        charge.ignoreFlightTimeForCast = true;
        charge.comment = "soulshot-" + grade.Name.ToLowerInvariant();
        if (chargeDonor != null)
            charge.settings = chargeDonor.settings;

        EffectDatabase.EffectData impact = RequireRow(database, grade.ImpactId);
        impact.useWeaponShot = false;
        impact.spiritShot = false;
        impact.ignoreFlightTimeForCast = true;
        impact.comment = "soulshot-" + grade.Name.ToLowerInvariant() + "-hit";
        if (impactDonor != null)
            impact.settings = impactDonor.settings;
        EditorUtility.SetDirty(database);
        AssetDatabase.SaveAssets();
    }

    static EffectDatabase.EffectData RequireRow(EffectDatabase database, int id)
    {
        EffectDatabase.EffectData row = database.effects.Find(item => item != null && item.id == id);
        if (row == null || row.prefab == null)
            throw new InvalidOperationException("GlobalEffect row/prefab missing: " + id);
        return row;
    }

    static void Validate()
    {
        foreach (GradeSpec grade in Grades)
        {
            string stick = "soul_" + grade.Name + "_stick";
            string bow = "soul_" + grade.Name + "_bow";
            string hit = "shot_" + grade.Name + "_atk_v1";
            foreach (string suffix in StickVariantSuffixes)
                RequireResource(stick + "/" + stick + "_composite" + suffix);
            RequireResource(bow + "/" + bow + "_composite");
            RequireResource(hit + "/" + hit + "_composite");
            ValidateImpact(hit + "/" + hit + "_composite");
        }
    }

    static void ValidateImpact(string relative)
    {
        CompositePrefabEffect composite = Resources.Load<CompositePrefabEffect>("Data/Effects/" + relative);
        if (composite == null)
            throw new InvalidOperationException("Impact composite validation failed: " + relative);
        SerializedProperty parts = new SerializedObject(composite).FindProperty("_parts");
        if (parts == null || parts.arraySize == 0)
            throw new InvalidOperationException("Impact has no parts: " + relative);
        for (int i = 0; i < parts.arraySize; i++)
        {
            BaseEffect part = parts.GetArrayElementAtIndex(i)
                .FindPropertyRelative("prefab").objectReferenceValue as BaseEffect;
            if (part == null)
                throw new InvalidOperationException("Impact part reference is null: " + relative);
            int renderers = part.GetComponentsInChildren<Renderer>(true).Length;
            if (renderers == 0)
                throw new InvalidOperationException("Impact part has no renderers: " + relative);
            Debug.Log("[L2GRADE] validated " + relative + " part=" + part.name + " renderers=" + renderers);
        }
    }

    static void RequireResource(string relative)
    {
        BaseEffect effect = Resources.Load<BaseEffect>("Data/Effects/" + relative);
        if (effect == null)
            throw new InvalidOperationException("Resource validation failed: " + relative);
    }

    static void Log(L2EffectGeneratorFolderBuilder.BuildResult result)
    {
        foreach (string line in result.LogLines)
            Debug.Log("[L2GRADE] " + line);
    }
}
#endif
