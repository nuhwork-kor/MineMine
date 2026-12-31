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

    [Header("Theme")]
    [SerializeField, Tooltip("이 광산을 선택하거나 런을 시작할 때 메인 카메라 배경으로 적용되는 색입니다.")]
    private Color _backgroundColor = new Color(0.11f, 0.13f, 0.18f, 1f);
    [SerializeField, Tooltip("허브 캐러셀 대표 그림(선택). 비어 있으면 테마 색 실루엣으로 대신 표시합니다.")]
    private Sprite _previewSprite;

    public string ZoneId => _zoneId;
    public string ZoneName => _zoneName;
    public int UnlockCost => _unlockCost;
    public IReadOnlyList<OreDataSO> RegularOres => _regularOres ?? Array.Empty<OreDataSO>();
    public IReadOnlyList<OreDataSO> RareEventOres => _rareEventOres ?? Array.Empty<OreDataSO>();
    public Color BackgroundColor => _backgroundColor;
    public Sprite PreviewSprite => _previewSprite;

    private void OnValidate()
    {
        _unlockCost = Mathf.Max(0, _unlockCost);
    }
}
