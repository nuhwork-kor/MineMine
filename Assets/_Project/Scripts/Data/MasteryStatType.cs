using UnityEngine;

public enum MasteryStatType
{
    None = 0,
    MiningRadius = 1,
    TickDamage = 2,
    AttackSpeed = 3,
    CritChance = 4,
    MagnetRange = 5,
    ValueMultiplier = 6,
    Luck = 7,
    // v4.1 도감 원석 36종 능력치(저수치·누적형, %/Lv). 같은 능력치끼리 중첩 합산된다.
    DamagePercent = 9,
    RangePercent = 10,
    // 도감의 기존 직렬화 번호를 유지해 수집한 광석의 보너스를 연쇄 스킬에 적용한다.
    SkillDamagePercent = 11,
    SkillCooldownReduction = 12,
    SkillChance = 13,
    CritDamagePercent = 14,
    FinalDamagePercent = 15,
    ClearBonusPercent = 16,
    SkillRangePercent = 17,
    ChainDepth = 18,
}

/// <summary>도감 원석 능력치 표시용 문구 포맷(카드·요약 공용). 수치 계산은 하지 않고 보너스 비율만 %로 읽기 쉽게 쓴다.</summary>
public static class MasteryStatText
{
    public static string GetLabel(MasteryStatType type)
    {
        switch (type)
        {
            case MasteryStatType.DamagePercent: return "공격력";
            case MasteryStatType.AttackSpeed: return "공격 속도";
            case MasteryStatType.RangePercent: return "채굴 범위";
            case MasteryStatType.ValueMultiplier: return "원석 추가 획득";
            case MasteryStatType.ClearBonusPercent: return "완주 보너스 경험치";
            case MasteryStatType.SkillDamagePercent: return "스킬 피해";
            case MasteryStatType.SkillCooldownReduction: return "재사용 시간 감소";
            case MasteryStatType.SkillChance: return "발동 확률";
            case MasteryStatType.SkillRangePercent: return "스킬 범위";
            case MasteryStatType.ChainDepth: return "최대 연쇄 깊이";
            case MasteryStatType.CritChance: return "치명타 확률";
            case MasteryStatType.CritDamagePercent: return "치명타 피해";
            case MasteryStatType.FinalDamagePercent: return "최종 피해 배율";
            case MasteryStatType.MiningRadius: return "채굴 반경";
            case MasteryStatType.TickDamage: return "타격 피해";
            case MasteryStatType.MagnetRange: return "자석 범위";
            case MasteryStatType.Luck: return "행운";
            default: return "-";
        }
    }

    // 예: "공격력 레벨당 +0.3%". 능력치가 없으면 "-".
    public static string FormatEffect(MasteryStatType type, float bonusPerLevel)
    {
        if (type == MasteryStatType.None || bonusPerLevel <= 0f)
        {
            return "-";
        }

        return $"레벨당 {GetLabel(type)} +{FormatPercent(bonusPerLevel)}";
    }

    // 예: "현재 +0.9%" (마스터리 레벨 × 레벨당 보너스의 누적 합계).
    public static string FormatCurrent(MasteryStatType type, float bonusPerLevel, int level)
    {
        if (type == MasteryStatType.None || bonusPerLevel <= 0f)
        {
            return "";
        }

        return $"현재 +{FormatPercent(Mathf.Max(0, level) * bonusPerLevel)}";
    }

    private static string FormatPercent(float fraction)
    {
        return (fraction * 100f).ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture) + "%";
    }
}
