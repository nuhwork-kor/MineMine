using UnityEngine;

/// <summary>
/// 곡괭이 Lv 1~30(6티어 × 5단계) 밸런스 표(읽기 전용 SO).
/// 레벨별 공격력·공속·타격 범위와 외형 스프라이트(30장), 같은 티어 광산 원석 5종으로 만드는 강화 비용 패턴을 담는다.
/// 런타임 상태(현재 레벨)는 SaveData.pickaxeLevel에 둔다.
/// </summary>
[CreateAssetMenu(fileName = "PickaxeData", menuName = "MineMine/Data/PickaxeData")]
public sealed class PickaxeDataSO : ScriptableObject
{
    public const int TierCount = 6;
    public const int LevelsPerTier = 5;
    public const int MaxLevel = TierCount * LevelsPerTier;
    public const int CostPatternLength = LevelsPerTier * 5;

    [Header("Tier Zones (티어 순서 = 광산 순서: 돌 → 석탄 → 철·은 → 수정 → 마그마 → 고대 유적)")]
    [SerializeField] private string[] _tierZoneIds =
    {
        "stone_mine", "coal_mine", "iron_silver_mine", "crystal_mine", "magma_depths", "ancient_ruins"
    };

    [SerializeField] private string[] _tierNames =
    {
        "나무·돌", "석탄", "철·은", "수정", "마그마", "고대 유적"
    };

    [Header("Level Stats (index 0 = Lv 1 ... 29 = Lv 30)")]
    [SerializeField] private int[] _damageByLevel =
    {
        1, 2, 2, 2, 3,
        4, 5, 5, 5, 8,
        12, 15, 15, 15, 19,
        30, 36, 36, 36, 45,
        70, 80, 80, 80, 94,
        146, 166, 166, 166, 194
    };

    [SerializeField] private float[] _attacksPerSecondByLevel =
    {
        2.0f, 2.0f, 2.35f, 2.35f, 2.65f,
        3.05f, 3.05f, 3.4f, 3.4f, 3.7f,
        4.1f, 4.1f, 4.55f, 4.55f, 4.85f,
        5.25f, 5.25f, 5.7f, 5.7f, 6.0f,
        6.4f, 6.4f, 6.85f, 6.85f, 7.15f,
        7.55f, 7.55f, 8.0f, 8.0f, 8.3f
    };

    [SerializeField] private float[] _rangeByLevel =
    {
        1.15f, 1.15f, 1.15f, 1.29f, 1.41f,
        1.66f, 1.66f, 1.66f, 1.8f, 1.92f,
        2.17f, 2.17f, 2.17f, 2.35f, 2.47f,
        2.72f, 2.72f, 2.72f, 2.9f, 3.02f,
        3.27f, 3.27f, 3.27f, 3.45f, 3.57f,
        3.82f, 3.82f, 3.82f, 4.0f, 4.12f
    };

    [Header("Upgrade Cost (같은 티어 광산 일반 원석 5종 안, 최대 5종)")]
    [Tooltip("티어 안 5단계 업그레이드(step 0..4) × 원석 슬롯(0..4) 기본 수량. 0이면 그 원석은 요구하지 않는다.")]
    [SerializeField] private int[] _costPattern =
    {
        2, 0, 0, 0, 0,
        4, 2, 0, 0, 0,
        3, 3, 1, 0, 0,
        3, 3, 2, 1, 0,
        5, 4, 3, 1, 1
    };

    [Tooltip("티어별 비용 배율(흔한 원석부터 슬롯 0..4). 같은 패턴을 티어에 맞게 키운다.")]
    [SerializeField] private float[] _tierCostMultipliers = { 1f, 1.35f, 1.8f, 2.4f, 3.2f, 4.2f };

    [Header("Sprites (선택, index 0 = Lv 1 ... 29 = Lv 30)")]
    [Tooltip("레벨마다 외형이 바뀌는 곡괭이 스프라이트 30장. 비어 있으면 커서 링만 표시한다.")]
    [SerializeField] private Sprite[] _levelSprites = new Sprite[MaxLevel];

    public string GetTierZoneId(int tier)
    {
        if (_tierZoneIds == null || _tierZoneIds.Length == 0)
        {
            return "";
        }

        return _tierZoneIds[Mathf.Clamp(tier, 0, _tierZoneIds.Length - 1)] ?? "";
    }

    public string GetTierName(int tier)
    {
        if (_tierNames == null || _tierNames.Length == 0)
        {
            return "";
        }

        return _tierNames[Mathf.Clamp(tier, 0, _tierNames.Length - 1)] ?? "";
    }

    public int GetDamage(int level)
    {
        return ReadInt(_damageByLevel, level, 1);
    }

    public float GetAttacksPerSecond(int level)
    {
        return ReadFloat(_attacksPerSecondByLevel, level, 2f);
    }

    public float GetRange(int level)
    {
        return ReadFloat(_rangeByLevel, level, 1.15f);
    }

    public Sprite GetSprite(int level)
    {
        if (_levelSprites == null || _levelSprites.Length == 0)
        {
            return null;
        }

        int index = Mathf.Clamp(level, 1, MaxLevel) - 1;
        return index < _levelSprites.Length ? _levelSprites[index] : null;
    }

    public int GetCostBaseAmount(int step, int oreSlot)
    {
        if (_costPattern == null || step < 0 || step >= LevelsPerTier || oreSlot < 0 || oreSlot >= 5)
        {
            return 0;
        }

        int index = step * 5 + oreSlot;
        return index < _costPattern.Length ? Mathf.Max(0, _costPattern[index]) : 0;
    }

    public float GetTierCostMultiplier(int tier)
    {
        if (_tierCostMultipliers == null || _tierCostMultipliers.Length == 0)
        {
            return 1f;
        }

        return Mathf.Max(0.01f, _tierCostMultipliers[Mathf.Clamp(tier, 0, _tierCostMultipliers.Length - 1)]);
    }

    public int SpriteSlotCount => _levelSprites != null ? _levelSprites.Length : 0;

    private static int ReadInt(int[] values, int level, int fallback)
    {
        if (values == null || values.Length == 0)
        {
            return fallback;
        }

        int index = Mathf.Clamp(level, 1, MaxLevel) - 1;
        return index < values.Length ? values[index] : values[values.Length - 1];
    }

    private static float ReadFloat(float[] values, int level, float fallback)
    {
        if (values == null || values.Length == 0)
        {
            return fallback;
        }

        int index = Mathf.Clamp(level, 1, MaxLevel) - 1;
        return index < values.Length ? values[index] : values[values.Length - 1];
    }
}
