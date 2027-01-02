using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 허브 MVP의 Presenter(MM-17 v3, MM-18 확장). 캐러셀의 현재 인덱스·해금 상태·문구를 포맷하고,
/// View의 스와이프/버튼 입력을 기존 런 시작·해금·강화 흐름으로 연결한다.
/// MM-18: 스킬 노드 상태(미해금/구매가능/마스터)와 연구소 서브 탭 필터·구매 배수 비용을 계산해 View에 넘긴다.
/// 표시 문구는 한글(MM-16)이며 Id 키는 그대로 쓴다.
/// </summary>
public sealed class HubPresenter : IDisposable
{
    private const int MaxSlides = 6;
    private const int LabMaxMultiplier = 0; // 구매 배수 인덱스 2(MAX)를 뜻하는 값

    // 연구소 서브 탭 인덱스(0..4) → 분류. null은 [전체].
    private static readonly FacilityLabCategory?[] LabTabCategories =
    {
        null,
        FacilityLabCategory.Drone,
        FacilityLabCategory.Mining,
        FacilityLabCategory.LuckRare,
        FacilityLabCategory.ZoneTime,
    };

    private HubView _view;
    private GameFlowController _flow;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private UpgradeService _upgrades;
    private int _carouselIndex;
    private int _slideCount;
    private HubOverlay _openOverlay = HubOverlay.None;
    private readonly List<FacilityUpgradeSO> _labItems = new();
    private readonly List<int> _labVisible = new();
    private int _labTabIndex;
    private int _labMultiplierIndex;
    private FacilityLabCategory? _labFilter;
    private bool _isBatchUpgrading;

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
        _labTabIndex = 0;
        _labMultiplierIndex = 0;
        _labFilter = null;

        // 드론도 연구소 카드 목록에 합쳐 보여 준다(드론 단독 탭 없음).
        _labItems.Clear();
        if (_view.DroneFacility != null)
        {
            _labItems.Add(_view.DroneFacility);
        }

        IReadOnlyList<FacilityUpgradeSO> labFacilities = _view.LabFacilities;
        for (int i = 0; i < labFacilities.Count; i++)
        {
            if (labFacilities[i] != null)
            {
                _labItems.Add(labFacilities[i]);
            }
        }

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
        _view.LabTabClicked += HandleLabTabClicked;
        _view.LabMultiplierClicked += HandleLabMultiplierClicked;
        _view.LabCardClicked += HandleLabCardClicked;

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
        _view.LabTabClicked -= HandleLabTabClicked;
        _view.LabMultiplierClicked -= HandleLabMultiplierClicked;
        _view.LabCardClicked -= HandleLabCardClicked;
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
        if (_flow.State != GameFlowState.Hub)
        {
            return;
        }

        _view.SetGold(gold);
        if (_isBatchUpgrading)
        {
            // 배치 강화 중에는 골드 차감 직후 한 번만 불리므로 강화 UI는 뒤이은 UpgradeChanged에서 한 번만 갱신한다.
            return;
        }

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

    private void HandleLabTabClicked(int index)
    {
        if (index < 0 || index >= LabTabCategories.Length || _labTabIndex == index)
        {
            return;
        }

        _labTabIndex = index;
        _labFilter = LabTabCategories[index];
        RefreshLab();
        _view.ResetLabScroll();
    }

    private void HandleLabMultiplierClicked(int index)
    {
        // 0=×1, 1=×10, 2=MAX
        if (index < 0 || index > 2 || _labMultiplierIndex == index)
        {
            return;
        }

        _labMultiplierIndex = index;
        RefreshLab();
    }

    private void HandleLabCardClicked(int cardIndex)
    {
        if (cardIndex < 0 || cardIndex >= _labVisible.Count)
        {
            return;
        }

        FacilityUpgradeSO facility = _labItems[_labVisible[cardIndex]];
        if (facility == null)
        {
            return;
        }

        // 구매 배수(×1/×10/MAX)만큼 한 번에 강화한다. 골드 차감·레벨 증가·저장·UI 갱신은 UpgradeChanged 1회로 끝난다.
        bool upgraded;
        _isBatchUpgrading = true;
        try
        {
            upgraded = _upgrades.TryUpgradeFacilityBatch(facility.Id, GetSelectedLabMaxPurchases());
        }
        finally
        {
            _isBatchUpgrading = false;
        }

        if (upgraded)
        {
            // 강화 중에는 GoldChanged 갱신을 미뤘으므로 숨겨진 광산 버튼의 해금 가능 금액을 여기서 맞춘다.
            RefreshZones();
        }
    }

    // 0=×1 → 1레벨, 1=×10 → 최대 10레벨, 2=MAX → 0(골드가 닿는 한도)
    private int GetSelectedLabMaxPurchases()
    {
        switch (_labMultiplierIndex)
        {
            case 0: return 1;
            case 1: return 10;
            default: return LabMaxMultiplier;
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
        if (node.StatType == MasteryStatType.Bomb)
        {
            return level >= node.MaxLevel ? "해금 완료" : "범위 폭탄 사용";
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
            case MasteryStatType.ValueMultiplier: return "광석 가치";
            case MasteryStatType.Luck: return "행운";
            case MasteryStatType.Bomb: return "폭탄";
            default: return "-";
        }
    }

    // ---- 연구소(드론 통합): 카테고리 필터 + 구매 배수 카드 리스트 ----
    private void RefreshLab()
    {
        _labVisible.Clear();
        for (int i = 0; i < _labItems.Count; i++)
        {
            FacilityUpgradeSO facility = _labItems[i];
            if (facility == null)
            {
                continue;
            }

            if (_labFilter.HasValue && facility.LabCategory != _labFilter.Value)
            {
                continue;
            }

            _labVisible.Add(i);
        }

        _view.SetLabTabsSelected(_labTabIndex, _labMultiplierIndex);
        _view.SetLabCardCount(_labVisible.Count);

        int maxPurchases = GetSelectedLabMaxPurchases();
        for (int card = 0; card < _labVisible.Count; card++)
        {
            FacilityUpgradeSO facility = _labItems[_labVisible[card]];
            int level = _upgrades.GetFacilityLevel(facility.Id);
            bool isMaxed = facility.IsMaxLevel(level);
            int planned = _upgrades.GetAffordableFacilityLevels(facility.Id, maxPurchases);
            int totalCost = _upgrades.GetFacilityUpgradeTotalCost(facility.Id, planned);
            string title = $"{facility.DisplayName}  Lv {level}/{facility.MaxLevel}";
            string statText = FormatFacilityProgress(facility, level);

            string buttonText;
            bool canBuy;
            if (isMaxed)
            {
                buttonText = "최대 레벨";
                canBuy = false;
            }
            else if (planned <= 0)
            {
                // 지금은 못 사도 다음 1레벨 가격은 보여 줘 목표 골드를 알 수 있게 한다.
                buttonText = $"{GetUpgradeVerb(facility, level)}: {_upgrades.GetNextFacilityCost(facility.Id)}G";
                canBuy = false;
            }
            else
            {
                string verb = GetUpgradeVerb(facility, level);
                buttonText = planned == 1 ? $"{verb}: {totalCost}G" : $"{verb} ×{planned}: {totalCost}G";
                canBuy = true;
            }

            _view.SetLabCard(card, facility.Icon, GetLabCategoryColor(facility.LabCategory), title, statText, buttonText, canBuy);
        }
    }

    private static string GetUpgradeVerb(FacilityUpgradeSO facility, int level)
    {
        // 드론 첫 레벨은 고용이라 문구를 맞춘다.
        return facility.EffectType == FacilityEffectType.Drone && level == 0 ? "고용" : "강화";
    }

    // 카드의 "현재 → 다음" 수치. 최대 레벨이면 현재 값만 표시한다.
    private static string FormatFacilityProgress(FacilityUpgradeSO facility, int level)
    {
        bool isMaxed = facility.IsMaxLevel(level);
        int next = isMaxed ? level : level + 1;
        switch (facility.EffectType)
        {
            case FacilityEffectType.Drone:
                if (level <= 0)
                {
                    return $"미고용 → 피해량 {DroneDamage(facility, next)} · 속도 {DroneSpeed(facility, next):0.##} · 채굴 범위 {DroneRadius(facility, next):0.##}";
                }

                if (isMaxed)
                {
                    return $"피해량 {DroneDamage(facility, level)} · 속도 {DroneSpeed(facility, level):0.##} · 채굴 범위 {DroneRadius(facility, level):0.##} (최대)";
                }

                return $"피해량 {DroneDamage(facility, level)} → {DroneDamage(facility, next)} · 속도 {DroneSpeed(facility, level):0.##} → {DroneSpeed(facility, next):0.##} · 채굴 범위 {DroneRadius(facility, level):0.##} → {DroneRadius(facility, next):0.##}";
            case FacilityEffectType.Luck:
            {
                string current = $"희귀 출현율 +{facility.ValuePerLevel * level * 100f:0.#}%";
                return isMaxed ? current + " (최대)" : $"{current} → +{facility.ValuePerLevel * next * 100f:0.#}%";
            }
            case FacilityEffectType.ValueMultiplier:
            {
                string current = $"광석 가치 +{facility.ValuePerLevel * level * 100f:0.#}%";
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
            default:
                return "-";
        }
    }

    private static int DroneDamage(FacilityUpgradeSO facility, int level) =>
        facility.DroneBaseDamage + Mathf.Max(0, level - 1) * facility.DroneDamagePerLevel;

    private static float DroneSpeed(FacilityUpgradeSO facility, int level) =>
        facility.DroneBaseSpeed + Mathf.Max(0, level - 1) * facility.DroneSpeedPerLevel;

    private static float DroneRadius(FacilityUpgradeSO facility, int level) =>
        facility.DroneBaseRadius + Mathf.Max(0, level - 1) * facility.DroneRadiusPerLevel;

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
