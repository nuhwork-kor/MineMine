using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// 허브 MVP의 Presenter. 런 흐름·지갑·성장·강화·설정 이벤트를 구독해 HubView를 갱신하고,
/// View의 버튼 클릭을 해당 서비스 호출로 연결한다. 표시 문구는 한글(MM-16)이며 Id 키는 그대로 쓴다.
/// </summary>
public sealed class HubPresenter : IDisposable
{
    private const int MaxZoneCards = 6;

    private readonly StringBuilder _detailBuilder = new(160);
    private HubView _view;
    private GameFlowController _flow;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private UpgradeService _upgrades;
    private SettingsService _settings;

    public void Initialize(HubView view, GameFlowController flow, WalletService wallet,
                           PlayerProgressService progress, UpgradeService upgrades, SettingsService settings = null)
    {
        Dispose();
        _view = view;
        _flow = flow;
        _wallet = wallet;
        _progress = progress;
        _upgrades = upgrades;
        _settings = settings;

        _flow.StateChanged += HandleStateChanged;
        _flow.ZoneSelectionChanged += RefreshZones;
        _wallet.GoldChanged += HandleGoldChanged;
        _progress.LevelChanged += HandleLevelChanged;
        _progress.XpChanged += _view.SetXp;
        _progress.SkillPointsChanged += HandleSkillPointsChanged;
        _upgrades.UpgradeChanged += RefreshUpgrades;
        if (_settings != null)
        {
            _settings.SoundEnabledChanged += _view.SetSound;
            _settings.TouchOffsetEnabledChanged += _view.SetTouchOffset;
        }

        _view.EnterMineClicked += _flow.StartRun;
        _view.ZoneSelectorClicked += HandleZoneClicked;
        _view.TabSelected += _view.SetSelectedTab;
        _view.SkillNodeClicked += HandleSkillClicked;
        _view.DroneUpgradeClicked += HandleDroneClicked;
        _view.LabUpgradeClicked += HandleLabClicked;
        _view.ZoneCardClicked += HandleZoneCardClicked;
        _view.SoundToggleClicked += HandleSoundToggleClicked;
        _view.TouchOffsetToggleClicked += HandleTouchOffsetToggleClicked;

        _view.SetVisible(_flow.State == GameFlowState.Hub);
        RefreshAll();
    }

    public void Dispose()
    {
        if (_view is null)
        {
            return;
        }

        _flow.StateChanged -= HandleStateChanged;
        _flow.ZoneSelectionChanged -= RefreshZones;
        _wallet.GoldChanged -= HandleGoldChanged;
        _progress.LevelChanged -= HandleLevelChanged;
        _progress.XpChanged -= _view.SetXp;
        _progress.SkillPointsChanged -= HandleSkillPointsChanged;
        _upgrades.UpgradeChanged -= RefreshUpgrades;
        if (_settings != null)
        {
            _settings.SoundEnabledChanged -= _view.SetSound;
            _settings.TouchOffsetEnabledChanged -= _view.SetTouchOffset;
        }

        _view.EnterMineClicked -= _flow.StartRun;
        _view.ZoneSelectorClicked -= HandleZoneClicked;
        _view.TabSelected -= _view.SetSelectedTab;
        _view.SkillNodeClicked -= HandleSkillClicked;
        _view.DroneUpgradeClicked -= HandleDroneClicked;
        _view.LabUpgradeClicked -= HandleLabClicked;
        _view.ZoneCardClicked -= HandleZoneCardClicked;
        _view.SoundToggleClicked -= HandleSoundToggleClicked;
        _view.TouchOffsetToggleClicked -= HandleTouchOffsetToggleClicked;
        _view = null;
    }

    private void HandleStateChanged(GameFlowState state)
    {
        _view.SetVisible(state == GameFlowState.Hub);
        if (state == GameFlowState.Hub)
        {
            RefreshAll();
        }
    }

    private void HandleGoldChanged(int gold)
    {
        // 런 중 광석마다 숨겨진 노드 전체를 다시 포맷하지 않고 허브 복귀 때 동기화한다.
        if (_flow.State == GameFlowState.Hub)
        {
            _view.SetGold(gold);
            RefreshUpgrades();
            RefreshZones();
        }
    }

    private void HandleLevelChanged(int level)
    {
        _view.SetPlayerLevel(level);
        _view.SetXp(_progress.Xp, _progress.XpToNextLevel);
    }

    private void HandleZoneClicked()
    {
        var zones = _flow.Zones;
        if (zones.Count == 0)
        {
            return;
        }

        // 헤더의 광산 버튼은 기존처럼 다음 광산으로 순환한다. (해금 전이면 해금 시도)
        MineZoneSO selected = _flow.SelectedZone;
        int nextIndex = 0;
        for (int i = 0; i < zones.Count; i++)
        {
            if (zones[i] == selected)
            {
                nextIndex = (i + 1) % zones.Count;
                break;
            }
        }

        string id = zones[nextIndex].ZoneId;
        if (_flow.IsZoneUnlocked(id))
        {
            _flow.TrySelectZone(id);
        }
        else
        {
            _flow.TryUnlockZone(id);
        }
    }

    private void HandleZoneCardClicked(int index)
    {
        var zones = _flow.Zones;
        if (index < 0 || index >= zones.Count || zones[index] == null)
        {
            return;
        }

        MineZoneSO zone = zones[index];
        if (!_flow.IsZoneUnlocked(zone.ZoneId))
        {
            _flow.TryUnlockZone(zone.ZoneId);
            return;
        }

        // 해금된 광산은 먼저 선택하고, 이미 선택된 광산 카드의 [입장]은 런 시작으로 이어진다.
        if (_flow.SelectedZone != zone)
        {
            _flow.TrySelectZone(zone.ZoneId);
            return;
        }

        _flow.StartRun();
    }

    private void HandleSoundToggleClicked()
    {
        if (_settings != null)
        {
            _settings.SetSoundEnabled(!_settings.IsSoundEnabled);
        }
    }

    private void HandleTouchOffsetToggleClicked()
    {
        if (_settings != null)
        {
            _settings.SetTouchOffsetEnabled(!_settings.IsTouchOffsetEnabled);
        }
    }

    private void HandleSkillPointsChanged(int points)
    {
        _view.SetSkillPoints(points);
        RefreshSkills();
    }

    private void HandleSkillClicked(int index)
    {
        if (index >= 0 && index < _view.SkillNodes.Count && _view.SkillNodes[index] != null)
        {
            _upgrades.TryUpgradeSkill(_view.SkillNodes[index].Id);
        }
    }

    private void HandleDroneClicked()
    {
        if (_view.DroneFacility != null)
        {
            _upgrades.TryUpgradeFacility(_view.DroneFacility.Id);
        }
    }

    private void HandleLabClicked(int index)
    {
        if (index >= 0 && index < _view.LabFacilities.Count && _view.LabFacilities[index] != null)
        {
            _upgrades.TryUpgradeFacility(_view.LabFacilities[index].Id);
        }
    }

    private void RefreshAll()
    {
        _view.SetGold(_wallet.Gold);
        _view.SetSkillPoints(_progress.SkillPoints);
        _view.SetPlayerLevel(_progress.Level);
        _view.SetXp(_progress.Xp, _progress.XpToNextLevel);
        if (_settings != null)
        {
            _view.SetSound(_settings.IsSoundEnabled);
            _view.SetTouchOffset(_settings.IsTouchOffsetEnabled);
        }

        RefreshUpgrades();
        _view.SetSelectedTab(HubTab.Skills);
        RefreshZones();
    }

    private void RefreshZones()
    {
        var zones = _flow.Zones;
        if (zones.Count == 0)
        {
            _view.SetZone("광산: -", false);
            _view.SetZoneCardCount(0);
            return;
        }

        MineZoneSO current = _flow.SelectedZone;
        MineZoneSO headerZone = current ?? zones[0];
        bool isHeaderUnlocked = _flow.IsZoneUnlocked(headerZone.ZoneId);
        string headerText = isHeaderUnlocked
            ? $"광산: {headerZone.ZoneName}"
            : $"광산: {headerZone.ZoneName} ({headerZone.UnlockCost}G)";
        _view.SetZone(headerText, zones.Count > 1 || !isHeaderUnlocked);

        int cardCount = Mathf.Min(zones.Count, MaxZoneCards);
        _view.SetZoneCardCount(cardCount);
        for (int i = 0; i < cardCount; i++)
        {
            MineZoneSO zone = zones[i];
            if (zone == null)
            {
                continue;
            }

            bool isUnlocked = _flow.IsZoneUnlocked(zone.ZoneId);
            bool isSelected = zone == current;
            string state;
            string action;
            bool canAct;
            if (!isUnlocked)
            {
                state = $"잠김 · 해금 {zone.UnlockCost}G";
                action = "해금";
                canAct = _wallet.Gold >= zone.UnlockCost;
            }
            else if (isSelected)
            {
                state = "선택됨";
                action = "입장";
                canAct = true;
            }
            else
            {
                state = "해금됨";
                action = "선택";
                canAct = true;
            }

            _view.SetZoneCard(i, zone.BackgroundColor, zone.ZoneName, state, FormatZoneOres(zone), action, canAct);
        }
    }

    private string FormatZoneOres(MineZoneSO zone)
    {
        _detailBuilder.Clear();
        _detailBuilder.Append("일반: ");
        AppendOreNames(zone.RegularOres, " · ");
        if (zone.RareEventOres.Count > 0)
        {
            _detailBuilder.Append("\n희귀: ★ ");
            AppendOreNames(zone.RareEventOres, " · ");
        }

        return _detailBuilder.ToString();
    }

    private void AppendOreNames(IReadOnlyList<OreDataSO> ores, string separator)
    {
        bool isFirst = true;
        for (int i = 0; i < ores.Count; i++)
        {
            OreDataSO ore = ores[i];
            if (ore == null)
            {
                continue;
            }

            if (!isFirst)
            {
                _detailBuilder.Append(separator);
            }

            _detailBuilder.Append(ore.DisplayName);
            isFirst = false;
        }
    }

    private void RefreshUpgrades()
    {
        RefreshSkills();
        RefreshDrone();
        RefreshLab();
    }

    private void RefreshSkills()
    {
        for (int i = 0; i < _view.SkillNodes.Count; i++)
        {
            SkillNodeSO node = _view.SkillNodes[i];
            if (node == null)
            {
                _view.SetSkillNode(i, "-", false);
                continue;
            }

            int level = _upgrades.GetSkillLevel(node.Id);
            string text = $"{node.DisplayName}  Lv {level}/{node.MaxLevel}\n{FormatSkillEffect(node, level)}\n({node.SkillPointCost} 스킬 포인트)";
            _view.SetSkillNode(i, text, _upgrades.CanUpgradeSkill(node.Id));
        }
    }

    private static string FormatSkillEffect(SkillNodeSO node, int level)
    {
        if (node.StatType == MasteryStatType.Bomb || node.ValuePerLevel <= 0f)
        {
            return level >= node.MaxLevel ? "폭탄 해금됨" : "폭탄 해금";
        }

        string statName = GetStatName(node.StatType);
        switch (node.StatType)
        {
            case MasteryStatType.AttackSpeed:
            case MasteryStatType.CritChance:
            case MasteryStatType.ValueMultiplier:
            case MasteryStatType.Luck:
                return $"{statName} +{node.ValuePerLevel * 100f:0.#}%p/Lv";
            default:
                return $"{statName} +{node.ValuePerLevel:0.##}/Lv";
        }
    }

    private static string GetStatName(MasteryStatType statType)
    {
        switch (statType)
        {
            case MasteryStatType.MiningRadius: return "채굴 반경";
            case MasteryStatType.TickDamage: return "틱 피해";
            case MasteryStatType.AttackSpeed: return "공격 속도";
            case MasteryStatType.CritChance: return "치명타 확률";
            case MasteryStatType.MagnetRange: return "자석 범위";
            case MasteryStatType.ValueMultiplier: return "광석 가치";
            case MasteryStatType.Luck: return "행운";
            case MasteryStatType.Bomb: return "폭탄";
            default: return "-";
        }
    }

    private void RefreshDrone()
    {
        FacilityUpgradeSO drone = _view.DroneFacility;
        if (drone == null)
        {
            _view.SetDrone("-", "-", "-", false);
            return;
        }

        int level = _upgrades.GetFacilityLevel(drone.Id);
        int cost = _upgrades.GetNextFacilityCost(drone.Id);
        EffectiveStats stats = _upgrades.GetEffectiveStats();
        string levelText = level == 0 ? $"{drone.DisplayName} · 미고용" : $"{drone.DisplayName}  Lv {level}/{drone.MaxLevel}";
        string statsText = level == 0
            ? "드론을 배치하면 자동으로 광석을 캡니다."
            : $"드론 피해량 {stats.DroneDamage} · 속도 {stats.DroneSpeed:0.##} · 채굴 범위 {stats.DroneRadius:0.##}";
        string buttonText = cost == 0 ? "MAX" : level == 0 ? $"배치  {cost}G" : $"강화  {cost}G";
        _view.SetDrone(levelText, statsText, buttonText, _upgrades.CanUpgradeFacility(drone.Id));
    }

    private void RefreshLab()
    {
        for (int i = 0; i < _view.LabFacilities.Count; i++)
        {
            FacilityUpgradeSO facility = _view.LabFacilities[i];
            if (facility == null)
            {
                _view.SetLabFacility(i, "-", false);
                continue;
            }

            int level = _upgrades.GetFacilityLevel(facility.Id);
            int cost = _upgrades.GetNextFacilityCost(facility.Id);
            string next = cost == 0 ? "MAX" : $"다음 {cost}G";
            string text = $"{facility.DisplayName}  Lv {level}/{facility.MaxLevel}   {next}\n{FormatFacilityEffect(facility)}";
            _view.SetLabFacility(i, text, _upgrades.CanUpgradeFacility(facility.Id));
        }
    }

    private static string FormatFacilityEffect(FacilityUpgradeSO facility)
    {
        switch (facility.EffectType)
        {
            case FacilityEffectType.Luck:
                return $"희귀 출현율 +{facility.ValuePerLevel * 100f:0.#}%p/Lv";
            case FacilityEffectType.ValueMultiplier:
                return $"광석 가치 +{facility.ValuePerLevel * 100f:0.#}%p/Lv";
            case FacilityEffectType.RunDuration:
                return $"런 시간 +{facility.ValuePerLevel:0.#}초/Lv";
            case FacilityEffectType.SpawnExpansion:
                return $"스폰량 +{facility.SpawnCountPerLevel} · 맵 크기 +{facility.MapWidthPerLevel:0.#}/Lv";
            default:
                return "-";
        }
    }
}
