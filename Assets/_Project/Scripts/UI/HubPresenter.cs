using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// v4 허브 Presenter. 캐러셀의 현재 인덱스·해금 상태·문구를 포맷하고,
/// View의 스와이프/버튼 입력을 런 시작·해금·강화 흐름으로 연결한다.
/// v4 연구소: 좌측 드론 8종 · 우측 일반 연구 + 다음 잠긴 광산 해금 카드 · 고정 상세 패널([강화]/[해금] 1회 실행).
/// 확인 팝업·구매 배수(×1/×10/MAX)는 없다. 표시 문구는 한글(MM-16)이며 Id 키는 그대로 쓴다.
/// </summary>
public sealed class HubPresenter : IDisposable
{
    private const int MaxSlides = 6;

    private enum LabSelectionKind { None, Drone, General, Unlock }

    private HubView _view;
    private GameFlowController _flow;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private UpgradeService _upgrades;
    private int _carouselIndex;
    private int _slideCount;
    private HubOverlay _openOverlay = HubOverlay.None;
    private readonly List<FacilityUpgradeSO> _droneFacilities = new();
    private readonly List<FacilityUpgradeSO> _generalFacilities = new();
    private LabSelectionKind _labSelection = LabSelectionKind.None;
    private int _labSelectionIndex;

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
        _labSelection = LabSelectionKind.None;
        _labSelectionIndex = 0;

        // 연구소 카드 목록: 업그레이드 서비스가 든 시설을 드론 8종과 일반 연구로 나눈다.
        _droneFacilities.Clear();
        _generalFacilities.Clear();
        IReadOnlyList<FacilityUpgradeSO> facilities = _upgrades.Facilities;
        for (int i = 0; i < facilities.Count; i++)
        {
            FacilityUpgradeSO facility = facilities[i];
            if (facility == null)
            {
                continue;
            }

            if (facility.IsDroneUpgrade)
            {
                _droneFacilities.Add(facility);
            }
            else
            {
                _generalFacilities.Add(facility);
            }
        }

        _flow.StateChanged += HandleStateChanged;
        _flow.ZoneSelectionChanged += RefreshZones;
        _wallet.OreInventoryChanged += HandleOreInventoryChanged;
        _progress.LevelChanged += HandleLevelChanged;
        _progress.XpChanged += _view.SetXp;
        _progress.SkillPointsChanged += HandleSkillPointsChanged;
        _upgrades.UpgradeChanged += RefreshUpgrades;

        _view.CarouselStepRequested += HandleCarouselStepRequested;
        _view.ZoneActionClicked += HandleZoneActionClicked;
        _view.OverlayRequested += HandleOverlayRequested;
        _view.OverlayCloseRequested += HandleOverlayCloseRequested;
        _view.SkillNodeClicked += HandleSkillClicked;
        _view.DroneCardClicked += HandleDroneCardClicked;
        _view.GeneralCardClicked += HandleGeneralCardClicked;
        _view.UnlockCardClicked += HandleUnlockCardClicked;
        _view.LabDetailActionClicked += HandleLabDetailActionClicked;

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
        _wallet.OreInventoryChanged -= HandleOreInventoryChanged;
        _progress.LevelChanged -= HandleLevelChanged;
        _progress.XpChanged -= _view.SetXp;
        _progress.SkillPointsChanged -= HandleSkillPointsChanged;
        _upgrades.UpgradeChanged -= RefreshUpgrades;

        _view.CarouselStepRequested -= HandleCarouselStepRequested;
        _view.ZoneActionClicked -= HandleZoneActionClicked;
        _view.OverlayRequested -= HandleOverlayRequested;
        _view.OverlayCloseRequested -= HandleOverlayCloseRequested;
        _view.SkillNodeClicked -= HandleSkillClicked;
        _view.DroneCardClicked -= HandleDroneCardClicked;
        _view.GeneralCardClicked -= HandleGeneralCardClicked;
        _view.UnlockCardClicked -= HandleUnlockCardClicked;
        _view.LabDetailActionClicked -= HandleLabDetailActionClicked;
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

    private void HandleOreInventoryChanged(string oreId, int count)
    {
        // 런 중 원석마다 허브 전체를 다시 포맷하지 않고 허브 복귀 때 동기화한다.
        if (_flow.State != GameFlowState.Hub)
        {
            return;
        }

        _view.SetOreTotal(_wallet.GetTotalOreAmount());
        RefreshUpgrades();
        RefreshZones();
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

        int targetIndex = ((_carouselIndex + direction) % _slideCount + _slideCount) % _slideCount;
        // 미해금 광산으로는 넘어가지 않는다(▶/◀ 버튼과 스와이프 둘 다 같은 규칙).
        if (!IsSlideUnlocked(targetIndex))
        {
            RefreshZones();
            return;
        }

        _carouselIndex = targetIndex;
        _view.SetCarouselIndex(_carouselIndex, false);
        HandleCenteredZoneChanged();
    }

    private bool IsSlideUnlocked(int index)
    {
        var zones = _flow.Zones;
        int count = Mathf.Min(zones.Count, MaxSlides);
        if (count <= 0)
        {
            return false;
        }

        index = ((index % count) + count) % count;
        MineZoneSO zone = zones[index];
        return zone != null && _flow.IsZoneUnlocked(zone.ZoneId);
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
            // v4: 확인 팝업 없이 다음 잠긴 광산 1개만 원석으로 즉시 해금한다.
            if (_flow.TryUnlockZone(zone.ZoneId))
            {
                RefreshZones();
                TryPlayPendingZoneReveal();
            }
            else
            {
                RefreshZones();
            }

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
        HubOverlay previous = _openOverlay;
        _openOverlay = overlay;
        _view.SetOverlay(overlay);
        if (overlay == HubOverlay.Skills || overlay == HubOverlay.Lab || overlay == HubOverlay.Pickaxe)
        {
            RefreshUpgrades();
        }

        if (overlay == HubOverlay.Lab)
        {
            EnsureLabSelection();
            RefreshLab();
        }

        // v4: 연구소에서 해금한 광산이 있으면 연구소를 닫는 순간 캐러셀을 그 광산으로 스르륵 이동시키고 연출한다.
        if (previous == HubOverlay.Lab && overlay != HubOverlay.Lab)
        {
            TryPlayPendingZoneReveal();
        }
    }

    // 해금 대기 플래그(ZoneUnlockedPendingReveal)를 소비해 캐러셀 이동 + 해금 연출을 재생한다.
    private void TryPlayPendingZoneReveal()
    {
        string pendingId = _flow.ConsumePendingRevealZoneId();
        if (string.IsNullOrEmpty(pendingId))
        {
            return;
        }

        var zones = _flow.Zones;
        int slideLimit = Mathf.Min(zones.Count, MaxSlides);
        for (int i = 0; i < slideLimit; i++)
        {
            MineZoneSO zone = zones[i];
            if (zone != null && zone.ZoneId == pendingId)
            {
                _carouselIndex = i;
                _view.SetCarouselIndex(i, false);
                _view.PlayZoneUnlockReveal(i);
                HandleCenteredZoneChanged();
                return;
            }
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

    private void RefreshAll()
    {
        _view.SetOreTotal(_wallet.GetTotalOreAmount());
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
        MineZoneSO centered = GetCenteredZone();
        _view.SetZoneBackground(centered != null ? centered.EntranceSprite : null,
            centered != null ? centered.BackgroundColor : Color.white);
        if (_slideCount == 0)
        {
            _view.SetZoneName("-");
            _view.SetZoneAction("-", false);
            return;
        }

        // 현재 광산 양옆 슬라이드의 해금 여부를 알려 스와이프 저항·화살표 비활성에 쓴다.
        _view.SetCarouselStepAvailability(IsSlideUnlocked(_carouselIndex - 1), IsSlideUnlocked(_carouselIndex + 1));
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
            _view.SetSlide(i, background, zone.FloorSprite, zone.EntranceSprite, !isUnlocked, iconColor);
        }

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
        else if (_flow.GetNextLockedZone() == centered)
        {
            IReadOnlyList<OreCostEntry> cost = centered.UnlockOreCost;
            bool canUnlock = cost.Count > 0 && _wallet.CanAfford(cost);
            _view.SetZoneAction(canUnlock ? "해금" : "원석 부족", canUnlock);
        }
        else
        {
            // 순차 해금: 바로 다음 잠긴 광산이 아니면 연구소에서 앞 광산부터 해금해야 열린다.
            _view.SetZoneAction("잠김", false);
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
        RefreshLab();
    }

    private void RefreshSkills()
    {
        for (int i = 0; i < _view.SkillNodes.Count; i++)
        {
            SkillNodeSO node = _view.SkillNodes[i];
            if (node == null)
            {
                _view.SetSkillNode(i, "-", SkillNodeVisual.Locked, false);
                continue;
            }

            int level = _upgrades.GetSkillLevel(node.Id);
            bool isLearned = level >= 1;
            bool isMaxed = level >= node.MaxLevel;
            bool canUpgrade = _upgrades.CanUpgradeSkill(node.Id);
            SkillNodeVisual visual;
            if (isMaxed)
            {
                visual = SkillNodeVisual.Maxed;
            }
            else if (!_upgrades.IsSkillPrerequisiteMet(node.Id))
            {
                visual = SkillNodeVisual.Locked;
            }
            else if (canUpgrade)
            {
                visual = SkillNodeVisual.Available;
            }
            else
            {
                visual = SkillNodeVisual.Unlocked;
            }

            string text = $"{node.DisplayName}  Lv {level}/{node.MaxLevel}\n{FormatSkillEffect(node, level)}\n({node.SkillPointCost} 스킬 포인트)";
            _view.SetSkillNode(i, text, visual, isLearned);
        }
    }

    private static string FormatSkillEffect(SkillNodeSO node, int level)
    {
        // 폭탄 노드는 이름이 이미 "폭탄 해금"이라 효과 줄에 같은 말을 다시 쓰지 않는다.
        // v4 대지 분쇄(earthbreaker)도 Bomb 계열 강력 스킬로 폭발 피해·범위를 올린다.
        if (node.StatType == MasteryStatType.Bomb)
        {
            if (node.Id == "bomb_node")
            {
                return level >= node.MaxLevel ? "해금 완료" : "범위 폭탄 사용";
            }

            return level >= node.MaxLevel ? "폭발 강화 완료" : "폭발 피해·범위 강화";
        }

        if (node.ValuePerLevel <= 0f)
        {
            return "-";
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
            case MasteryStatType.ValueMultiplier: return "원석 추가 획득";
            case MasteryStatType.Luck: return "행운";
            case MasteryStatType.Bomb: return "폭탄";
            default: return "-";
        }
    }

    // ---- v4 연구소: 드론 8종 · 일반 연구 · 다음 잠긴 광산 해금 카드 · 고정 상세 패널 ----
    private void EnsureLabSelection()
    {
        if (_labSelection == LabSelectionKind.Drone && _labSelectionIndex < _droneFacilities.Count)
        {
            return;
        }

        if (_labSelection == LabSelectionKind.General && _labSelectionIndex < _generalFacilities.Count)
        {
            return;
        }

        if (_labSelection == LabSelectionKind.Unlock && _flow.GetNextLockedZone() != null)
        {
            return;
        }

        _labSelection = LabSelectionKind.None;
        _labSelectionIndex = 0;
        if (_droneFacilities.Count > 0)
        {
            _labSelection = LabSelectionKind.Drone;
            _labSelectionIndex = 0;
        }
        else if (_generalFacilities.Count > 0)
        {
            _labSelection = LabSelectionKind.General;
            _labSelectionIndex = 0;
        }
        else if (_flow.GetNextLockedZone() != null)
        {
            _labSelection = LabSelectionKind.Unlock;
        }
    }

    private void HandleDroneCardClicked(int index)
    {
        if (index < 0 || index >= _droneFacilities.Count)
        {
            return;
        }

        _labSelection = LabSelectionKind.Drone;
        _labSelectionIndex = index;
        RefreshLab();
    }

    private void HandleGeneralCardClicked(int index)
    {
        if (index < 0 || index >= _generalFacilities.Count)
        {
            return;
        }

        _labSelection = LabSelectionKind.General;
        _labSelectionIndex = index;
        RefreshLab();
    }

    private void HandleUnlockCardClicked()
    {
        if (_flow.GetNextLockedZone() == null)
        {
            return;
        }

        _labSelection = LabSelectionKind.Unlock;
        _labSelectionIndex = 0;
        RefreshLab();
    }

    // 상세 패널의 [강화]/[해금] 버튼: 확인 팝업·배수 없이 한 번에 1레벨 강화 또는 다음 광산 해금을 실행한다.
    private void HandleLabDetailActionClicked()
    {
        switch (_labSelection)
        {
            case LabSelectionKind.Drone:
                HandleFacilityAction(_droneFacilities, _labSelectionIndex);
                break;
            case LabSelectionKind.General:
                HandleFacilityAction(_generalFacilities, _labSelectionIndex);
                break;
            case LabSelectionKind.Unlock:
                HandleUnlockAction();
                break;
        }
    }

    private void HandleFacilityAction(List<FacilityUpgradeSO> list, int index)
    {
        if (index < 0 || index >= list.Count)
        {
            return;
        }

        FacilityUpgradeSO facility = list[index];
        if (facility == null)
        {
            return;
        }

        // 성공 시 UpgradeChanged·OreInventoryChanged가 RefreshLab을 다시 부른다.
        _upgrades.TryUpgradeFacility(facility.Id);
        RefreshZones();
    }

    private void HandleUnlockAction()
    {
        MineZoneSO next = _flow.GetNextLockedZone();
        if (next == null)
        {
            return;
        }

        // 확인 팝업 없이 한 번에 해금. 닫을 때까지 대기 플래그가 남아 캐러셀 연출로 이어진다.
        if (_flow.TryUnlockZone(next.ZoneId))
        {
            RefreshZones();
            EnsureLabSelection();
            RefreshLab();
        }
    }

    private void RefreshLab()
    {
        // 좌측: 드론 8종 카드
        int droneCount = Mathf.Min(_droneFacilities.Count, _view.DroneCardCapacity);
        _view.SetDroneCardCount(droneCount);
        for (int i = 0; i < droneCount; i++)
        {
            FacilityUpgradeSO facility = _droneFacilities[i];
            int level = _upgrades.GetFacilityLevel(facility.Id);
            string title = $"{facility.DisplayName}  Lv {level}/{facility.MaxLevel}";
            string stat = FormatFacilityProgress(facility, level);
            bool selected = _labSelection == LabSelectionKind.Drone && _labSelectionIndex == i;
            _view.SetDroneCard(i, facility.Icon, GetLabCategoryColor(facility.LabCategory), title, stat, selected);
        }

        // 우측: 일반 연구(시간·스폰·행운 등)
        int generalCount = Mathf.Min(_generalFacilities.Count, _view.GeneralCardCapacity);
        _view.SetGeneralCardCount(generalCount);
        for (int i = 0; i < generalCount; i++)
        {
            FacilityUpgradeSO facility = _generalFacilities[i];
            int level = _upgrades.GetFacilityLevel(facility.Id);
            string title = $"{facility.DisplayName}  Lv {level}/{facility.MaxLevel}";
            string stat = FormatFacilityProgress(facility, level);
            bool selected = _labSelection == LabSelectionKind.General && _labSelectionIndex == i;
            _view.SetGeneralCard(i, facility.Icon, GetLabCategoryColor(facility.LabCategory), title, stat, selected);
        }

        // 우측 맨 아래: 다음 잠긴 광산 1개 해금 카드
        MineZoneSO nextLocked = _flow.GetNextLockedZone();
        bool showUnlock = nextLocked != null;
        if (showUnlock)
        {
            IReadOnlyList<OreCostEntry> unlockCost = nextLocked.UnlockOreCost;
            bool canUnlock = unlockCost.Count > 0 && _wallet.CanAfford(unlockCost);
            string title = $"다음 광산 해금 · {nextLocked.ZoneName}";
            string stat = $"{(canUnlock ? "해금 가능" : "원석 부족")} · {FormatCostShort(unlockCost)}";
            bool selected = _labSelection == LabSelectionKind.Unlock;
            _view.SetUnlockCard(true, nextLocked.EntranceSprite, GetLabCategoryColor(FacilityLabCategory.ZoneTime),
                title, stat, selected);
        }
        else
        {
            _view.SetUnlockCard(false, null, GetLabCategoryColor(FacilityLabCategory.ZoneTime), "", "", false);
            if (_labSelection == LabSelectionKind.Unlock)
            {
                EnsureLabSelection();
            }
        }

        RefreshLabDetail(nextLocked);
    }

    // 고정 상세 패널: 선택한 카드의 필요 원석(최대 5줄) + 효과 변화 + [강화]/[해금].
    private void RefreshLabDetail(MineZoneSO nextLocked)
    {
        if (_labSelection == LabSelectionKind.Drone)
        {
            BindFacilityDetail(_droneFacilities, _labSelectionIndex);
            return;
        }

        if (_labSelection == LabSelectionKind.General)
        {
            BindFacilityDetail(_generalFacilities, _labSelectionIndex);
            return;
        }

        if (_labSelection == LabSelectionKind.Unlock && nextLocked != null)
        {
            _view.SetLabDetail($"다음 광산 해금 · {nextLocked.ZoneName}",
                $"잠김 → 해금\n{FormatZoneOreSummary(nextLocked)}");
            IReadOnlyList<OreCostEntry> cost = nextLocked.UnlockOreCost;
            BindLabCostRows(cost);
            bool canUnlock = cost.Count > 0 && _wallet.CanAfford(cost);
            _view.SetLabDetailAction("해금", canUnlock);
            return;
        }

        _view.SetLabDetail("상세", "카드를 선택하세요.");
        _view.SetLabDetailCostCount(0);
        _view.SetLabDetailAction("강화", false);
    }

    private void BindFacilityDetail(List<FacilityUpgradeSO> list, int index)
    {
        if (index < 0 || index >= list.Count)
        {
            _view.SetLabDetail("상세", "카드를 선택하세요.");
            _view.SetLabDetailCostCount(0);
            _view.SetLabDetailAction("강화", false);
            return;
        }

        FacilityUpgradeSO facility = list[index];
        int level = _upgrades.GetFacilityLevel(facility.Id);
        bool isMaxed = facility.IsMaxLevel(level);
        _view.SetLabDetail($"{facility.DisplayName}  Lv {level}/{facility.MaxLevel}",
            FormatFacilityProgress(facility, level));

        OreCostEntry[] nextCost = isMaxed ? Array.Empty<OreCostEntry>() : _upgrades.GetNextFacilityCost(facility.Id);
        BindLabCostRows(nextCost);

        if (isMaxed)
        {
            _view.SetLabDetailAction("최대 레벨", false);
        }
        else
        {
            _view.SetLabDetailAction("강화", _upgrades.CanUpgradeFacility(facility.Id));
        }
    }

    private void BindLabCostRows(IReadOnlyList<OreCostEntry> cost)
    {
        int rows = cost != null ? Mathf.Min(cost.Count, _view.LabCostRowCapacity) : 0;
        _view.SetLabDetailCostCount(rows);
        for (int i = 0; i < rows; i++)
        {
            OreCostEntry entry = cost[i];
            OreDataSO ore = _upgrades.GetOreData(entry.OreId);
            Sprite icon = ore != null ? ore.GemSprite : null;
            string oreName = ore != null ? ore.DisplayName : entry.OreId;
            int owned = _wallet.GetOreAmount(entry.OreId);
            _view.SetLabDetailCost(i, icon, $"{oreName} · {owned} / {entry.Amount}");
        }
    }

    private static string FormatZoneOreSummary(MineZoneSO zone)
    {
        IReadOnlyList<OreDataSO> ores = zone.RegularOres;
        var builder = new StringBuilder("일반 원석: ");
        int appended = 0;
        for (int i = 0; i < ores.Count && appended < OreCostRules.MaxKinds; i++)
        {
            OreDataSO ore = ores[i];
            if (ore == null)
            {
                continue;
            }

            if (appended > 0)
            {
                builder.Append(" · ");
            }

            builder.Append(ore.DisplayName);
            appended++;
        }

        if (appended == 0)
        {
            builder.Append("-");
        }

        return builder.ToString();
    }

    private string FormatCostShort(IReadOnlyList<OreCostEntry> cost)
    {
        if (cost == null || cost.Count == 0)
        {
            return "-";
        }

        var builder = new StringBuilder();
        for (int i = 0; i < cost.Count; i++)
        {
            if (cost[i].Amount <= 0)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(" · ");
            }

            builder.Append(_upgrades.GetOreDisplayName(cost[i].OreId));
            builder.Append(' ');
            builder.Append(cost[i].Amount);
        }

        return builder.Length > 0 ? builder.ToString() : "-";
    }

    // 카드의 "현재 → 다음" 수치. 최대 레벨이면 현재 값만 표시한다.
    private static string FormatFacilityProgress(FacilityUpgradeSO facility, int level)
    {
        bool isMaxed = facility.IsMaxLevel(level);
        int next = isMaxed ? level : level + 1;
        switch (facility.EffectType)
        {
            case FacilityEffectType.Luck:
            {
                string current = $"희귀 출현율 +{facility.ValuePerLevel * level * 100f:0.#}%";
                return isMaxed ? current + " (최대)" : $"{current} → +{facility.ValuePerLevel * next * 100f:0.#}%";
            }
            case FacilityEffectType.ValueMultiplier:
            {
                string current = $"원석 추가 획득 +{facility.ValuePerLevel * level * 100f:0.#}%";
                return isMaxed ? current + " (최대)" : $"{current} → +{facility.ValuePerLevel * next * 100f:0.#}%";
            }
            case FacilityEffectType.RunDuration:
            {
                string current = $"런 시간 +{facility.ValuePerLevel * level:0.#}초";
                return isMaxed ? current + " (최대)" : $"{current} → +{facility.ValuePerLevel * next:0.#}초";
            }
            case FacilityEffectType.SpawnExpansion:
            {
                string current = $"스폰량 +{facility.SpawnCountPerLevel * level} · 맵 너비 +{facility.MapWidthPerLevel * level:0.#}";
                if (isMaxed)
                {
                    return current + " (최대)";
                }

                return $"{current} → 스폰량 +{facility.SpawnCountPerLevel * next} · 맵 너비 +{facility.MapWidthPerLevel * next:0.#}";
            }
            // ---- v4 드론 8종 ----
            case FacilityEffectType.DroneDamage:
            {
                int current = facility.DroneBaseDamage + Mathf.FloorToInt(level * facility.ValuePerLevel);
                int nextValue = facility.DroneBaseDamage + Mathf.FloorToInt(next * facility.ValuePerLevel);
                return isMaxed ? $"피해량 {current} (최대)" : $"피해량 {current} → {nextValue}";
            }
            case FacilityEffectType.DroneAttackSpeed:
            {
                string current = $"공격 속도 +{facility.ValuePerLevel * level * 100f:0.#}%";
                return isMaxed ? current + " (최대)" : $"{current} → +{facility.ValuePerLevel * next * 100f:0.#}%";
            }
            case FacilityEffectType.DroneMoveSpeed:
            {
                float current = facility.DroneBaseSpeed + level * facility.ValuePerLevel;
                float nextValue = facility.DroneBaseSpeed + next * facility.ValuePerLevel;
                return isMaxed ? $"이동 속도 {current:0.##} (최대)" : $"이동 속도 {current:0.##} → {nextValue:0.##}";
            }
            case FacilityEffectType.DroneCount:
                return isMaxed ? $"드론 {level}기 (최대)" : $"드론 {level}기 → {next}기";
            case FacilityEffectType.DroneRadius:
            {
                float current = facility.DroneBaseRadius + level * facility.ValuePerLevel;
                float nextValue = facility.DroneBaseRadius + next * facility.ValuePerLevel;
                return isMaxed ? $"타격 범위 {current:0.##} (최대)" : $"타격 범위 {current:0.##} → {nextValue:0.##}";
            }
            case FacilityEffectType.DroneLuckCrit:
            {
                string current = $"치명타 +{facility.ValuePerLevel * level * 100f:0.#}% · 추가 드랍 +{facility.BonusDropChancePerLevel * level * 100f:0.#}%";
                if (isMaxed)
                {
                    return current + " (최대)";
                }

                return $"{current} → 치명타 +{facility.ValuePerLevel * next * 100f:0.#}% · 추가 드랍 +{facility.BonusDropChancePerLevel * next * 100f:0.#}%";
            }
            case FacilityEffectType.DroneSmartTarget:
                return level >= 1 ? "스마트 타겟팅 활성: 체력 낮은·고티어 광석 우선 (최대)" : "미해금 → 가까운 광석 대신 체력 낮은·고티어 광석 우선";
            case FacilityEffectType.DroneOverclock:
            {
                string current = $"연속 파쇄 시 이속·공속 +{facility.ValuePerLevel * level * 100f:0.#}%/스택";
                return isMaxed ? current + " (최대)" : $"{current} → +{facility.ValuePerLevel * next * 100f:0.#}%/스택";
            }
            default:
                return "-";
        }
    }

    // 전용 아이콘이 없는 카드의 아이콘 자리 색(분류별 구분).
    private static Color GetLabCategoryColor(FacilityLabCategory category)
    {
        switch (category)
        {
            case FacilityLabCategory.Drone: return new Color32(86, 190, 255, 255);
            case FacilityLabCategory.Mining: return new Color32(240, 184, 76, 255);
            case FacilityLabCategory.LuckRare: return new Color32(186, 132, 255, 255);
            case FacilityLabCategory.ZoneTime: return new Color32(76, 205, 150, 255);
            default: return new Color32(120, 140, 165, 255);
        }
    }
}
