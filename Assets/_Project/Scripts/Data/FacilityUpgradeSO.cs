using System;
using System.Collections.Generic;
using UnityEngine;

public enum FacilityCategory { Crew, Lab }

// v4: 기존 Drone(0)은 옛 저장 호환용으로만 남기고, 드론 8종을 개별 효과 타입으로 나눈다.
public enum FacilityEffectType
{
    Drone = 0,
    Luck = 1,
    ValueMultiplier = 2,
    RunDuration = 3,
    SpawnExpansion = 4,
    DroneDamage = 5,
    DroneAttackSpeed = 6,
    DroneMoveSpeed = 7,
    DroneCount = 8,
    DroneRadius = 9,
    DroneLuckCrit = 10,
    DroneSmartTarget = 11,
    DroneOverclock = 12,
}

// 연구소 서브 탭 분류(MM-18). Auto(0)는 에셋에 값이 없는 기존 시설을 효과 타입으로 자동 분류하는 기본값이다.
public enum FacilityLabCategory { Auto, Drone, Mining, LuckRare, ZoneTime }

[CreateAssetMenu(fileName = "FacilityUpgrade", menuName = "MineMine/Data/FacilityUpgrade")]
public sealed class FacilityUpgradeSO : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string _id;
    [SerializeField] private string _displayName;
    [SerializeField] private FacilityCategory _category = FacilityCategory.Lab;
    [Tooltip("연구소 서브 탭 분류. Auto면 EffectType으로 자동 분류한다(기존 에셋 호환).")]
    [SerializeField] private FacilityLabCategory _labCategory = FacilityLabCategory.Auto;
    [Tooltip("연구소 카드의 아이콘(선택). 비어 있으면 분류 색 타일로 표시한다.")]
    [SerializeField] private Sprite _icon;

    [Header("Upgrade")]
    [SerializeField] private FacilityEffectType _effectType = FacilityEffectType.Luck;
    [SerializeField, Min(1)] private int _maxLevel = 1;
    [Tooltip("v3 이하 골드 비용. v4부터 비용은 _baseOreCost + _costGrowth로 계산한다(필드는 호환용 유지).")]
    [SerializeField, Min(0)] private int _baseCost = 10;
    [SerializeField, Min(1f)] private float _costGrowth = 1.5f;

    [Header("Ore Cost (v4 원석 비용)")]
    [Tooltip("1레벨 강화의 기본 원석 비용(최대 5종). 레벨이 오를수록 _costGrowth 배로 늘어난다.")]
    [SerializeField] private OreCostEntry[] _baseOreCost = Array.Empty<OreCostEntry>();
    [Tooltip("비용 원석이 속한 광산 ID. 모든 비용 원석은 이 광산의 일반 원석이어야 한다.")]
    [SerializeField] private string _oreCostZoneId = "stone_mine";

    [Header("Effect")]
    [Tooltip("Luck·ValueMultiplier·AttackSpeed는 비율(0.1 = +10%p), RunDuration은 초 단위입니다. Drone·SpawnExpansion은 별도 필드를 씁니다.")]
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

    [Header("Drone Special (v4)")]
    [Tooltip("드론 행운/치명타: 레벨당 추가 드랍 확률(0.04 = +4%p). 치명타 확률은 _valuePerLevel을 쓴다.")]
    [SerializeField, Min(0f)] private float _bonusDropChancePerLevel;

    public string Id => _id;
    public string DisplayName => _displayName;
    public FacilityCategory Category => _category;
    public FacilityEffectType EffectType => _effectType;
    public Sprite Icon => _icon;

    // 실제로 노출할 연구소 분류. Auto로 남아 있으면 효과 타입에서 유추해 기존 에셋도 그대로 동작한다.
    public FacilityLabCategory LabCategory => _labCategory != FacilityLabCategory.Auto ? _labCategory : DeriveLabCategory();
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
    public IReadOnlyList<OreCostEntry> BaseOreCost => _baseOreCost ?? Array.Empty<OreCostEntry>();
    public string OreCostZoneId => _oreCostZoneId;
    public float BonusDropChancePerLevel => _bonusDropChancePerLevel;

    public bool IsDroneUpgrade =>
        _effectType == FacilityEffectType.Drone ||
        _effectType == FacilityEffectType.DroneDamage ||
        _effectType == FacilityEffectType.DroneAttackSpeed ||
        _effectType == FacilityEffectType.DroneMoveSpeed ||
        _effectType == FacilityEffectType.DroneCount ||
        _effectType == FacilityEffectType.DroneRadius ||
        _effectType == FacilityEffectType.DroneLuckCrit ||
        _effectType == FacilityEffectType.DroneSmartTarget ||
        _effectType == FacilityEffectType.DroneOverclock;

    // v3 이하 골드 비용 계산(호환용). v4 강화 비용은 UpgradeService가 원석 목록으로 계산한다.
    public int GetCost(int currentLevel) => Mathf.RoundToInt(_baseCost * Mathf.Pow(_costGrowth, Mathf.Max(0, currentLevel)));
    public bool IsMaxLevel(int level) => level >= _maxLevel;

    private FacilityLabCategory DeriveLabCategory()
    {
        switch (_effectType)
        {
            case FacilityEffectType.Drone:
            case FacilityEffectType.DroneDamage:
            case FacilityEffectType.DroneAttackSpeed:
            case FacilityEffectType.DroneMoveSpeed:
            case FacilityEffectType.DroneCount:
            case FacilityEffectType.DroneRadius:
            case FacilityEffectType.DroneLuckCrit:
            case FacilityEffectType.DroneSmartTarget:
            case FacilityEffectType.DroneOverclock:
                return FacilityLabCategory.Drone;
            case FacilityEffectType.Luck:
                return FacilityLabCategory.LuckRare;
            case FacilityEffectType.RunDuration:
            case FacilityEffectType.SpawnExpansion:
                return FacilityLabCategory.ZoneTime;
            default:
                // 광석 가치처럼 광석을 더 많이/높게 캐는 시설은 채굴 탭에 둔다.
                return FacilityLabCategory.Mining;
        }
    }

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
        _bonusDropChancePerLevel = Mathf.Max(0f, _bonusDropChancePerLevel);
        _baseOreCost ??= Array.Empty<OreCostEntry>();
    }
}
