using UnityEngine;

[CreateAssetMenu(fileName = "MineConfig", menuName = "MineMine/Config/MineConfig")]
public sealed class MineConfigSO : ScriptableObject
{
    // 밸런스 기본값과 별개로, 반경과 시간에 0이 들어오는 것을 막는 검증 하한이다.
    private const float MinimumPositiveValue = 0.01f;

    [Header("Mining")]
    [SerializeField, Min(MinimumPositiveValue)] private float _baseMiningRadius = 1.5f;
    [SerializeField, Min(MinimumPositiveValue)] private float _minMiningRadius = 0.8f;
    [SerializeField, Min(MinimumPositiveValue)] private float _tickInterval = 0.25f;
    [SerializeField, Min(MinimumPositiveValue)] private float _minTickInterval = 0.05f;
    [SerializeField, Min(1)] private int _baseTickDamage = 1;

    [Header("Critical Hit")]
    [SerializeField, Min(1f)] private float _critDamageMultiplier = 2f;

    [Header("Drone")]
    [SerializeField, Min(MinimumPositiveValue)] private float _droneTickInterval = 0.25f;

    [Header("Bomb")]
    [SerializeField, Min(MinimumPositiveValue)] private float _bombCooldownSeconds = 3f;
    [SerializeField, Min(MinimumPositiveValue)] private float _bombRadius = 2f;
    [SerializeField, Min(1)] private int _bombDamage = 3;
    [Tooltip("폭탄 레벨이 1 오를 때마다 추가되는 피해·범위(v4 강력 스킬).")]
    [SerializeField, Min(0)] private int _bombDamagePerLevel = 3;
    [SerializeField, Min(0f)] private float _bombRadiusPerLevel = 0.5f;

    [Header("Drone Limits (v4)")]
    [Tooltip("드론 개수 업그레이드 상한(모바일 성능 보호).")]
    [SerializeField, Min(1)] private int _maxDroneCount = 5;
    [Tooltip("스마트 타겟팅: 체력이 낮은 광석에 주는 가산점(작을수록 거리 우선).")]
    [SerializeField, Min(0f)] private float _smartTargetHpWeight = 0.6f;
    [Tooltip("스마트 타겟팅: 고티어(가치 높은) 광석에 주는 가산점.")]
    [SerializeField, Min(0f)] private float _smartTargetValueWeight = 1.5f;
    [Tooltip("오버클럭: 연속 파쇄로 얻은 스택이 유지되는 시간(초).")]
    [SerializeField, Min(0.1f)] private float _overclockDurationSeconds = 4f;
    [SerializeField, Min(1)] private int _overclockMaxStacks = 5;

    [Header("Touch")]
    [SerializeField, Min(0f)] private float _touchOffsetY = 1.2f;

    [Header("Run")]
    [SerializeField, Min(1)] private int _defaultOreCount = 4;
    [SerializeField, Min(MinimumPositiveValue)] private float _runDurationSeconds = 10f;
    [SerializeField, Range(0f, 1f)] private float _rareOreEventChancePerRun = 0.01f;

    [Header("Rare Event")]
    [SerializeField, Min(1)] private int _rareEventTapCount = 5;
    [Tooltip("v3 이하 골드 보상(호환용 유지, v4부터 쓰지 않음).")]
    [SerializeField, Min(0)] private int _rareEventGoldReward = 50;
    [Tooltip("v4 잭팟 보상: 희귀 광석을 추가로 주는 보유 원석 수.")]
    [SerializeField, Min(0)] private int _rareEventBonusOreReward = 3;
    [SerializeField, Min(0)] private int _rareEventBonusXp = 10;
    [SerializeField, Min(0f)] private float _rareEventJackpotHoldSeconds = 0.6f;

    [Header("Spawn")]
    [Tooltip("카메라를 못 찾는 경우에만 쓰는 기본 스폰 영역 크기. 실제 스폰 영역은 카메라 가시 영역에서 아래 여백을 뺀 값이다.")]
    [SerializeField, Min(1f)] private float _spawnAreaWidth = 5f;
    [SerializeField, Min(1f)] private float _spawnAreaHeight = 3f;

    [Header("Spawn Area Margin")]
    [Tooltip("화면 가장자리에서 띄우는 여백(월드 단위). 광석 1개 두께(32px @ PPU 32 = 1유닛)를 기준으로 한다.")]
    [SerializeField, Min(0f)] private float _spawnEdgeMargin = 1f;
    [Tooltip("화면 높이 대비 상단 HUD(타이머·광석 수·골드 등)에 가리지 않게 비워 둘 비율.")]
    [SerializeField, Range(0f, 0.4f)] private float _spawnHudTopClearance = 0.11f;
    [Tooltip("화면 높이 대비 하단 버튼 줄에 가리지 않게 비워 둘 비율.")]
    [SerializeField, Range(0f, 0.4f)] private float _spawnHudBottomClearance = 0.11f;

    [Header("Spawn Scaling")]
    [Tooltip("광석 1개가 차지할 목표 면적(월드 단위²). 4면 지터(0.25)를 포함해 2×2칸에 들어가 서로 겹치지 않는다.")]
    [SerializeField, Min(0.25f)] private float _spawnAreaPerOre = 4f;
    [Tooltip("동시 스폰 수의 상한. 업그레이드 합계가 이 값을 넘으면 여기서 잘린다(기본 1,500).")]
    [SerializeField, Min(1)] private int _maxOreCount = 1500;

    [Header("Camera / Ore Readability (v4)")]
    [Tooltip("소량일 때 카메라가 줌인할 수 있는 최소 orthographic size. 기준 카메라(5.4)보다 작으면 초반 광석이 크게 보인다.")]
    [SerializeField, Min(0.5f)] private float _minCameraOrthoSize = 2.2f;
    [Tooltip("광석 월드 크기를 칸 크기(√_spawnAreaPerOre)에 곱하는 비율. 1에 가까울수록 칸을 꽉 채워 '점'처럼 보이지 않는다.")]
    [SerializeField, Range(0.3f, 1.2f)] private float _oreCellFill = 0.8f;
    [Tooltip("카메라가 줌아웃되어도 보장하는 최소 화면 높이 대비 광석 비율.")]
    [SerializeField, Range(0f, 0.2f)] private float _minOreScreenFraction = 0.02f;
    [Tooltip("초반 줌인 상태에서 광석이 화면을 너무 덮지 않도록 하는 최대 화면 높이 대비 비율.")]
    [SerializeField, Range(0.01f, 0.4f)] private float _maxOreScreenFraction = 0.16f;

    [Header("Spawn Placement")]
    // 칸 크기 대비 흔들림 비율. 0.45를 넘으면 흔들림이 자기 칸을 벗어나 이웃 칸과 겹칠 수 있다.
    [SerializeField, Range(0f, 0.45f)] private float _spawnJitterRatio = 0.25f;

    [Header("Run Reward")]
    [SerializeField, Min(1f)] private float _clearBonusXpMultiplier = 1.3f;
    [SerializeField, Min(0)] private int _baseXpPerOre = 1;

    [Header("Player Level")]
    [SerializeField, Min(1)] private int _baseLevelUpXp = 3;
    [SerializeField, Min(0)] private int _levelUpXpIncrement = 2;
    [SerializeField, Min(1)] private int _skillPointsPerLevel = 1;

    public float BaseMiningRadius => _baseMiningRadius;
    public float MinMiningRadius => _minMiningRadius;
    public float TickInterval => _tickInterval;
    public float MinTickInterval => _minTickInterval;
    public int BaseTickDamage => _baseTickDamage;
    public float CritDamageMultiplier => _critDamageMultiplier;
    public float DroneTickInterval => _droneTickInterval;
    public float BombCooldownSeconds => _bombCooldownSeconds;
    public float BombRadius => _bombRadius;
    public int BombDamage => _bombDamage;
    public int BombDamagePerLevel => _bombDamagePerLevel;
    public float BombRadiusPerLevel => _bombRadiusPerLevel;
    public int MaxDroneCount => _maxDroneCount;
    public float SmartTargetHpWeight => _smartTargetHpWeight;
    public float SmartTargetValueWeight => _smartTargetValueWeight;
    public float OverclockDurationSeconds => _overclockDurationSeconds;
    public int OverclockMaxStacks => _overclockMaxStacks;
    public int RareEventBonusOreReward => _rareEventBonusOreReward;
    public float MinCameraOrthoSize => _minCameraOrthoSize;
    public float OreCellFill => _oreCellFill;
    public float MinOreScreenFraction => _minOreScreenFraction;
    public float MaxOreScreenFraction => _maxOreScreenFraction;
    public float TouchOffsetY => _touchOffsetY;
    public int DefaultOreCount => _defaultOreCount;
    public float RunDurationSeconds => _runDurationSeconds;
    public float RareOreEventChancePerRun => _rareOreEventChancePerRun;
    public int RareEventTapCount => _rareEventTapCount;
    public int RareEventGoldReward => _rareEventGoldReward;
    public int RareEventBonusXp => _rareEventBonusXp;
    public float RareEventJackpotHoldSeconds => _rareEventJackpotHoldSeconds;
    public float SpawnAreaWidth => _spawnAreaWidth;
    public float SpawnAreaHeight => _spawnAreaHeight;
    public float SpawnEdgeMargin => _spawnEdgeMargin;
    public float SpawnHudTopClearance => _spawnHudTopClearance;
    public float SpawnHudBottomClearance => _spawnHudBottomClearance;
    public float SpawnAreaPerOre => _spawnAreaPerOre;
    public int MaxOreCount => _maxOreCount;
    public float SpawnJitterRatio => _spawnJitterRatio;
    public float ClearBonusXpMultiplier => _clearBonusXpMultiplier;
    public int BaseXpPerOre => _baseXpPerOre;
    public int BaseLevelUpXp => _baseLevelUpXp;
    public int LevelUpXpIncrement => _levelUpXpIncrement;
    public int SkillPointsPerLevel => _skillPointsPerLevel;

    private void OnValidate()
    {
        _minMiningRadius = Mathf.Max(MinimumPositiveValue, _minMiningRadius);
        _baseMiningRadius = Mathf.Max(_minMiningRadius, _baseMiningRadius);
        _tickInterval = Mathf.Max(MinimumPositiveValue, _tickInterval);
        _minTickInterval = Mathf.Max(MinimumPositiveValue, _minTickInterval);
        _baseTickDamage = Mathf.Max(1, _baseTickDamage);
        _critDamageMultiplier = Mathf.Max(1f, _critDamageMultiplier);
        _droneTickInterval = Mathf.Max(MinimumPositiveValue, _droneTickInterval);
        _bombCooldownSeconds = Mathf.Max(MinimumPositiveValue, _bombCooldownSeconds);
        _bombRadius = Mathf.Max(MinimumPositiveValue, _bombRadius);
        _bombDamage = Mathf.Max(1, _bombDamage);
        _bombDamagePerLevel = Mathf.Max(0, _bombDamagePerLevel);
        _bombRadiusPerLevel = Mathf.Max(0f, _bombRadiusPerLevel);
        _maxDroneCount = Mathf.Max(1, _maxDroneCount);
        _smartTargetHpWeight = Mathf.Max(0f, _smartTargetHpWeight);
        _smartTargetValueWeight = Mathf.Max(0f, _smartTargetValueWeight);
        _overclockDurationSeconds = Mathf.Max(0.1f, _overclockDurationSeconds);
        _overclockMaxStacks = Mathf.Max(1, _overclockMaxStacks);
        _rareEventBonusOreReward = Mathf.Max(0, _rareEventBonusOreReward);
        _minCameraOrthoSize = Mathf.Max(0.5f, _minCameraOrthoSize);
        _oreCellFill = Mathf.Clamp(_oreCellFill, 0.3f, 1.2f);
        _minOreScreenFraction = Mathf.Clamp(_minOreScreenFraction, 0f, 0.2f);
        _maxOreScreenFraction = Mathf.Clamp(_maxOreScreenFraction, 0.01f, 0.4f);
        _touchOffsetY = Mathf.Max(0f, _touchOffsetY);
        _defaultOreCount = Mathf.Max(1, _defaultOreCount);
        _runDurationSeconds = Mathf.Max(MinimumPositiveValue, _runDurationSeconds);
        _rareOreEventChancePerRun = Mathf.Clamp01(_rareOreEventChancePerRun);
        _rareEventTapCount = Mathf.Max(1, _rareEventTapCount);
        _rareEventGoldReward = Mathf.Max(0, _rareEventGoldReward);
        _rareEventBonusXp = Mathf.Max(0, _rareEventBonusXp);
        _rareEventJackpotHoldSeconds = Mathf.Max(0f, _rareEventJackpotHoldSeconds);
        _spawnAreaWidth = Mathf.Max(1f, _spawnAreaWidth);
        _spawnAreaHeight = Mathf.Max(1f, _spawnAreaHeight);
        _spawnEdgeMargin = Mathf.Max(0f, _spawnEdgeMargin);
        _spawnHudTopClearance = Mathf.Clamp(_spawnHudTopClearance, 0f, 0.4f);
        _spawnHudBottomClearance = Mathf.Clamp(_spawnHudBottomClearance, 0f, 0.4f);
        _spawnAreaPerOre = Mathf.Max(0.25f, _spawnAreaPerOre);
        _maxOreCount = Mathf.Max(1, _maxOreCount);
        _spawnJitterRatio = Mathf.Clamp(_spawnJitterRatio, 0f, 0.45f);
        _clearBonusXpMultiplier = Mathf.Max(1f, _clearBonusXpMultiplier);
        _baseXpPerOre = Mathf.Max(0, _baseXpPerOre);
        _baseLevelUpXp = Mathf.Max(1, _baseLevelUpXp);
        _levelUpXpIncrement = Mathf.Max(0, _levelUpXpIncrement);
        _skillPointsPerLevel = Mathf.Max(1, _skillPointsPerLevel);
    }
}
