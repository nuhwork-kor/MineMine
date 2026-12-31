using System;

public sealed class HubPresenter : IDisposable
{
    private HubView _view;
    private GameFlowController _flow;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private UpgradeService _upgrades;

    public void Initialize(HubView view, GameFlowController flow, WalletService wallet,
                           PlayerProgressService progress, UpgradeService upgrades)
    {
        Dispose();
        _view = view;
        _flow = flow;
        _wallet = wallet;
        _progress = progress;
        _upgrades = upgrades;

        _flow.StateChanged += HandleStateChanged;
        _flow.ZoneSelectionChanged += RefreshZone;
        _wallet.GoldChanged += HandleGoldChanged;
        _progress.LevelChanged += _view.SetPlayerLevel;
        _progress.SkillPointsChanged += HandleSkillPointsChanged;
        _upgrades.UpgradeChanged += RefreshUpgrades;
        _view.EnterMineClicked += _flow.StartRun;
        _view.ZoneSelectorClicked += HandleZoneClicked;
        _view.TabSelected += _view.SetSelectedTab;
        _view.SkillNodeClicked += HandleSkillClicked;
        _view.DroneUpgradeClicked += HandleDroneClicked;
        _view.LabUpgradeClicked += HandleLabClicked;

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
        _flow.ZoneSelectionChanged -= RefreshZone;
        _wallet.GoldChanged -= HandleGoldChanged;
        _progress.LevelChanged -= _view.SetPlayerLevel;
        _progress.SkillPointsChanged -= HandleSkillPointsChanged;
        _upgrades.UpgradeChanged -= RefreshUpgrades;
        _view.EnterMineClicked -= _flow.StartRun;
        _view.ZoneSelectorClicked -= HandleZoneClicked;
        _view.TabSelected -= _view.SetSelectedTab;
        _view.SkillNodeClicked -= HandleSkillClicked;
        _view.DroneUpgradeClicked -= HandleDroneClicked;
        _view.LabUpgradeClicked -= HandleLabClicked;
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
            RefreshZone();
        }
    }

    private void HandleZoneClicked()
    {
        var zones = _flow.Zones;
        if (zones.Count == 0)
        {
            return;
        }

        // 무료 광산이 없어 초기 선택이 비어 있으면 첫 광산부터 해금을 시도한다.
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
        RefreshUpgrades();
        _view.SetSelectedTab(HubTab.Skills);
        RefreshZone();
    }

    private void RefreshZone()
    {
        if (_flow.Zones.Count == 0)
        {
            _view.SetZone("Zone: -", false);
            return;
        }

        MineZoneSO zone = _flow.SelectedZone ?? _flow.Zones[0];
        bool isUnlocked = _flow.IsZoneUnlocked(zone.ZoneId);
        string text = isUnlocked ? $"Zone: {zone.ZoneName}" : $"Zone: {zone.ZoneName}  ({zone.UnlockCost}G)";
        _view.SetZone(text, _flow.Zones.Count > 1 || !isUnlocked);
    }

    private void RefreshUpgrades()
    {
        RefreshSkills();
        RefreshCrew();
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
            string effect = node.StatType == MasteryStatType.Bomb || node.ValuePerLevel <= 0f
                ? (level >= node.MaxLevel ? "Bomb unlocked" : "Unlocks bomb")
                : $"{node.StatType} +{node.ValuePerLevel}/Lv";
            string text = $"{node.DisplayName}  Lv {level}/{node.MaxLevel}\n{effect}\n({node.SkillPointCost} SP)";
            _view.SetSkillNode(i, text, _upgrades.CanUpgradeSkill(node.Id));
        }
    }

    private void RefreshCrew()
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
        string levelText = level == 0 ? "Locked" : $"Lv {level}/{drone.MaxLevel}";
        string statsText = level == 0 ? "Hire a drone to start auto-mining."
            : $"Drone  Damage {stats.DroneDamage}  Speed {stats.DroneSpeed}  Radius {stats.DroneRadius}";
        string buttonText = cost == 0 ? "MAX" : level == 0 ? $"Hire  {cost}G" : $"Upgrade  {cost}G";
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
            string next = cost == 0 ? "MAX" : $"Next {cost}G";
            string text = $"{facility.DisplayName}  Lv {level}/{facility.MaxLevel}   {next}";
            _view.SetLabFacility(i, text, _upgrades.CanUpgradeFacility(facility.Id));
        }
    }
}
