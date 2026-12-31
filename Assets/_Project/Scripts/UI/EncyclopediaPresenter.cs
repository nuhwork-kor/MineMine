using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 도감 MVP의 Presenter. 광산 필터(1~6)로 고른 광산의 광석 6종만 행에 채우고,
/// 발견 수(발견 X/6)·마스터리 레벨·레벨업 가능 여부를 갱신한다.
/// </summary>
public sealed class EncyclopediaPresenter : IDisposable
{
    private readonly List<OreDataSO> _activeOres = new();
    private EncyclopediaView _view;
    private OreMasteryService _mastery;
    private IReadOnlyList<MineZoneSO> _zones;
    private int _selectedZoneIndex;

    public void Initialize(EncyclopediaView view, OreMasteryService mastery, IReadOnlyList<MineZoneSO> zones = null)
    {
        Dispose();
        _view = view;
        _mastery = mastery;
        _zones = zones;
        _selectedZoneIndex = 0;

        _view.OreLevelUpClicked += HandleLevelUp;
        _view.LevelUpAllClicked += HandleLevelUpAll;
        _view.ZoneFilterClicked += HandleZoneFilterClicked;
        _mastery.MasteryChanged += Refresh;
        Refresh();
    }

    public void Dispose()
    {
        if (_view is null)
        {
            return;
        }

        _view.OreLevelUpClicked -= HandleLevelUp;
        _view.LevelUpAllClicked -= HandleLevelUpAll;
        _view.ZoneFilterClicked -= HandleZoneFilterClicked;
        _mastery.MasteryChanged -= Refresh;
        _view = null;
        _zones = null;
    }

    private void HandleLevelUp(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _activeOres.Count || _activeOres[rowIndex] == null)
        {
            return;
        }

        _mastery.TryLevelUp(_activeOres[rowIndex].Id);
    }

    private void HandleLevelUpAll() => _mastery.LevelUpAll();

    private void HandleZoneFilterClicked(int index)
    {
        if (_zones == null || index < 0 || index >= _zones.Count || index == _selectedZoneIndex)
        {
            return;
        }

        _selectedZoneIndex = index;
        Refresh();
    }

    private void Refresh()
    {
        _activeOres.Clear();
        MineZoneSO zone = null;
        bool hasZones = _zones != null && _zones.Count > 0;
        if (hasZones)
        {
            _selectedZoneIndex = Mathf.Clamp(_selectedZoneIndex, 0, _zones.Count - 1);
            zone = _zones[_selectedZoneIndex];
            AppendZoneOres(zone, _activeOres);
            _view.SetZoneFilter(_zones.Count, _selectedZoneIndex);
        }
        else
        {
            // 광산 데이터가 없는 이전 씬 호환: 표시 가능한 행 수만큼 전체 광석 목록에서 채운다.
            for (int i = 0; i < _view.Ores.Count && i < _view.RowCount; i++)
            {
                if (_view.Ores[i] != null)
                {
                    _activeOres.Add(_view.Ores[i]);
                }
            }
        }

        int found = 0;
        for (int i = 0; i < _activeOres.Count; i++)
        {
            if (_mastery.GetCollectedCount(_activeOres[i].Id) > 0)
            {
                found++;
            }
        }

        string prefix = zone != null ? $"{zone.ZoneName} · " : "";
        _view.SetZoneProgress($"{prefix}발견 {found}/{_activeOres.Count}");

        for (int i = 0; i < _view.RowCount; i++)
        {
            OreDataSO ore = i < _activeOres.Count ? _activeOres[i] : null;
            if (ore == null)
            {
                _view.SetRow(i, string.Empty, false);
                continue;
            }

            int level = _mastery.GetMasteryLevel(ore.Id);
            int collected = _mastery.GetCollectedCount(ore.Id);
            long required = (level + 1L) * _mastery.GetXpPerLevel(ore.Id);
            string text = $"{ore.DisplayName}  Lv {level}  {collected}/{required}";
            _view.SetRow(i, text, _mastery.CanLevelUp(ore.Id));
        }

        _view.SetLevelUpAll(_mastery.HasAnyLevelUpAvailable());
    }

    private static void AppendZoneOres(MineZoneSO zone, List<OreDataSO> target)
    {
        if (zone == null)
        {
            return;
        }

        IReadOnlyList<OreDataSO> regular = zone.RegularOres;
        for (int i = 0; i < regular.Count; i++)
        {
            if (regular[i] != null)
            {
                target.Add(regular[i]);
            }
        }

        IReadOnlyList<OreDataSO> rare = zone.RareEventOres;
        for (int i = 0; i < rare.Count; i++)
        {
            if (rare[i] != null)
            {
                target.Add(rare[i]);
            }
        }
    }
}
