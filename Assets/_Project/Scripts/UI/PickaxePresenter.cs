using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// v4 곡괭이 업그레이드 창의 Presenter. PickaxeService의 현재 레벨·능력치·특성·비용을 포맷해
/// PickaxeView에 넘기고, [레벨업]/[진화!] 클릭을 PickaxeService.TryUpgrade로 연결한다.
/// 곡괭이 창이 열려 있을 때만 원석 변화를 반영해 런 중 원석 획득마다 문자열을 만들지 않는다.
/// </summary>
public sealed class PickaxePresenter : IDisposable
{
    private PickaxeView _view;
    private PickaxeService _pickaxe;
    private WalletService _wallet;
    private UpgradeService _upgrades;
    private HubView _hub;

    public void Initialize(PickaxeView view, PickaxeService pickaxe, WalletService wallet, UpgradeService upgrades,
                           HubView hub)
    {
        Dispose();
        if (view == null || pickaxe == null || wallet == null || upgrades == null)
        {
            Debug.LogWarning("PickaxePresenter에 PickaxeView, PickaxeService, WalletService, UpgradeService를 모두 연결하세요.");
            return;
        }

        _view = view;
        _pickaxe = pickaxe;
        _wallet = wallet;
        _upgrades = upgrades;
        _hub = hub;

        _pickaxe.PickaxeChanged += HandlePickaxeChanged;
        _wallet.OreInventoryChanged += HandleOreInventoryChanged;
        _view.LevelUpClicked += HandleLevelUpClicked;
        if (_hub != null)
        {
            _hub.OverlayChanged += HandleOverlayChanged;
        }

        Refresh();
    }

    public void Dispose()
    {
        if (_view != null)
        {
            _view.LevelUpClicked -= HandleLevelUpClicked;
        }

        if (_pickaxe != null)
        {
            _pickaxe.PickaxeChanged -= HandlePickaxeChanged;
        }

        if (_wallet != null)
        {
            _wallet.OreInventoryChanged -= HandleOreInventoryChanged;
        }

        if (_hub != null)
        {
            _hub.OverlayChanged -= HandleOverlayChanged;
        }

        _view = null;
        _pickaxe = null;
        _wallet = null;
        _upgrades = null;
        _hub = null;
    }

    private bool IsOpen => _view != null && _view.gameObject.activeInHierarchy;

    private void HandleOverlayChanged(HubOverlay overlay)
    {
        if (overlay == HubOverlay.Pickaxe)
        {
            Refresh();
        }
    }

    // 레벨업·진화는 곡괭이 창이 열려 있을 때만 일어나므로 항상 갱신한다.
    private void HandlePickaxeChanged()
    {
        if (IsOpen)
        {
            Refresh();
        }
    }

    private void HandleOreInventoryChanged(string oreId, int count)
    {
        // 곡괭이 창이 닫혀 있으면(런 중 포함) 원석 1개마다 갱신하지 않는다.
        if (IsOpen)
        {
            Refresh();
        }
    }

    private void HandleLevelUpClicked()
    {
        if (_pickaxe != null)
        {
            _pickaxe.TryUpgrade();
        }
    }

    private void Refresh()
    {
        if (_view == null || _pickaxe == null || _wallet == null || _upgrades == null)
        {
            return;
        }

        PickaxeStats stats = _pickaxe.CurrentStats;

        string levelTitle = $"{_pickaxe.StageNumber}단계 곡괭이 · 레벨 {_pickaxe.SubLevel} / {_pickaxe.StageMaxSubLevel}";
        string statsText = $"공격력  {stats.Damage}\n공격 속도  초당 {stats.AttacksPerSecond:0.##}회\n범위  {stats.Range:0.##}";
        _view.SetPickaxe(_pickaxe.CurrentSprite, levelTitle, statsText, $"{FormatTraits()}\n{FormatSkills()}");

        IReadOnlyList<OreCostEntry> cost = _pickaxe.GetUpgradeCost();
        int rowCount = Mathf.Min(cost.Count, _view.CostRowCapacity);
        _view.SetCostRowCount(rowCount);
        for (int i = 0; i < rowCount; i++)
        {
            OreCostEntry entry = cost[i];
            OreDataSO ore = _upgrades.GetOreData(entry.OreId);
            Sprite icon = ore != null ? ore.GemSprite : null;
            string oreName = ore != null ? ore.DisplayName : "미확인 원석";
            int owned = _wallet.GetOreAmount(entry.OreId);
            _view.SetCostRow(i, icon, $"{oreName} · {owned} / {entry.Amount}");
        }

        if (_pickaxe.IsMaxLevel)
        {
            _view.SetAction("최대 레벨", false, false);
        }
        else
        {
            _view.SetAction(_pickaxe.NextActionLabel, _pickaxe.CanUpgrade(), _pickaxe.IsEvolutionReady);
        }
    }

    private string FormatSkills()
    {
        string names = "균열 강타";
        if (_pickaxe.TierIndex >= 1) names += " · 연쇄 번개";
        if (_pickaxe.TierIndex >= 2) names += " · 파편 폭발";
        if (_pickaxe.TierIndex >= 3) names += "\n관통 광선";
        if (_pickaxe.TierIndex >= 4) names += " · 자동 낙석";
        if (_pickaxe.TierIndex >= 5) names += " · 공명 소용돌이";
        return names;
    }

    // 특성: 현재 단계의 티어와 진화 조건을 데이터에서 그대로 파생해 보여 준다(새 수치를 만들지 않는다).
    private string FormatTraits()
    {
        if (_pickaxe.IsMaxLevel)
        {
            return $"특성: {_pickaxe.TierName} · 최종 단계 최대 레벨 달성";
        }

        if (_pickaxe.IsEvolutionReady)
        {
            int nextTier = Mathf.Min(PickaxeDataSO.TierCount - 1, _pickaxe.TierIndex + 1);
            string nextTierName = _pickaxe.Data.GetTierName(nextTier);
            return $"특성: {_pickaxe.TierName} · 진화 대기 — 진화하면 {_pickaxe.StageNumber + 1}단계 곡괭이 ({nextTierName})";
        }

        int remaining = _pickaxe.StageMaxSubLevel - _pickaxe.SubLevel;
        return $"특성: {_pickaxe.TierName} · 다음 진화까지 {remaining}레벨 남음 (진화 시 {_pickaxe.StageNumber + 1}단계)";
    }
}
