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

    [Header("Touch")]
    [SerializeField, Min(0f)] private float _touchOffsetY = 1.2f;

    [Header("Run")]
    [SerializeField, Min(1)] private int _defaultOreCount = 4;
    [SerializeField, Min(MinimumPositiveValue)] private float _runDurationSeconds = 10f;
    [SerializeField, Range(0f, 1f)] private float _rareOreEventChancePerRun = 0.01f;

    [Header("Spawn")]
    [SerializeField, Min(1f)] private float _spawnAreaWidth = 5f;
    [SerializeField, Min(1f)] private float _spawnAreaHeight = 3f;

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
    public float TouchOffsetY => _touchOffsetY;
    public int DefaultOreCount => _defaultOreCount;
    public float RunDurationSeconds => _runDurationSeconds;
    public float RareOreEventChancePerRun => _rareOreEventChancePerRun;
    public float SpawnAreaWidth => _spawnAreaWidth;
    public float SpawnAreaHeight => _spawnAreaHeight;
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
        _touchOffsetY = Mathf.Max(0f, _touchOffsetY);
        _defaultOreCount = Mathf.Max(1, _defaultOreCount);
        _runDurationSeconds = Mathf.Max(MinimumPositiveValue, _runDurationSeconds);
        _rareOreEventChancePerRun = Mathf.Clamp01(_rareOreEventChancePerRun);
        _spawnAreaWidth = Mathf.Max(1f, _spawnAreaWidth);
        _spawnAreaHeight = Mathf.Max(1f, _spawnAreaHeight);
        _clearBonusXpMultiplier = Mathf.Max(1f, _clearBonusXpMultiplier);
        _baseXpPerOre = Mathf.Max(0, _baseXpPerOre);
        _baseLevelUpXp = Mathf.Max(1, _baseLevelUpXp);
        _levelUpXpIncrement = Mathf.Max(0, _levelUpXpIncrement);
        _skillPointsPerLevel = Mathf.Max(1, _skillPointsPerLevel);
    }
}
