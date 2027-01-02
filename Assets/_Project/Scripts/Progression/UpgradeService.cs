using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class UpgradeService
{
    private readonly MineConfigSO _config;
    private readonly SaveData _data;
    private readonly WalletService _wallet;
    private readonly PlayerProgressService _progress;
    private readonly OreMasteryService _mastery;
    private readonly PickaxeService _pickaxe;
    private readonly List<SkillNodeSO> _skillNodes = new();
    private readonly List<FacilityUpgradeSO> _facilities = new();
    private readonly Dictionary<string, SkillNodeSO> _skillsById = new();
    private readonly Dictionary<string, FacilityUpgradeSO> _facilitiesById = new();
    private readonly Dictionary<string, MineZoneSO> _zonesById = new();
    private readonly Dictionary<string, OreDataSO> _oresById = new();
    private readonly int[] _affordableAmounts = new int[OreCostRules.MaxKinds];

    public event Action UpgradeChanged;
    public IReadOnlyList<SkillNodeSO> SkillNodes => _skillNodes;
    public IReadOnlyList<FacilityUpgradeSO> Facilities => _facilities;

    public UpgradeService(MineConfigSO config, SaveData data, WalletService wallet, PlayerProgressService progress,
                          OreMasteryService mastery, PickaxeService pickaxe, SkillNodeSO[] skillNodes,
                          FacilityUpgradeSO[] facilities, MineZoneSO[] zones)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        _mastery = mastery ?? throw new ArgumentNullException(nameof(mastery));
        _pickaxe = pickaxe ?? throw new ArgumentNullException(nameof(pickaxe));

        if (zones != null)
        {
            for (int i = 0; i < zones.Length; i++)
            {
                MineZoneSO zone = zones[i];
                if (zone == null || string.IsNullOrWhiteSpace(zone.ZoneId) || _zonesById.ContainsKey(zone.ZoneId))
                {
                    continue;
                }

                _zonesById.Add(zone.ZoneId, zone);
                RegisterZoneOres(zone.RegularOres);
                RegisterZoneOres(zone.RareEventOres);
            }
        }

        // 배열 순서는 유지하되 같은 ID의 효과가 두 번 합산되지 않게 한다.
        foreach (SkillNodeSO node in skillNodes ?? Array.Empty<SkillNodeSO>())
        {
            if (node != null && !string.IsNullOrWhiteSpace(node.Id) && _skillsById.TryAdd(node.Id, node))
            {
                _skillNodes.Add(node);
            }
        }

        bool hasDroneCountFacility = false;
        foreach (FacilityUpgradeSO facility in facilities ?? Array.Empty<FacilityUpgradeSO>())
        {
            if (facility != null && !string.IsNullOrWhiteSpace(facility.Id) && _facilitiesById.TryAdd(facility.Id, facility))
            {
                _facilities.Add(facility);
                ValidateFacilityCost(facility);
                if (facility.EffectType == FacilityEffectType.DroneCount || facility.EffectType == FacilityEffectType.Drone)
                {
                    hasDroneCountFacility = true;
                }
            }
        }

        if (!hasDroneCountFacility)
        {
            Debug.LogWarning("[Upgrade] 드론 시설이 연결되지 않아 드론이 나오지 않습니다. MineMine → Setup v4 (All-in-One)을 실행하세요.");
        }
    }

    private void RegisterZoneOres(IReadOnlyList<OreDataSO> ores)
    {
        if (ores == null)
        {
            return;
        }

        for (int i = 0; i < ores.Count; i++)
        {
            OreDataSO ore = ores[i];
            if (ore != null && !string.IsNullOrWhiteSpace(ore.Id))
            {
                _oresById[ore.Id] = ore;
            }
        }
    }

    // 모든 강화 비용이 "최대 5종 · 한 광산 원석만" 규칙을 지키는지 시작 시 한 번 검사한다.
    private void ValidateFacilityCost(FacilityUpgradeSO facility)
    {
        IReadOnlyList<OreCostEntry> cost = facility.BaseOreCost;
        if (cost.Count == 0)
        {
            return;
        }

        _zonesById.TryGetValue(facility.OreCostZoneId ?? "", out MineZoneSO zone);
        if (!OreCostRules.IsValid(cost, zone, out string error))
        {
            Debug.LogError($"[Upgrade] 시설 '{facility.Id}' 원석 비용이 규칙을 어깁니다: {error}");
        }
    }

    public string GetOreDisplayName(string oreId)
    {
        if (!string.IsNullOrEmpty(oreId) && _oresById.TryGetValue(oreId, out OreDataSO ore) && ore != null)
        {
            return ore.DisplayName;
        }

        return "미확인 원석";
    }

    public OreDataSO GetOreData(string oreId)
    {
        if (!string.IsNullOrEmpty(oreId) && _oresById.TryGetValue(oreId, out OreDataSO ore))
        {
            return ore;
        }

        return null;
    }

    public int GetSkillLevel(string skillId) => SavedLevels.Get(_data.skillLevels, skillId);

    // 선행 노드가 모두 1레벨 이상인지. 루트 노드(선행 없음)는 항상 true다.
    public bool IsSkillPrerequisiteMet(string skillId)
    {
        if (skillId == null || !_skillsById.TryGetValue(skillId, out SkillNodeSO node))
        {
            return false;
        }

        for (int i = 0; i < node.PrerequisiteIds.Count; i++)
        {
            string id = node.PrerequisiteIds[i];
            if (id == null || !_skillsById.ContainsKey(id) || GetSkillLevel(id) < 1)
            {
                return false;
            }
        }

        return true;
    }

    public bool CanUpgradeSkill(string skillId)
    {
        if (skillId == null || !_skillsById.TryGetValue(skillId, out SkillNodeSO node) ||
            GetSkillLevel(skillId) >= node.MaxLevel || _progress.SkillPoints < node.SkillPointCost)
        {
            return false;
        }

        return IsSkillPrerequisiteMet(skillId);
    }

    public bool TryUpgradeSkill(string skillId)
    {
        if (!CanUpgradeSkill(skillId) || !_progress.TrySpendSkillPoints(_skillsById[skillId].SkillPointCost))
        {
            return false;
        }

        SavedLevels.Add(_data.skillLevels, skillId, 1);
        UpgradeChanged?.Invoke();
        return true;
    }

    public int GetFacilityLevel(string facilityId)
    {
        if (facilityId == null || !_facilitiesById.TryGetValue(facilityId, out FacilityUpgradeSO facility))
        {
            return 0;
        }

        int level = SavedLevels.Get(_data.facilityLevels, facilityId);
        // 옛 저장의 단일 드론 레벨 호환(JsonSaveService 마이그레이션이 우선하지만 방어적으로 한 번 더 본다).
        if (level <= 0 && facility.EffectType == FacilityEffectType.Drone && _data.droneLevel > 0)
        {
            return _data.droneLevel;
        }

        return level;
    }

    // v4: 골드 대신 원석 비용. currentLevel에서 다음 레벨로 올릴 때의 1회 비용(원석 종류당 수량).
    public OreCostEntry[] GetNextFacilityCost(string facilityId)
    {
        if (facilityId == null || !_facilitiesById.TryGetValue(facilityId, out FacilityUpgradeSO facility))
        {
            return Array.Empty<OreCostEntry>();
        }

        int level = GetFacilityLevel(facilityId);
        if (facility.IsMaxLevel(level))
        {
            return Array.Empty<OreCostEntry>();
        }

        return BuildSingleLevelCost(facility, level);
    }

    public bool CanUpgradeFacility(string facilityId)
    {
        if (facilityId == null || !_facilitiesById.TryGetValue(facilityId, out FacilityUpgradeSO facility))
        {
            return false;
        }

        return !facility.IsMaxLevel(GetFacilityLevel(facilityId)) && GetAffordableFacilityLevels(facilityId, 1) >= 1;
    }

    // 구매 배수(×1/×10/MAX)용: 지금 보유 원석으로 실제로 올릴 수 있는 레벨 수.
    // maxPurchases가 0 이하이면 보유 원석이 닿는 한도(MAX)까지 센다.
    public int GetAffordableFacilityLevels(string facilityId, int maxPurchases)
    {
        if (facilityId == null || !_facilitiesById.TryGetValue(facilityId, out FacilityUpgradeSO facility))
        {
            return 0;
        }

        int level = GetFacilityLevel(facilityId);
        int remaining = facility.MaxLevel - level;
        if (remaining <= 0)
        {
            return 0;
        }

        IReadOnlyList<OreCostEntry> baseCost = facility.BaseOreCost;
        int kinds = baseCost.Count;
        if (kinds <= 0 || kinds > OreCostRules.MaxKinds)
        {
            return 0;
        }

        for (int i = 0; i < kinds; i++)
        {
            _affordableAmounts[i] = _wallet.GetOreAmount(baseCost[i].OreId);
        }

        int limit = maxPurchases > 0 ? Mathf.Min(maxPurchases, remaining) : remaining;
        int count = 0;
        float growth = facility.CostGrowth;
        for (int step = 0; step < limit; step++)
        {
            int nextLevel = level + step;
            bool affordable = true;
            for (int i = 0; i < kinds; i++)
            {
                int need = ComputeOreAmount(baseCost[i].Amount, growth, nextLevel);
                if (need > _affordableAmounts[i])
                {
                    affordable = false;
                    break;
                }
            }

            if (!affordable)
            {
                break;
            }

            for (int i = 0; i < kinds; i++)
            {
                _affordableAmounts[i] -= ComputeOreAmount(baseCost[i].Amount, growth, nextLevel);
            }

            count++;
        }

        return count;
    }

    // 다음 levels레벨을 이어서 올릴 때의 총 원석 비용(최대 레벨을 넘는 레벨은 세지 않는다).
    public List<OreCostEntry> GetFacilityUpgradeTotalCost(string facilityId, int levels)
    {
        var totals = new List<OreCostEntry>(OreCostRules.MaxKinds);
        if (facilityId == null || !_facilitiesById.TryGetValue(facilityId, out FacilityUpgradeSO facility) || levels <= 0)
        {
            return totals;
        }

        int level = GetFacilityLevel(facilityId);
        int limit = Math.Min(levels, Math.Max(0, facility.MaxLevel - level));
        IReadOnlyList<OreCostEntry> baseCost = facility.BaseOreCost;
        int kinds = Math.Min(baseCost.Count, OreCostRules.MaxKinds);
        float growth = facility.CostGrowth;
        for (int i = 0; i < kinds; i++)
        {
            OreCostEntry baseEntry = baseCost[i];
            if (baseEntry.Amount <= 0 || string.IsNullOrWhiteSpace(baseEntry.OreId))
            {
                continue;
            }

            long total = 0;
            for (int k = 0; k < limit; k++)
            {
                total += ComputeOreAmount(baseEntry.Amount, growth, level + k);
                if (total >= int.MaxValue)
                {
                    total = int.MaxValue;
                    break;
                }
            }

            if (total > 0)
            {
                totals.Add(new OreCostEntry { OreId = baseEntry.OreId, Amount = (int)total });
            }
        }

        return totals;
    }

    public bool TryUpgradeFacility(string facilityId) => TryUpgradeFacilityBatch(facilityId, 1);

    // 구매 배수(×10/MAX) 일괄 강화: 보유 원석을 한 번에 차감하고 레벨을 올린 뒤 UpgradeChanged를 마지막에 1회만 보낸다.
    // 호출마다 이벤트·저장·UI 갱신이 반복되지 않게 한다(원석 부족·최대 레벨이면 살 수 있는 만큼만 올린다).
    // levels > 0이면 최대 levels레벨, 0 이하이면 원석이 닿는 한도(MAX)까지.
    public bool TryUpgradeFacilityBatch(string facilityId, int levels)
    {
        if (facilityId == null || !_facilitiesById.TryGetValue(facilityId, out FacilityUpgradeSO facility))
        {
            return false;
        }

        int count = GetAffordableFacilityLevels(facilityId, levels);
        if (count <= 0)
        {
            return false;
        }

        List<OreCostEntry> totalCost = GetFacilityUpgradeTotalCost(facilityId, count);
        if (totalCost.Count > 0 && !_wallet.TrySpendOres(totalCost))
        {
            return false;
        }

        SavedLevels.Add(_data.facilityLevels, facilityId, count);
        UpgradeChanged?.Invoke();
        return true;
    }

    public EffectiveStats GetEffectiveStats()
    {
        PickaxeStats pickaxe = _pickaxe.CurrentStats;
        // v4.1 도감 원석 능력치(중첩 합산): 공격력·채굴 범위·치명타 피해·최종 피해 배율·드론 보너스.
        // 소수 보너스는 합친 뒤 한 번만 내림한다. 기본 공격력·공속·범위의 중심은 곡괭이다(v4).
        float damagePercent = GetBonus(MasteryStatType.DamagePercent);
        float rangePercent = GetBonus(MasteryStatType.RangePercent);
        float critDamagePercent = GetBonus(MasteryStatType.CritDamagePercent);
        float finalDamagePercent = GetBonus(MasteryStatType.FinalDamagePercent);
        float droneDamagePercent = GetBonus(MasteryStatType.DroneDamagePercent);
        float droneAttackSpeedPercent = GetBonus(MasteryStatType.DroneAttackSpeedPercent);
        float droneCritPercent = GetBonus(MasteryStatType.DroneCritPercent);
        var stats = new EffectiveStats
        {
            MiningRadius = Mathf.Max(_config.MinMiningRadius,
                pickaxe.Range * (1f + rangePercent) + GetBonus(MasteryStatType.MiningRadius)),
            TickDamage = Mathf.Max(1,
                Mathf.FloorToInt(pickaxe.Damage * (1f + damagePercent) + GetBonus(MasteryStatType.TickDamage))),
            TickInterval = Mathf.Max(_config.MinTickInterval, pickaxe.AttackInterval / (1f + GetBonus(MasteryStatType.AttackSpeed))),
            RunDurationSeconds = _config.RunDurationSeconds,
            ClearBonusXpMultiplier = _config.ClearBonusXpMultiplier * (1f + GetBonus(MasteryStatType.ClearBonusPercent)),
            SpawnCount = _config.DefaultOreCount,
            SpawnAreaWidth = _config.SpawnAreaWidth,
            SpawnAreaHeight = _config.SpawnAreaHeight,
            Luck = GetBonus(MasteryStatType.Luck),
            ValueMultiplier = 1f + GetBonus(MasteryStatType.ValueMultiplier),
            CritChance = GetBonus(MasteryStatType.CritChance),
            CritDamageMultiplier = Mathf.Max(1f, _config.CritDamageMultiplier + critDamagePercent),
            FinalDamageMultiplier = Mathf.Max(1f, 1f + finalDamagePercent),
            BombLevel = GetBombSkillLevel(),
            PickaxeStage = _pickaxe.StageIndex,
            PickaxeSubLevel = _pickaxe.SubLevel,
            PickaxeSprite = _pickaxe.CurrentSprite,

            // 드론 기본값. 실제 수치는 아래 시설 루프에서 각 드론 업그레이드 시설이 채운다.
            DroneCount = 0,
            DroneDamage = Mathf.Max(1, _config.BaseTickDamage),
            DroneSpeed = 1.5f,
            DroneRadius = 0.8f,
            DroneTickInterval = _config.DroneTickInterval / (1f + droneAttackSpeedPercent),
            DroneCritChance = droneCritPercent,
            DroneBonusDropChance = 0f,
            DroneSmartTargeting = false,
            OverclockBonusPerStack = 0f,
            OverclockMaxStacks = _config.OverclockMaxStacks,
            OverclockDurationSeconds = _config.OverclockDurationSeconds
        };

        foreach (FacilityUpgradeSO facility in _facilities)
        {
            int level = GetFacilityLevel(facility.Id);
            switch (facility.EffectType)
            {
                // ---- v4 드론 8종: 기본 스탯은 레벨 0이어도 기준값을 깔고, 성장분만 레벨을 곱한다 ----
                case FacilityEffectType.DroneDamage:
                    stats.DroneDamage = facility.DroneBaseDamage + Mathf.FloorToInt(level * facility.ValuePerLevel);
                    break;
                case FacilityEffectType.DroneAttackSpeed:
                    stats.DroneTickInterval /= 1f + level * facility.ValuePerLevel;
                    break;
                case FacilityEffectType.DroneMoveSpeed:
                    stats.DroneSpeed = facility.DroneBaseSpeed + level * facility.ValuePerLevel;
                    break;
                case FacilityEffectType.DroneCount:
                    stats.DroneCount = level;
                    break;
                case FacilityEffectType.DroneRadius:
                    stats.DroneRadius = facility.DroneBaseRadius + level * facility.ValuePerLevel;
                    break;
                case FacilityEffectType.DroneLuckCrit:
                    stats.DroneCritChance += level * facility.ValuePerLevel;
                    stats.DroneBonusDropChance = level * facility.BonusDropChancePerLevel;
                    break;
                case FacilityEffectType.DroneSmartTarget:
                    stats.DroneSmartTargeting = level >= 1;
                    break;
                case FacilityEffectType.DroneOverclock:
                    stats.OverclockBonusPerStack = level * facility.ValuePerLevel;
                    break;
            }

            if (level <= 0)
            {
                continue;
            }

            switch (facility.EffectType)
            {
                case FacilityEffectType.Drone:
                    // v3 이하 단일 드론 시설 호환: 첫 레벨은 고용이므로 두 번째 레벨부터 성장치를 더한다.
                    stats.DroneCount = 1;
                    stats.DroneDamage = facility.DroneBaseDamage + (level - 1) * facility.DroneDamagePerLevel;
                    stats.DroneSpeed = facility.DroneBaseSpeed + (level - 1) * facility.DroneSpeedPerLevel;
                    stats.DroneRadius = facility.DroneBaseRadius + (level - 1) * facility.DroneRadiusPerLevel;
                    break;
                case FacilityEffectType.Luck:
                    stats.Luck += level * facility.ValuePerLevel;
                    break;
                case FacilityEffectType.ValueMultiplier:
                    stats.ValueMultiplier += level * facility.ValuePerLevel;
                    break;
                case FacilityEffectType.RunDuration:
                    stats.RunDurationSeconds += level * facility.ValuePerLevel;
                    break;
                case FacilityEffectType.SpawnExpansion:
                    stats.SpawnCount += level * facility.SpawnCountPerLevel;
                    stats.SpawnAreaWidth += level * facility.MapWidthPerLevel;
                    break;
            }
        }

        stats.ValueMultiplier = Mathf.Max(1f, stats.ValueMultiplier);
        // v4.1 도감의 드론 공격력 +% 는 시설·기본값을 모두 합친 뒤 한 번에 적용한다.
        stats.DroneDamage = Mathf.Max(0, Mathf.RoundToInt(stats.DroneDamage * (1f + droneDamagePercent)));
        stats.DroneCount = Mathf.Clamp(stats.DroneCount, 0, Mathf.Max(1, _config.MaxDroneCount));
        stats.DroneRadius = Mathf.Max(0.1f, stats.DroneRadius);
        stats.DroneSpeed = Mathf.Max(0f, stats.DroneSpeed);
        stats.DroneTickInterval = Mathf.Max(_config.MinTickInterval, stats.DroneTickInterval);
        stats.DroneCritChance = Mathf.Clamp01(stats.DroneCritChance);
        stats.DroneBonusDropChance = Mathf.Clamp01(stats.DroneBonusDropChance);
        // 업그레이드 합계가 설정 상한(기본 1,500개)을 넘으면 상한에서 잘라 낸다.
        stats.SpawnCount = Mathf.Clamp(stats.SpawnCount, 1, Mathf.Max(1, _config.MaxOreCount));
        return stats;
    }

    private OreCostEntry[] BuildSingleLevelCost(FacilityUpgradeSO facility, int level)
    {
        IReadOnlyList<OreCostEntry> baseCost = facility.BaseOreCost;
        int kinds = Math.Min(baseCost.Count, OreCostRules.MaxKinds);
        if (kinds <= 0)
        {
            return Array.Empty<OreCostEntry>();
        }

        var cost = new List<OreCostEntry>(kinds);
        float growth = facility.CostGrowth;
        for (int i = 0; i < kinds; i++)
        {
            OreCostEntry baseEntry = baseCost[i];
            int amount = ComputeOreAmount(baseEntry.Amount, growth, level);
            if (amount > 0 && !string.IsNullOrWhiteSpace(baseEntry.OreId))
            {
                cost.Add(new OreCostEntry { OreId = baseEntry.OreId, Amount = amount });
            }
        }

        return cost.ToArray();
    }

    private static int ComputeOreAmount(int baseAmount, float growth, int level)
    {
        if (baseAmount <= 0)
        {
            return 0;
        }

        double scaled = baseAmount * Math.Pow(Math.Max(1f, growth), Math.Max(0, level));
        if (double.IsNaN(scaled) || scaled >= int.MaxValue)
        {
            return int.MaxValue;
        }

        return Math.Max(1, (int)Math.Floor(scaled + 0.5));
    }

    private int GetBombSkillLevel()
    {
        // 폭탄 노드의 수치 보너스는 0이므로 습득한 스킬 레벨 자체를 합산한다.
        int level = 0;
        foreach (SkillNodeSO node in _skillNodes)
        {
            if (node.StatType == MasteryStatType.Bomb)
            {
                level += GetSkillLevel(node.Id);
            }
        }

        return level;
    }

    private float GetBonus(MasteryStatType type)
    {
        float bonus = _mastery.GetPassiveBonus(type);
        foreach (SkillNodeSO node in _skillNodes)
        {
            if (node.StatType == type)
            {
                bonus += GetSkillLevel(node.Id) * node.ValuePerLevel;
            }
        }

        return bonus;
    }
}

// 마스터리·스킬·시설이 같은 저장 형식을 사용한다. 구조체를 수정한 뒤 리스트에 다시 써야 한다.
internal static class SavedLevels
{
    internal static int Get(List<LevelEntry> levels, string id)
    {
        for (int i = 0; i < levels.Count; i++)
        {
            if (levels[i].id == id)
            {
                return levels[i].level;
            }
        }

        return 0;
    }

    internal static void Add(List<LevelEntry> levels, string id, int amount)
    {
        for (int i = 0; i < levels.Count; i++)
        {
            LevelEntry entry = levels[i];
            if (entry.id == id)
            {
                entry.level += amount;
                levels[i] = entry;
                return;
            }
        }

        levels.Add(new LevelEntry { id = id, level = amount });
    }
}
