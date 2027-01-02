using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 곡괭이 30단계(6티어 × 5단계) 밸런스 표(읽기 전용 SO). v4.1.
/// - 한 곡괭이(StageIndex 0~29) 안에서 자기 레벨(SubLevel 1..MaxSubLevel)을 올리고, 최대 레벨에서 다음 곡괭이로 진화한다.
/// - 단계별 최대 레벨은 3 → 10으로 계단식으로 오른다(1~4단계 3, 5~8단계 4, ..., 28~30단계 10, 총 189 서브레벨).
/// - 공격력·공속·타격 범위는 서브레벨 순서로 평탄화한 표(index 0 = 1단계 Lv 1 ... 188 = 30단계 Lv 10)를 쓴다.
/// - 외형 스프라이트는 단계마다 1장(30장)이라 진화할 때만 바뀐다.
/// 런타임 상태(현재 단계·서브레벨)는 SaveData.pickaxeStage / pickaxeSubLevel에 둔다.
/// </summary>
[CreateAssetMenu(fileName = "PickaxeData", menuName = "MineMine/Data/PickaxeData")]
public sealed class PickaxeDataSO : ScriptableObject
{
    public const int TierCount = 6;
    public const int StagesPerTier = 5;
    public const int StageCount = TierCount * StagesPerTier;
    public const int MaxSubLevelCap = 10;
    public const int MaxUpgradeStepsPerStage = MaxSubLevelCap;
    public const int TotalSubLevels = 189;
    public const int CostPatternLength = MaxUpgradeStepsPerStage * 5;

    // 1~4단계 3 / 5~8단계 4 / 9~12단계 5 / 13~16단계 6 / 17~20단계 7 / 21~24단계 8 / 25~27단계 9 / 28~30단계 10.
    private static readonly int[] DefaultMaxSubLevels =
    {
        3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 6, 6, 6, 6, 7, 7, 7, 7, 8, 8, 8, 8, 9, 9, 9, 10, 10, 10
    };

    // v4.1 밸런스 초안: Python 시뮬레이션으로 단조 증가·진화 점프(공격력 +9% 이상, DPS +10% 내외) 검증.
    private static readonly int[] DefaultDamage =
    {
        1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 10, 11, 12, 13, 13,
        14, 16, 17, 17, 18, 20, 21, 21, 22, 24, 25, 25, 26, 28, 28,
        29, 30, 30, 33, 34, 34, 34, 35, 38, 38, 39, 40, 40, 43, 44,
        44, 44, 45, 49, 50, 50, 51, 51, 52, 56, 57, 57, 58, 58, 59,
        64, 65, 65, 66, 66, 67, 73, 74, 74, 75, 75, 76, 82, 82, 83,
        84, 84, 84, 85, 92, 92, 93, 94, 94, 94, 95, 103, 104, 104, 104,
        105, 106, 106, 114, 114, 115, 116, 116, 116, 117, 126, 127, 127, 128, 128,
        129, 129, 130, 140, 141, 141, 142, 142, 143, 143, 144, 155, 156, 156, 157,
        157, 158, 158, 159, 171, 172, 172, 173, 173, 174, 174, 175, 189, 190, 190,
        190, 191, 192, 192, 192, 193, 208, 208, 209, 210, 210, 210, 211, 212, 212,
        228, 228, 229, 230, 230, 230, 231, 232, 232, 250, 251, 251, 252, 252, 253,
        253, 254, 254, 255, 275, 276, 276, 277, 277, 278, 278, 279, 279, 280, 301,
        302, 302, 303, 303, 304, 304, 305, 305, 306
    };

    private static readonly float[] DefaultAttacksPerSecond =
    {
        2.0f, 2.02f, 2.03f, 2.06f, 2.08f, 2.09f, 2.12f, 2.14f, 2.15f, 2.19f, 2.2f, 2.22f, 2.25f, 2.27f, 2.29f,
        2.3f, 2.34f, 2.36f, 2.37f, 2.39f, 2.43f, 2.45f, 2.46f, 2.48f, 2.52f, 2.54f, 2.56f, 2.58f, 2.62f, 2.64f,
        2.66f, 2.68f, 2.7f, 2.74f, 2.76f, 2.78f, 2.8f, 2.82f, 2.86f, 2.88f, 2.9f, 2.93f, 2.95f, 2.99f, 3.01f,
        3.04f, 3.06f, 3.08f, 3.13f, 3.15f, 3.18f, 3.2f, 3.22f, 3.25f, 3.3f, 3.32f, 3.35f, 3.37f, 3.4f, 3.42f,
        3.47f, 3.5f, 3.53f, 3.55f, 3.58f, 3.61f, 3.66f, 3.69f, 3.72f, 3.74f, 3.77f, 3.8f, 3.86f, 3.89f, 3.91f,
        3.94f, 3.97f, 4.0f, 4.03f, 4.09f, 4.12f, 4.16f, 4.19f, 4.22f, 4.25f, 4.28f, 4.35f, 4.38f, 4.41f, 4.44f,
        4.48f, 4.51f, 4.55f, 4.61f, 4.65f, 4.68f, 4.72f, 4.75f, 4.79f, 4.82f, 4.9f, 4.93f, 4.97f, 5.01f, 5.05f,
        5.08f, 5.12f, 5.16f, 5.24f, 5.28f, 5.32f, 5.36f, 5.4f, 5.44f, 5.48f, 5.52f, 5.6f, 5.64f, 5.69f, 5.73f,
        5.77f, 5.81f, 5.86f, 5.9f, 5.99f, 6.04f, 6.08f, 6.13f, 6.17f, 6.22f, 6.27f, 6.31f, 6.41f, 6.46f, 6.5f,
        6.55f, 6.6f, 6.65f, 6.7f, 6.75f, 6.8f, 6.9f, 6.96f, 7.01f, 7.06f, 7.11f, 7.17f, 7.22f, 7.27f, 7.33f,
        7.44f, 7.5f, 7.55f, 7.61f, 7.67f, 7.72f, 7.78f, 7.84f, 7.9f, 8.02f, 8.08f, 8.14f, 8.2f, 8.26f, 8.32f,
        8.38f, 8.45f, 8.51f, 8.57f, 8.7f, 8.77f, 8.83f, 8.9f, 8.97f, 9.03f, 9.1f, 9.17f, 9.24f, 9.31f, 9.45f,
        9.52f, 9.59f, 9.66f, 9.73f, 9.81f, 9.88f, 9.95f, 10.03f, 10.1f
    };

    private static readonly float[] DefaultRange =
    {
        1.15f, 1.16f, 1.16f, 1.19f, 1.19f, 1.2f, 1.22f, 1.23f, 1.23f, 1.26f, 1.27f, 1.27f, 1.3f, 1.31f, 1.31f,
        1.32f, 1.35f, 1.35f, 1.36f, 1.37f, 1.4f, 1.4f, 1.41f, 1.41f, 1.45f, 1.45f, 1.46f, 1.47f, 1.5f, 1.5f,
        1.51f, 1.52f, 1.52f, 1.56f, 1.56f, 1.57f, 1.58f, 1.59f, 1.62f, 1.63f, 1.64f, 1.64f, 1.65f, 1.69f, 1.69f,
        1.7f, 1.71f, 1.72f, 1.76f, 1.76f, 1.77f, 1.78f, 1.79f, 1.79f, 1.83f, 1.84f, 1.85f, 1.86f, 1.87f, 1.88f,
        1.92f, 1.93f, 1.93f, 1.94f, 1.95f, 1.96f, 2.0f, 2.01f, 2.02f, 2.03f, 2.04f, 2.05f, 2.09f, 2.1f, 2.11f,
        2.12f, 2.13f, 2.14f, 2.15f, 2.2f, 2.21f, 2.22f, 2.23f, 2.24f, 2.25f, 2.26f, 2.31f, 2.32f, 2.33f, 2.34f,
        2.35f, 2.36f, 2.37f, 2.42f, 2.44f, 2.45f, 2.46f, 2.47f, 2.48f, 2.49f, 2.55f, 2.56f, 2.57f, 2.58f, 2.59f,
        2.6f, 2.61f, 2.63f, 2.68f, 2.7f, 2.71f, 2.72f, 2.73f, 2.75f, 2.76f, 2.77f, 2.83f, 2.84f, 2.86f, 2.87f,
        2.88f, 2.9f, 2.91f, 2.92f, 2.99f, 3.0f, 3.01f, 3.03f, 3.04f, 3.05f, 3.07f, 3.08f, 3.15f, 3.16f, 3.18f,
        3.19f, 3.21f, 3.22f, 3.23f, 3.25f, 3.26f, 3.34f, 3.35f, 3.37f, 3.38f, 3.4f, 3.41f, 3.43f, 3.44f, 3.46f,
        3.53f, 3.55f, 3.57f, 3.58f, 3.6f, 3.61f, 3.63f, 3.65f, 3.66f, 3.74f, 3.76f, 3.78f, 3.79f, 3.81f, 3.83f,
        3.85f, 3.86f, 3.88f, 3.9f, 3.98f, 4.0f, 4.02f, 4.04f, 4.06f, 4.07f, 4.09f, 4.11f, 4.13f, 4.15f, 4.24f,
        4.26f, 4.28f, 4.3f, 4.32f, 4.34f, 4.35f, 4.37f, 4.39f, 4.41f
    };

    private static readonly int[] DefaultCostPattern =
    {
        1, 0, 0, 0, 0,
        2, 1, 0, 0, 0,
        2, 1, 1, 0, 0,
        3, 2, 1, 0, 0,
        3, 2, 1, 1, 0,
        4, 2, 2, 1, 0,
        4, 3, 2, 1, 1,
        5, 3, 2, 1, 1,
        5, 4, 3, 2, 1,
        6, 4, 3, 2, 1
    };

    [Header("Tier Zones (티어 순서 = 광산 순서: 돌 → 석탄 → 철·은 → 수정 → 마그마 → 고대 유적)")]
    [SerializeField] private string[] _tierZoneIds =
    {
        "stone_mine", "coal_mine", "iron_silver_mine", "crystal_mine", "magma_depths", "ancient_ruins"
    };

    [SerializeField] private string[] _tierNames =
    {
        "나무·돌", "석탄", "철·은", "수정", "마그마", "고대 유적"
    };

    [Header("Stage Sub-Level Caps (index 0 = 1단계 ... 29 = 30단계)")]
    [Tooltip("각 곡괭이 단계의 최대 서브레벨(3~10). 합계 189.")]
    [SerializeField] private int[] _maxSubLevelByStage = (int[])DefaultMaxSubLevels.Clone();

    [Header("Stats by Sub-Level (index 0 = 1단계 Lv 1 ... 188 = 30단계 Lv 10)")]
    [FormerlySerializedAs("_damageByLevel")]
    [SerializeField] private int[] _damageByStep = (int[])DefaultDamage.Clone();
    [FormerlySerializedAs("_attacksPerSecondByLevel")]
    [SerializeField] private float[] _attacksPerSecondByStep = (float[])DefaultAttacksPerSecond.Clone();
    [FormerlySerializedAs("_rangeByLevel")]
    [SerializeField] private float[] _rangeByStep = (float[])DefaultRange.Clone();

    [Header("Upgrade Cost (그 단계가 속한 티어 광산의 일반 원석 5종 안에서만)")]
    [Tooltip("단계 안 행동 순서(step 0..9: 서브레벨 레벨업 → 마지막 행은 진화) × 원석 슬롯(0..4) 기본 수량. 0이면 요구하지 않는다(50칸).")]
    [SerializeField] private int[] _costPattern = (int[])DefaultCostPattern.Clone();

    [Tooltip("티어별 비용 배율(흔한 원석부터 슬롯 0..4). 같은 패턴을 티어에 맞게 키운다.")]
    [SerializeField] private float[] _tierCostMultipliers = { 1f, 1.12f, 1.26f, 1.42f, 1.6f, 1.8f };

    [Header("Sprites (선택, index 0 = 1단계 ... 29 = 30단계 — 진화할 때만 바뀐다)")]
    [FormerlySerializedAs("_levelSprites")]
    [SerializeField] private Sprite[] _stageSprites = new Sprite[StageCount];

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

    public int GetMaxSubLevel(int stageIndex)
    {
        int[] table = _maxSubLevelByStage;
        if (table == null || table.Length != StageCount)
        {
            table = DefaultMaxSubLevels;
        }

        return Mathf.Clamp(table[Mathf.Clamp(stageIndex, 0, StageCount - 1)], 1, MaxSubLevelCap);
    }

    // 저장 보정 등 데이터 인스턴스 없이 쓰는 경로용.
    public static int GetMaxSubLevelForStage(int stageIndex)
    {
        return Mathf.Clamp(DefaultMaxSubLevels[Mathf.Clamp(stageIndex, 0, StageCount - 1)], 1, MaxSubLevelCap);
    }

    // 단계·서브레벨(1부터) → 평탄화 인덱스(0..188).
    public int GetFlatIndex(int stageIndex, int subLevel)
    {
        stageIndex = Mathf.Clamp(stageIndex, 0, StageCount - 1);
        int index = 0;
        for (int i = 0; i < stageIndex; i++)
        {
            index += GetMaxSubLevel(i);
        }

        return Mathf.Clamp(index + Mathf.Clamp(subLevel, 1, GetMaxSubLevel(stageIndex)) - 1, 0, TotalSubLevels - 1);
    }

    public int GetDamage(int stageIndex, int subLevel)
    {
        return ReadInt(_damageByStep, DefaultDamage, GetFlatIndex(stageIndex, subLevel), 1);
    }

    public float GetAttacksPerSecond(int stageIndex, int subLevel)
    {
        return ReadFloat(_attacksPerSecondByStep, DefaultAttacksPerSecond, GetFlatIndex(stageIndex, subLevel), 2f);
    }

    public float GetRange(int stageIndex, int subLevel)
    {
        return ReadFloat(_rangeByStep, DefaultRange, GetFlatIndex(stageIndex, subLevel), 1.15f);
    }

    // 외형은 단계마다 1장 — 서브레벨 레벨업 중에는 같은 스프라이트가 유지된다.
    public Sprite GetStageSprite(int stageIndex)
    {
        if (_stageSprites == null || _stageSprites.Length == 0)
        {
            return null;
        }

        int index = Mathf.Clamp(stageIndex, 0, StageCount - 1);
        return index < _stageSprites.Length ? _stageSprites[index] : null;
    }

    // step: 단계 안에서의 행동 순번(0 .. MaxSubLevel-1, 마지막 행은 진화 비용).
    public int GetCostBaseAmount(int step, int oreSlot)
    {
        if (step < 0 || step >= MaxUpgradeStepsPerStage || oreSlot < 0 || oreSlot >= 5)
        {
            return 0;
        }

        int[] pattern = _costPattern != null && _costPattern.Length == CostPatternLength
            ? _costPattern
            : DefaultCostPattern;
        return Mathf.Max(0, pattern[step * 5 + oreSlot]);
    }

    public float GetTierCostMultiplier(int tier)
    {
        if (_tierCostMultipliers == null || _tierCostMultipliers.Length == 0)
        {
            return 1f;
        }

        return Mathf.Max(0.01f, _tierCostMultipliers[Mathf.Clamp(tier, 0, _tierCostMultipliers.Length - 1)]);
    }

    public int SpriteSlotCount => _stageSprites != null ? _stageSprites.Length : 0;

    private static int ReadInt(int[] values, int[] fallback, int index, int fallbackValue)
    {
        int[] source = values != null && values.Length == TotalSubLevels ? values : fallback;
        return source != null && index >= 0 && index < source.Length ? source[index] : fallbackValue;
    }

    private static float ReadFloat(float[] values, float[] fallback, int index, float fallbackValue)
    {
        float[] source = values != null && values.Length == TotalSubLevels ? values : fallback;
        return source != null && index >= 0 && index < source.Length ? source[index] : fallbackValue;
    }
}
