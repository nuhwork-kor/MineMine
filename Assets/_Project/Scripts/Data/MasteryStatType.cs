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
    // 폭탄 스킬 노드 전용 표시 값. 발동은 Week 3에 구현하고 마스터리 패시브 합산에서는 제외한다.
    Bomb = 8,
    // v4.1 도감 원석 36종 능력치(저수치·누적형, %/Lv). 같은 능력치끼리 중첩 합산된다.
    DamagePercent = 9,
    RangePercent = 10,
    DroneDamagePercent = 11,
    DroneAttackSpeedPercent = 12,
    DroneCritPercent = 13,
    CritDamagePercent = 14,
    FinalDamagePercent = 15,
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
            case MasteryStatType.ValueMultiplier: return "추가 원석 드랍";
            case MasteryStatType.DroneDamagePercent: return "드론 공격력";
            case MasteryStatType.DroneAttackSpeedPercent: return "드론 공격 속도";
            case MasteryStatType.DroneCritPercent: return "드론 치명타 확률";
            case MasteryStatType.CritChance: return "치명타 확률";
            case MasteryStatType.CritDamagePercent: return "치명타 피해";
            case MasteryStatType.FinalDamagePercent: return "최종 피해 배율";
            case MasteryStatType.MiningRadius: return "채굴 반경";
            case MasteryStatType.TickDamage: return "틱 피해";
            case MasteryStatType.MagnetRange: return "자석 범위";
            case MasteryStatType.Luck: return "행운";
            case MasteryStatType.Bomb: return "폭탄";
            default: return "-";
        }
    }

    // 예: "공격력 +0.3%/Lv". 능력치가 없으면 "-".
    public static string FormatEffect(MasteryStatType type, float bonusPerLevel)
    {
        if (type == MasteryStatType.None || bonusPerLevel <= 0f)
        {
            return "-";
        }

        return $"{GetLabel(type)} +{FormatPercent(bonusPerLevel)}/Lv";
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
