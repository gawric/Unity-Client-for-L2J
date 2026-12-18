using System.Runtime.CompilerServices;
using UnityEngine;

public enum SpecialSkillType
{
    None = 0,
    LevelUp = 99999,
    SoulshotNg = 2039,
    SoulshotD = 2150,
    SoulshotC = 2151,
    SoulshotB = 2152,
    SoulshotA = 2153,
    SpiritshotNg = 2047,
    BlessedSpiritshotNg = 2061,
}

/// <summary>
/// Soulshot and spiritshot skill ids that play a weapon charge.
/// Spiritshot 2047 and Blessed Spiritshot 2061 share the spirit visual row 2047.
/// </summary>
public static class WeaponChargeSkill
{
    sealed class ChargePlayState
    {
        public int Frame = -1;
        public int EffectId;
    }

    // Packet handling and the state-machine backup can both reach Play in one frame.
    // Weak keys do not keep destroyed entities alive after they leave the world.
    static readonly ConditionalWeakTable<Entity, ChargePlayState> RecentPlays =
        new ConditionalWeakTable<Entity, ChargePlayState>();

    public static bool IsCharge(int skillId)
    {
        return EffectId(skillId) > 0;
    }

    public static bool IsSpirit(int skillId)
    {
        return skillId == (int)SpecialSkillType.SpiritshotNg ||
               skillId == (int)SpecialSkillType.BlessedSpiritshotNg;
    }

    public static int EffectId(int skillId)
    {
        if (GradeFromSkill(skillId) >= 0)
            return skillId;
        if (IsSpirit(skillId))
            return (int)SpecialSkillType.SpiritshotNg;
        return 0;
    }

    public static int GradeFromSkill(int skillId)
    {
        switch (skillId)
        {
            case (int)SpecialSkillType.SoulshotNg: return 0;
            case (int)SpecialSkillType.SoulshotD: return 1;
            case (int)SpecialSkillType.SoulshotC: return 2;
            case (int)SpecialSkillType.SoulshotB: return 3;
            case (int)SpecialSkillType.SoulshotA: return 4;
            default: return -1;
        }
    }

    public static string GradePrefix(int skillId)
    {
        switch (GradeFromSkill(skillId))
        {
            case 1: return "D:";
            case 2: return "C:";
            case 3: return "B:";
            case 4: return "A:";
            default: return string.Empty;
        }
    }

    public static int ImpactEffectId(int grade)
    {
        switch (grade)
        {
            case 1: return 99994;
            case 2: return 99993;
            case 3: return 99992;
            case 4: return 99991;
            default: return 99998; // NG and legacy hits without a grade.
        }
    }

    public static void Play(EffectManager effects, int skillId, Transform weapon, Transform fallback)
    {
        int effectId = EffectId(skillId);
        Transform target = weapon != null ? weapon : fallback;
        int grade = GradeFromSkill(skillId);
        Entity entity = target != null ? target.GetComponentInParent<Entity>() : null;
        if (grade >= 0 && entity != null)
            entity.SoulshotGrade = grade;
        // Debug.Log(
            // "[WEAPON_SHOT] skillId=" + skillId +
            // " effectId=" + effectId +
            // " spirit=" + IsSpirit(skillId) +
            // " weapon=" + (weapon != null ? weapon.name : "null") +
            // " target=" + (target != null ? target.name : "null") +
            // " effects=" + (effects != null));
        if (effects == null || effectId <= 0 || target == null)
            return;

        if (entity != null)
        {
            ChargePlayState recent = RecentPlays.GetOrCreateValue(entity);
            if (recent.Frame == Time.frameCount && recent.EffectId == effectId)
                return;
            recent.Frame = Time.frameCount;
            recent.EffectId = effectId;
        }

        effects.PlayEffect(effectId, target);
    }
}