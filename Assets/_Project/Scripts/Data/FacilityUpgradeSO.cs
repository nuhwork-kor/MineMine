using System;
using System.Collections.Generic;
using UnityEngine;

// 기존 시설의 직렬화 번호는 유지한다.
public enum FacilityEffectType
{
    Luck = 1,
    ValueMultiplier = 2,
    RunDuration = 3,
    SpawnExpansion = 4,
    SkillChance = 13,
    SkillDamage = 14,
    SkillRange = 15,
    RareDetection = 16,
}

public enum FacilityLabCategory { Chain = 1, Mining = 2, LuckRare = 3, ZoneTime = 4 }

[CreateAssetMenu(fileName = "FacilityUpgrade", menuName = "MineMine/Data/FacilityUpgrade")]
public sealed class FacilityUpgradeSO : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string _id;
    [SerializeField] private string _displayName;
    [SerializeField] private FacilityLabCategory _labCategory = FacilityLabCategory.Mining;
    [Tooltip("연구소 카드의 아이콘(선택). 비어 있으면 분류 색 타일로 표시한다.")]
    [SerializeField] private Sprite _icon;

    [Header("Upgrade")]
    [SerializeField] private FacilityEffectType _effectType = FacilityEffectType.Luck;
    [SerializeField, Min(1)] private int _maxLevel = 1;
    [SerializeField, Min(1f)] private float _costGrowth = 1.5f;

    [Header("Ore Cost (v4 원석 비용)")]
    [Tooltip("1레벨 강화의 기본 원석 비용(최대 5종). 레벨이 오를수록 _costGrowth 배로 늘어난다.")]
    [SerializeField] private OreCostEntry[] _baseOreCost = Array.Empty<OreCostEntry>();
    [Tooltip("비용 원석이 속한 광산 ID. 모든 비용 원석은 이 광산의 일반 원석이어야 한다.")]
    [SerializeField] private string _oreCostZoneId = "stone_mine";

    [Header("Effect")]
    [Tooltip("시간 연장은 초 단위, 확률과 배율은 소수 비율로 지정한다.")]
    [SerializeField, Min(0f)] private float _valuePerLevel;
    [SerializeField, Min(0)] private int _spawnCountPerLevel;
    [SerializeField, Min(0f)] private float _mapWidthPerLevel;

    public string Id => _id;
    public string DisplayName => _displayName;
    public FacilityEffectType EffectType => _effectType;
    public Sprite Icon => _icon;

    public FacilityLabCategory LabCategory => _labCategory;
    public int MaxLevel => _maxLevel;
    public float CostGrowth => _costGrowth;
    public float ValuePerLevel => _valuePerLevel;
    public int SpawnCountPerLevel => _spawnCountPerLevel;
    public float MapWidthPerLevel => _mapWidthPerLevel;
    public IReadOnlyList<OreCostEntry> BaseOreCost => _baseOreCost ?? Array.Empty<OreCostEntry>();
    public string OreCostZoneId => _oreCostZoneId;
    public bool IsMaxLevel(int level) => level >= _maxLevel;

    private void OnValidate()
    {
        _maxLevel = Mathf.Max(1, _maxLevel);
        _costGrowth = Mathf.Max(1f, _costGrowth);
        _valuePerLevel = Mathf.Max(0f, _valuePerLevel);
        _spawnCountPerLevel = Mathf.Max(0, _spawnCountPerLevel);
        _mapWidthPerLevel = Mathf.Max(0f, _mapWidthPerLevel);
        _baseOreCost ??= Array.Empty<OreCostEntry>();
    }
}
