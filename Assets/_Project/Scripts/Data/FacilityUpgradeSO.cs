using UnityEngine;

public enum FacilityCategory { Crew, Lab }
public enum FacilityEffectType { Drone, Luck, ValueMultiplier, RunDuration, SpawnExpansion }

[CreateAssetMenu(fileName = "FacilityUpgrade", menuName = "MineMine/Data/FacilityUpgrade")]
public sealed class FacilityUpgradeSO : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string _id;
    [SerializeField] private string _displayName;
    [SerializeField] private FacilityCategory _category = FacilityCategory.Lab;

    [Header("Upgrade")]
    [SerializeField] private FacilityEffectType _effectType = FacilityEffectType.Luck;
    [SerializeField, Min(1)] private int _maxLevel = 1;
    [SerializeField, Min(0)] private int _baseCost = 10;
    [SerializeField, Min(1f)] private float _costGrowth = 1.5f;

    [Header("Effect")]
    [Tooltip("Luck·ValueMultiplier는 비율(0.1 = +10%p), RunDuration은 초 단위입니다. Drone·SpawnExpansion은 별도 필드를 씁니다.")]
    [SerializeField, Min(0f)] private float _valuePerLevel;
    [SerializeField, Min(0)] private int _spawnCountPerLevel;
    [SerializeField, Min(0f)] private float _mapWidthPerLevel;

    [Header("Drone Stats")]
    [SerializeField, Min(0)] private int _droneBaseDamage = 1;
    [SerializeField, Min(0)] private int _droneDamagePerLevel = 1;
    [SerializeField, Min(0f)] private float _droneBaseSpeed = 1.5f;
    [SerializeField, Min(0f)] private float _droneSpeedPerLevel = 0.25f;
    [SerializeField, Min(0f)] private float _droneBaseRadius = 0.8f;
    [SerializeField, Min(0f)] private float _droneRadiusPerLevel = 0.1f;

    public string Id => _id;
    public string DisplayName => _displayName;
    public FacilityCategory Category => _category;
    public FacilityEffectType EffectType => _effectType;
    public int MaxLevel => _maxLevel;
    public int BaseCost => _baseCost;
    public float CostGrowth => _costGrowth;
    public float ValuePerLevel => _valuePerLevel;
    public int SpawnCountPerLevel => _spawnCountPerLevel;
    public float MapWidthPerLevel => _mapWidthPerLevel;
    public int DroneBaseDamage => _droneBaseDamage;
    public int DroneDamagePerLevel => _droneDamagePerLevel;
    public float DroneBaseSpeed => _droneBaseSpeed;
    public float DroneSpeedPerLevel => _droneSpeedPerLevel;
    public float DroneBaseRadius => _droneBaseRadius;
    public float DroneRadiusPerLevel => _droneRadiusPerLevel;

    public int GetCost(int currentLevel) => Mathf.RoundToInt(_baseCost * Mathf.Pow(_costGrowth, Mathf.Max(0, currentLevel)));
    public bool IsMaxLevel(int level) => level >= _maxLevel;

    private void OnValidate()
    {
        _maxLevel = Mathf.Max(1, _maxLevel);
        _baseCost = Mathf.Max(0, _baseCost);
        _costGrowth = Mathf.Max(1f, _costGrowth);
        _valuePerLevel = Mathf.Max(0f, _valuePerLevel);
        _spawnCountPerLevel = Mathf.Max(0, _spawnCountPerLevel);
        _mapWidthPerLevel = Mathf.Max(0f, _mapWidthPerLevel);
        _droneBaseDamage = Mathf.Max(0, _droneBaseDamage);
        _droneDamagePerLevel = Mathf.Max(0, _droneDamagePerLevel);
        _droneBaseSpeed = Mathf.Max(0f, _droneBaseSpeed);
        _droneSpeedPerLevel = Mathf.Max(0f, _droneSpeedPerLevel);
        _droneBaseRadius = Mathf.Max(0f, _droneBaseRadius);
        _droneRadiusPerLevel = Mathf.Max(0f, _droneRadiusPerLevel);
    }
}
