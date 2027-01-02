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

        int level = _pickaxe.Level;
        PickaxeStats stats = _pickaxe.CurrentStats;

        string levelTitle = $"Lv {level} · {_pickaxe.TierName} {_pickaxe.TierLevel}/{PickaxeService.LevelsPerTier}";
        string statsText = $"공격력  {stats.Damage}\n공속  {stats.AttacksPerSecond:0.##}/s\n범위  {stats.Range:0.##}";
        _view.SetPickaxe(_pickaxe.CurrentSprite, levelTitle, statsText, FormatTraits());

        IReadOnlyList<OreCostEntry> cost = _pickaxe.GetUpgradeCost();
        int rowCount = Mathf.Min(cost.Count, _view.CostRowCapacity);
        _view.SetCostRowCount(rowCount);
        for (int i = 0; i < rowCount; i++)
        {
            OreCostEntry entry = cost[i];
            OreDataSO ore = _upgrades.GetOreData(entry.OreId);
            Sprite icon = ore != null ? ore.GemSprite : null;
            string oreName = ore != null ? ore.DisplayName : entry.OreId;
            int owned = _wallet.GetOreAmount(entry.OreId);
            _view.SetCostRow(i, icon, $"{oreName} · {owned} / {entry.Amount}");
        }

        if (_pickaxe.IsMaxLevel)
        {
            _view.SetAction("MAX", false, false);
        }
        else
        {
            _view.SetAction(_pickaxe.NextActionLabel, _pickaxe.CanUpgrade(), _pickaxe.IsEvolutionReady);
        }
    }

    // 특성: 현재 티어와 다음 진화 조건을 데이터에서 그대로 파생해 보여 준다(새 수치를 만들지 않는다).
    private string FormatTraits()
    {
        if (_pickaxe.IsMaxLevel)
        {
            return $"특성: {_pickaxe.TierName} · 최대 레벨 달성";
        }

        if (_pickaxe.IsEvolutionReady)
        {
            int nextTier = Mathf.Min(PickaxeDataSO.TierCount - 1, _pickaxe.TierIndex + 1);
            return $"특성: {_pickaxe.TierName} · 진화 대기 — 진화하면 '{_pickaxe.Data.GetTierName(nextTier)}' 티어";
        }

        int evolutionLevel = (_pickaxe.TierIndex + 1) * PickaxeService.LevelsPerTier;
        int remaining = evolutionLevel - _pickaxe.Level;
        return $"특성: {_pickaxe.TierName} · 다음 진화까지 Lv {evolutionLevel} ({remaining}레벨 남음)";
    }
}
