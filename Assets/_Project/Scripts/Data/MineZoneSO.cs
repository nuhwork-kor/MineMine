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
    [Tooltip("v3 이하 골드 해금 비용(호환용 유지). v4 해금은 _unlockOreCost 원석으로만 한다.")]
    [SerializeField, Min(0)] private int _unlockCost;

    [Header("Unlock (v4 Ore Cost)")]
    [Tooltip("해금에 필요한 원석(최대 5종). 직전 광산의 일반 원석만 쓰고, 기본 광산은 비어 있다.")]
    [SerializeField] private OreCostEntry[] _unlockOreCost = Array.Empty<OreCostEntry>();

    [Header("Ore Tables")]
    [SerializeField] private OreDataSO[] _regularOres = Array.Empty<OreDataSO>();
    [SerializeField, Tooltip("IsRareEvent가 켜진 이 광산 전용 광석만 연결합니다.")]
    private OreDataSO[] _rareEventOres = Array.Empty<OreDataSO>();

    [Header("Theme")]
    [SerializeField, Tooltip("이 광산을 선택하거나 런을 시작할 때 메인 카메라 배경으로 적용되는 색입니다.")]
    private Color _backgroundColor = new Color(0.11f, 0.13f, 0.18f, 1f);
    [SerializeField, Tooltip("허브 캐러셀 대표 그림(선택). 비어 있으면 테마 색 실루엣으로 대신 표시합니다.")]
    private Sprite _previewSprite;
    [SerializeField, Tooltip("v4 아트: 허브 캐러셀 정면에 보여 주는 광산 입구 이미지.")]
    private Sprite _entranceSprite;
    [SerializeField] private Sprite _hubBackgroundSprite;
    [SerializeField, Tooltip("인게임 광산 바닥 이미지.")]
    private Sprite _floorSprite;

    public string ZoneId => _zoneId;
    public string ZoneName => _zoneName;
    public int UnlockCost => _unlockCost;
    public IReadOnlyList<OreCostEntry> UnlockOreCost => _unlockOreCost ?? Array.Empty<OreCostEntry>();
    public bool IsUnlockedByDefault => _unlockCost <= 0 && UnlockOreCost.Count == 0;
    public IReadOnlyList<OreDataSO> RegularOres => _regularOres ?? Array.Empty<OreDataSO>();
    public IReadOnlyList<OreDataSO> RareEventOres => _rareEventOres ?? Array.Empty<OreDataSO>();
    public Color BackgroundColor => _backgroundColor;
    public Sprite PreviewSprite => _previewSprite;
    // 입구 이미지가 없으면 기존 대표 그림으로 폴백한다.
    public Sprite EntranceSprite => _entranceSprite != null ? _entranceSprite : _previewSprite;
    public Sprite HubBackgroundSprite => _hubBackgroundSprite;
    public Sprite FloorSprite => _floorSprite;

    private void OnValidate()
    {
        _unlockCost = Mathf.Max(0, _unlockCost);
        _unlockOreCost ??= Array.Empty<OreCostEntry>();
    }
}
