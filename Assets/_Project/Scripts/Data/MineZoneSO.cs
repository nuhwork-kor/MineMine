using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "MineZone", menuName = "MineMine/Data/MineZone")]
public sealed class MineZoneSO : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string _zoneId;
    [SerializeField] private string _zoneName;

    [Header("Unlock")]
    [SerializeField, Min(0)] private int _unlockCost;

    [Header("Ore Tables")]
    [SerializeField] private OreDataSO[] _regularOres = Array.Empty<OreDataSO>();
    [SerializeField, Tooltip("IsRareEvent가 켜진 이 광산 전용 광석만 연결합니다.")]
    private OreDataSO[] _rareEventOres = Array.Empty<OreDataSO>();

    public string ZoneId => _zoneId;
    public string ZoneName => _zoneName;
    public int UnlockCost => _unlockCost;
    public IReadOnlyList<OreDataSO> RegularOres => _regularOres ?? Array.Empty<OreDataSO>();
    public IReadOnlyList<OreDataSO> RareEventOres => _rareEventOres ?? Array.Empty<OreDataSO>();

    private void OnValidate()
    {
        _unlockCost = Mathf.Max(0, _unlockCost);
    }
}
