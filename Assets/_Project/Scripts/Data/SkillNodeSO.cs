using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "SkillNode", menuName = "MineMine/Data/SkillNode")]
public sealed class SkillNodeSO : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string _id;
    [SerializeField] private string _displayName;
    [SerializeField] private Vector2 _uiPosition;

    [Header("Upgrade")]
    [SerializeField] private string[] _prerequisiteIds = Array.Empty<string>();
    [SerializeField, Min(1)] private int _maxLevel = 1;
    [SerializeField, Min(1)] private int _skillPointCost = 1;

    [Header("Effect")]
    [SerializeField] private MasteryStatType _statType = MasteryStatType.None;
    // TickDamage·MiningRadius는 절대값, AttackSpeed·CritChance·ValueMultiplier·Luck은 비율(0.1 = +10%p).
    // Bomb은 Week 3 발동 로직을 위한 자리로, 지금은 값이 0이고 효과가 없다.
    [SerializeField, Min(0f)] private float _valuePerLevel;

    public string Id => _id;
    public string DisplayName => _displayName;
    public IReadOnlyList<string> PrerequisiteIds => _prerequisiteIds ?? Array.Empty<string>();
    public int MaxLevel => _maxLevel;
    public int SkillPointCost => _skillPointCost;
    public MasteryStatType StatType => _statType;
    public float ValuePerLevel => _valuePerLevel;
    public Vector2 UiPosition => _uiPosition;

    private void OnValidate()
    {
        _prerequisiteIds ??= Array.Empty<string>();
        _maxLevel = Mathf.Max(1, _maxLevel);
        _skillPointCost = Mathf.Max(1, _skillPointCost);
        _valuePerLevel = Mathf.Max(0f, _valuePerLevel);
    }
}
