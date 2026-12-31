using System;
using UnityEngine;

/// <summary>
/// 허브 MVP의 Presenter(MM-17 v3). 캐러셀의 현재 인덱스·해금 상태·문구를 포맷하고,
/// View의 스와이프/버튼 입력을 기존 런 시작·해금·강화 흐름으로 연결한다.
/// 표시 문구는 한글(MM-16)이며 Id 키는 그대로 쓴다.
/// </summary>
public sealed class HubPresenter : IDisposable
{
    private const int MaxSlides = 6;

    private HubView _view;
    private GameFlowController _flow;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private UpgradeService _upgrades;
    private int _carouselIndex;
    private int _slideCount;
    private HubOverlay _openOverlay = HubOverlay.None;

    public void Initialize(HubView view, GameFlowController flow, WalletService wallet,
                           PlayerProgressService progress, UpgradeService upgrades)
    {
        Dispose();
        _view = view;
        _flow = flow;
        _wallet = wallet;
        _progress = progress;
        _upgrades = upgrades;
        _carouselIndex = 0;
        _slideCount = 0;
        _openOverlay = HubOverlay.None;

        _flow.StateChanged += HandleStateChanged;
        _flow.ZoneSelectionChanged += RefreshZones;
        _wallet.GoldChanged += HandleGoldChanged;
        _progress.LevelChanged += HandleLevelChanged;
        _progress.XpChanged += _view.SetXp;
        _progress.SkillPointsChanged += HandleSkillPointsChanged;
        _upgrades.UpgradeChanged += RefreshUpgrades;

        _view.CarouselStepRequested += HandleCarouselStepRequested;
        _view.ZoneActionClicked += HandleZoneActionClicked;
        _view.OverlayRequested += HandleOverlayRequested;
        _view.OverlayCloseRequested += HandleOverlayCloseRequested;
        _view.SkillNodeClicked += HandleSkillClicked;
        _view.DroneUpgradeClicked += HandleDroneClicked;
        _view.LabUpgradeClicked += HandleLabClicked;

        _view.SetVisible(_flow.State == GameFlowState.Hub);
        _view.SetOverlay(HubOverlay.None);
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

        _view.CarouselStepRequested -= HandleCarouselStepRequested;
        _view.ZoneActionClicked -= HandleZoneActionClicked;
        _view.OverlayRequested -= HandleOverlayRequested;
        _view.OverlayCloseRequested -= HandleOverlayCloseRequested;
        _view.SkillNodeClicked -= HandleSkillClicked;
        _view.DroneUpgradeClicked -= HandleDroneClicked;
        _view.LabUpgradeClicked -= HandleLabClicked;
        _view = null;
    }

    private void HandleStateChanged(GameFlowState state)
    {
        _view.SetVisible(state == GameFlowState.Hub);
        if (state != GameFlowState.Hub)
        {
            return;
        }

        // 런에서 돌아오면 오버레이를 닫고 선택된 광산이 가운데 오도록 캐러셀을 맞춘다.
        SetOverlay(HubOverlay.None);
        RefreshAll();
    }

    private void HandleGoldChanged(int gold)
    {
        // 런 중 광석마다 허브 전체를 다시 포맷하지 않고 허브 복귀 때 동기화한다.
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

    private void HandleCarouselStepRequested(int direction)
    {
        if (_slideCount <= 0 || direction == 0)
        {
            return;
        }

        _carouselIndex = ((_carouselIndex + direction) % _slideCount + _slideCount) % _slideCount;
        _view.SetCarouselIndex(_carouselIndex, false);
        HandleCenteredZoneChanged();
    }

    private void HandleCenteredZoneChanged()
    {
        MineZoneSO zone = GetCenteredZone();
        // 해금된 광산으로 넘기면 바로 선택해 배경색·저장 상태를 맞춘다. 잠긴 광산은 선택하지 않는다.
        if (zone != null && _flow.IsZoneUnlocked(zone.ZoneId) && _flow.SelectedZone != zone)
        {
            _flow.TrySelectZone(zone.ZoneId);
        }

        RefreshZones();
    }

    private void HandleZoneActionClicked()
    {
        MineZoneSO zone = GetCenteredZone();
        if (zone == null)
        {
            return;
        }

        if (!_flow.IsZoneUnlocked(zone.ZoneId))
        {
            _flow.TryUnlockZone(zone.ZoneId);
            RefreshZones();
            return;
        }

        if (_flow.SelectedZone != zone)
        {
            _flow.TrySelectZone(zone.ZoneId);
        }

        _flow.StartRun();
    }

    private void HandleOverlayRequested(HubOverlay overlay)
    {
        if (_flow.State != GameFlowState.Hub)
        {
            return;
        }

        SetOverlay(_openOverlay == overlay ? HubOverlay.None : overlay);
    }

    private void HandleOverlayCloseRequested() => SetOverlay(HubOverlay.None);

    private void SetOverlay(HubOverlay overlay)
    {
        _openOverlay = overlay;
        _view.SetOverlay(overlay);
        if (overlay == HubOverlay.Skills || overlay == HubOverlay.Lab)
        {
            RefreshUpgrades();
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
        RefreshUpgrades();
        SyncCarouselFromSelection();
        RefreshZones();
    }

    // 선택된 광산이 가운데 오도록 스냅한다. 허브 진입·세이브 초기화·처음 초기화 때만 불린다.
    private void SyncCarouselFromSelection()
    {
        var zones = _flow.Zones;
        _slideCount = Mathf.Min(zones.Count, MaxSlides);
        _view.SetSlideCount(_slideCount);
        _carouselIndex = 0;
        if (_slideCount <= 0)
        {
            return;
        }

        MineZoneSO selected = _flow.SelectedZone;
        if (selected != null)
        {
            for (int i = 0; i < _slideCount; i++)
            {
                if (zones[i] == selected)
                {
                    _carouselIndex = i;
                    break;
                }
            }
        }

        _view.SetCarouselIndex(_carouselIndex, true);
    }

    private MineZoneSO GetCenteredZone()
    {
        var zones = _flow.Zones;
        if (zones.Count == 0)
        {
            return null;
        }

        _carouselIndex = Mathf.Clamp(_carouselIndex, 0, Mathf.Min(zones.Count, MaxSlides) - 1);
        return zones[_carouselIndex];
    }

    private void RefreshZones()
    {
        var zones = _flow.Zones;
        _slideCount = Mathf.Min(zones.Count, MaxSlides);
        _view.SetSlideCount(_slideCount);
        if (_slideCount == 0)
        {
            _view.SetZoneName("-");
            _view.SetZoneAction("-", false);
            return;
        }

        _carouselIndex = Mathf.Clamp(_carouselIndex, 0, _slideCount - 1);
        for (int i = 0; i < _slideCount; i++)
        {
            MineZoneSO zone = zones[i];
            if (zone == null)
            {
                continue;
            }

            bool isUnlocked = _flow.IsZoneUnlocked(zone.ZoneId);
            Color background = FormatSlideColor(zone.BackgroundColor, isUnlocked);
            Color iconColor = Color.Lerp(background, Color.white, 0.55f);
            _view.SetSlide(i, background, iconColor, zone.PreviewSprite);
        }

        MineZoneSO centered = zones[_carouselIndex];
        if (centered == null)
        {
            _view.SetZoneName("-");
            _view.SetZoneAction("-", false);
            return;
        }

        _view.SetZoneName(centered.ZoneName);
        if (_flow.IsZoneUnlocked(centered.ZoneId))
        {
            _view.SetZoneAction("입장", true);
        }
        else
        {
            _view.SetZoneAction($"해금: {centered.UnlockCost}G", _wallet.Gold >= centered.UnlockCost);
        }
    }

    // 테마 배경색은 어두워서(0x1C212E 등) 슬라이드에 그대로 쓰면 구분이 안 된다.
    // 해금된 광산은 테마 색상을 밝고 선명하게, 잠긴 광산은 회색에 가깝게 낮춰 표시한다.
    private static Color FormatSlideColor(Color theme, bool isUnlocked)
    {
        Color.RGBToHSV(theme, out float hue, out float saturation, out float value);
        float displaySaturation = isUnlocked ? Mathf.Clamp(saturation + 0.28f, 0.25f, 0.85f) : 0.1f;
        float displayValue = isUnlocked ? Mathf.Clamp(value + 0.3f, 0.38f, 1f) : 0.24f;
        return Color.HSVToRGB(hue, displaySaturation, displayValue);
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

    private string FormatFacilityEffect(FacilityUpgradeSO facility)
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
                return $"스폰량 +{facility.SpawnCountPerLevel}/Lv (최대 {_flow.StatsOreCap:N0}개) · 맵 너비 +{facility.MapWidthPerLevel:0.#}/Lv";
            default:
                return "-";
        }
    }
}
