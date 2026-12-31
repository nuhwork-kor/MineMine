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
    [SerializeField, Min(1)] private int _baseTickDamage = 1;

    [Header("Touch")]
    [SerializeField, Min(0f)] private float _touchOffsetY = 1.2f;

    [Header("Run")]
    [SerializeField, Min(1)] private int _defaultOreCount = 100;
    [SerializeField, Min(MinimumPositiveValue)] private float _runDurationSeconds = 10f;
    [SerializeField, Range(0f, 1f)] private float _rareOreEventChancePerRun = 0.01f;

    public float BaseMiningRadius => _baseMiningRadius;
    public float MinMiningRadius => _minMiningRadius;
    public float TickInterval => _tickInterval;
    public int BaseTickDamage => _baseTickDamage;
    public float TouchOffsetY => _touchOffsetY;
    public int DefaultOreCount => _defaultOreCount;
    public float RunDurationSeconds => _runDurationSeconds;
    public float RareOreEventChancePerRun => _rareOreEventChancePerRun;

    private void OnValidate()
    {
        _minMiningRadius = Mathf.Max(MinimumPositiveValue, _minMiningRadius);
        _baseMiningRadius = Mathf.Max(_minMiningRadius, _baseMiningRadius);
        _tickInterval = Mathf.Max(MinimumPositiveValue, _tickInterval);
        _baseTickDamage = Mathf.Max(1, _baseTickDamage);
        _touchOffsetY = Mathf.Max(0f, _touchOffsetY);
        _defaultOreCount = Mathf.Max(1, _defaultOreCount);
        _runDurationSeconds = Mathf.Max(MinimumPositiveValue, _runDurationSeconds);
        _rareOreEventChancePerRun = Mathf.Clamp01(_rareOreEventChancePerRun);
    }
}
