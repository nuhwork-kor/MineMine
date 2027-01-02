using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// v4.1 도감 Presenter. 6개 광산의 광석(일반 5 + 희귀 1)을 순서대로 36칸 그리드에 채우고,
/// 마스터리 레벨·진행 게이지(현재/필요)·레벨업 가능 여부·원석 능력치(레벨당 효과 + 현재 누적)를 갱신한다.
/// 상단 헤더는 발견률 %와 게이지 바로 보여 준다(‘레벨업 가능’ 텍스트 없음).
/// 수집량이 여러 임계치를 넘으면(오버플로) [레벨업!]·[모두 레벨업] 모두 밀린 레벨을 한 번에 올린다(OreMasteryService).
/// </summary>
public sealed class EncyclopediaPresenter : IDisposable
{
    private readonly List<OreDataSO> _allOres = new();
    private EncyclopediaView _view;
    private OreMasteryService _mastery;
    private IReadOnlyList<MineZoneSO> _zones;

    public void Initialize(EncyclopediaView view, OreMasteryService mastery, IReadOnlyList<MineZoneSO> zones = null)
    {
        Dispose();
        if (view == null || mastery == null)
        {
            Debug.LogWarning("EncyclopediaPresenter에 EncyclopediaView와 OreMasteryService를 연결하세요.");
            return;
        }

        _view = view;
        _mastery = mastery;
        _zones = zones;

        BuildOreList();

        _view.OreLevelUpClicked += HandleLevelUp;
        _view.LevelUpAllClicked += HandleLevelUpAll;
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
        _mastery.MasteryChanged -= Refresh;
        _view = null;
        _mastery = null;
        _zones = null;
    }

    // 광산 순서대로 일반 5종 + 희귀 1종을 평평한 목록으로 만든다(6개 광산 = 36칸).
    private void BuildOreList()
    {
        _allOres.Clear();
        if (_zones == null)
        {
            return;
        }

        for (int z = 0; z < _zones.Count; z++)
        {
            MineZoneSO zone = _zones[z];
            if (zone == null)
            {
                continue;
            }

            AppendOres(zone.RegularOres);
            AppendOres(zone.RareEventOres);
        }
    }

    private void AppendOres(IReadOnlyList<OreDataSO> ores)
    {
        if (ores == null)
        {
            return;
        }

        for (int i = 0; i < ores.Count; i++)
        {
            if (ores[i] != null && !string.IsNullOrWhiteSpace(ores[i].Id))
            {
                _allOres.Add(ores[i]);
            }
        }
    }

    private void HandleLevelUp(int cellIndex)
    {
        if (cellIndex < 0 || cellIndex >= _allOres.Count)
        {
            return;
        }

        _mastery.TryLevelUp(_allOres[cellIndex].Id);
    }

    private void HandleLevelUpAll() => _mastery.LevelUpAll();

    private void Refresh()
    {
        if (_view == null || _mastery == null)
        {
            return;
        }

        int count = Mathf.Min(_allOres.Count, _view.CellCapacity);
        _view.SetCellCount(count);

        int found = 0;
        for (int i = 0; i < count; i++)
        {
            OreDataSO ore = _allOres[i];
            int level = _mastery.GetMasteryLevel(ore.Id);
            int collected = _mastery.GetCollectedCount(ore.Id);
            int xpPerLevel = Mathf.Max(1, _mastery.GetXpPerLevel(ore.Id));
            long required = (level + 1L) * xpPerLevel;
            float gauge = required > 0 ? collected / (float)required : 0f;

            bool canLevelUp = _mastery.CanLevelUp(ore.Id);
            int pending = _mastery.GetLevelUpCount(ore.Id);
            string levelUpLabel = pending > 1 ? $"레벨업! ×{pending}" : "레벨업!";
            // 원석 능력치: 레벨당 효과 + 현재 마스터리 레벨까지의 누적 합산 수치.
            MasteryStatType statType = ore.MasteryStatType;
            float bonusPerLevel = ore.MasteryBonusPerLevel;
            string statEffect = MasteryStatText.FormatEffect(statType, bonusPerLevel);
            string statCurrent = MasteryStatText.FormatCurrent(statType, bonusPerLevel, level);

            _view.SetCell(i, ore.GemSprite, ore.DisplayName, $"레벨 {level}", $"{collected}/{required}", gauge,
                statEffect, statCurrent, canLevelUp, levelUpLabel);

            if (collected > 0)
            {
                found++;
            }
        }

        // 상단 헤더: 발견률 %와 게이지 바. ‘레벨업 가능’ 문구는 제거했다.
        float discoveryRatio = count > 0 ? found / (float)count : 0f;
        int percent = Mathf.RoundToInt(discoveryRatio * 100f);
        _view.SetSummary($"발견 {percent}% ({found} / {count})");
        _view.SetDiscoveryGauge(discoveryRatio);
        _view.SetLevelUpAll(_mastery.HasAnyLevelUpAvailable());
    }
}
