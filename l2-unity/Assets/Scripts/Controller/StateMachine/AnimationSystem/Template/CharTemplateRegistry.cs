using System.Collections.Generic;
using UnityEngine;

public static class CharTemplateRegistry
{
    private const float UnityAnimationRate = 24f;

    private sealed class RigLocomotionRates
    {
        public readonly float RunSourceRate;
        public readonly float WalkSourceRate;
        public readonly float HeavyRunSourceRate;

        public RigLocomotionRates(float runSourceRate, float walkSourceRate,
            float heavyRunSourceRate = 0f)
        {
            RunSourceRate = runSourceRate;
            WalkSourceRate = walkSourceRate;
            HeavyRunSourceRate = heavyRunSourceRate;
        }
    }

    // Source sequence rates from the original UKX/PSA animations. Unity imports
    // these sequences at 24 fps, so the original rate must be divided by 24.
    private static readonly Dictionary<string, RigLocomotionRates> Rigs =
        new Dictionary<string, RigLocomotionRates>
        {
            { "MFighter", new RigLocomotionRates(15f, 15f) },
            { "FFighter", new RigLocomotionRates(15f, 15f) },
            { "MMagic", new RigLocomotionRates(12f, 15f, heavyRunSourceRate: 24f) },
            { "FMagic", new RigLocomotionRates(12f, 15f) },
            { "MElf", new RigLocomotionRates(15f, 15f) },
            { "FElf", new RigLocomotionRates(20f, 15f) },
            { "MDarkElf", new RigLocomotionRates(24f, 12f) },
            { "FDarkElf", new RigLocomotionRates(24f, 24f) },
            { "MOrc", new RigLocomotionRates(20f, 15f) },
            { "FOrc", new RigLocomotionRates(20f, 15f) },
            { "MShaman", new RigLocomotionRates(24f, 15f) },
            { "FShaman", new RigLocomotionRates(24f, 15f) },
            { "MDwarf", new RigLocomotionRates(15f, 10f) },
            { "FDwarf", new RigLocomotionRates(15f, 20f) }
        };

    public static float GetRunSpeed(int classId, int sex, float serverValue,
        float baseValue, string weaponAnim)
    {
        return GetAnimationSpeed(true, classId, sex, serverValue, baseValue, weaponAnim);
    }

    public static float GetWalkSpeed(int classId, int sex, float serverValue,
        float baseValue, string weaponAnim)
    {
        return GetAnimationSpeed(false, classId, sex, serverValue, baseValue, weaponAnim);
    }

    private static float GetAnimationSpeed(bool running, int classId, int sex,
        float serverValue, float baseValue, string weaponAnim)
    {
        string rigName = GetRigName(classId, sex);

        if (rigName == null || !Rigs.TryGetValue(rigName, out RigLocomotionRates rates))
        {
            float fallback = running ? 0.5f : 0.3f;
            return fallback;
        }

        int weaponSlot = GetWeaponSlot(weaponAnim);
        int rateKey = running ? PawnAnimDataTable.RunAnimRateKey : PawnAnimDataTable.WalkAnimRateKey;
        bool pawnRateFromDat = PawnAnimDataTable.Instance.TryGetRate(
            rigName, rateKey, weaponSlot, out float datPawnRate);
        float pawnRate = pawnRateFromDat ? datPawnRate : 0f;
        if (pawnRate == 0f)
            pawnRate = 1f;

        float sourceRate = running ? rates.RunSourceRate : rates.WalkSourceRate;
        if (running && rates.HeavyRunSourceRate > 0f && weaponSlot >= 2 && weaponSlot <= 4)
            sourceRate = rates.HeavyRunSourceRate;

        float moveSpeedRatio = baseValue > 0f ? serverValue / baseValue : 1f;
        float finalSpeed = pawnRate * moveSpeedRatio * sourceRate / UnityAnimationRate;
        return finalSpeed;
    }

    private static int GetWeaponSlot(string weaponAnim)
    {
        switch (weaponAnim)
        {
            case "1HS": return 1;
            case "2HS": return 2;
            case "dual": return 3;
            case "pole": return 4;
            case "bow": return 5;
            default: return 0;
        }
    }

    private static string GetRigName(int classId, int sex)
    {
        string male;
        string female;
        switch ((ClassId)classId)
        {
            case ClassId.FIGHTER:
                male = "MFighter";
                female = "FFighter";
                break;
            case ClassId.MAGE:
                male = "MMagic";
                female = "FMagic";
                break;
            case ClassId.ELVEN_FIGHTER:
            case ClassId.ELVEN_MAGE:
                male = "MElf";
                female = "FElf";
                break;
            case ClassId.DARK_FIGHTER:
            case ClassId.DARK_MAGE:
                male = "MDarkElf";
                female = "FDarkElf";
                break;
            case ClassId.ORC_FIGHTER:
                male = "MOrc";
                female = "FOrc";
                break;
            case ClassId.ORC_MAGE:
                male = "MShaman";
                female = "FShaman";
                break;
            case ClassId.DWARVEN_FIGHTER:
                male = "MDwarf";
                female = "FDwarf";
                break;
            default:
                return null;
        }

        return sex == 0 ? male : female;
    }
}
