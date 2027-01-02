using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>곡괭이 한 서브레벨의 채굴 수치. 공속은 초당 타격 수(APS)다.</summary>
public readonly struct PickaxeStats
{
    public readonly int Damage;
    public readonly float AttacksPerSecond;
    public readonly float AttackInterval;
    public readonly float Range;

    public PickaxeStats(int damage, float attacksPerSecond, float range)
    {
        Damage = Mathf.Max(1, damage);
        AttacksPerSecond = Mathf.Max(0.1f, attacksPerSecond);
        AttackInterval = 1f / AttacksPerSecond;
        Range = Mathf.Max(0.1f, range);
    }
}

/// <summary>
/// 곡괭이 30단계 성장(v4.1). 한 단계(StageIndex 0~29) 안에서 서브레벨(1..MaxSubLevel)을 올리고,
/// 최대 서브레벨에 도달하면 [진화!]로 다음 단계 곡괭이(StageIndex + 1, SubLevel = 1)가 된다.
/// 단계별 최대 서브레벨은 3 → 10으로 오르고, 외형 스프라이트는 진화할 때만 바뀐다.
/// 모든 강화 비용은 그 단계가 속한 티어 광산의 일반 원석 5종 안에서만 만든다.
/// </summary>
public sealed class PickaxeService
{
    public const int StageCount = PickaxeDataSO.StageCount;
    public const int StagesPerTier = PickaxeDataSO.StagesPerTier;
    public const int MaxSubLevelCap = PickaxeDataSO.MaxSubLevelCap;

    private readonly PickaxeDataSO _data;
    private readonly WalletService _wallet;
    private readonly SaveData _save;
    private readonly Dictionary<string, MineZoneSO> _zonesById = new();
    private readonly MineZoneSO[] _tierZones = new MineZoneSO[PickaxeDataSO.TierCount];
    // [stage * MaxUpgradeStepsPerStage + step] → 그 행동(서브레벨 레벨업 또는 진화)의 원석 비용.
    private readonly OreCostEntry[][] _actionCosts = new OreCostEntry[StageCount * PickaxeDataSO.MaxUpgradeStepsPerStage][];
    private readonly bool[] _costIsValid = new bool[StageCount * PickaxeDataSO.MaxUpgradeStepsPerStage];

    public event Action PickaxeChanged;

    public PickaxeDataSO Data => _data;

    // 0~29. 표시는 StageNumber(1~30).
    public int StageIndex => Mathf.Clamp(_save.pickaxeStage, 0, StageCount - 1);
    public int StageNumber => StageIndex + 1;
    public int StageMaxSubLevel => _data.GetMaxSubLevel(StageIndex);
    public int SubLevel => Mathf.Clamp(_save.pickaxeSubLevel < 1 ? 1 : _save.pickaxeSubLevel, 1, StageMaxSubLevel);

    public bool IsMaxSubLevel => SubLevel >= StageMaxSubLevel;
    public bool IsMaxStage => StageIndex >= StageCount - 1;
    public bool IsMaxLevel => IsMaxStage && IsMaxSubLevel;
    // 서브레벨이 최대이고 아직 최종 단계가 아니면 버튼이 [진화!]로 바뀐다.
    public bool IsEvolutionReady => IsMaxSubLevel && !IsMaxStage;

    // 다음 강화 버튼 라벨. 서브레벨 최대 = 진화 직전이면 "진화!", 최종 단계 최대면 "최대 레벨".
    public string NextActionLabel => IsMaxLevel ? "최대 레벨" : (IsEvolutionReady ? "진화!" : "레벨업");

    public int TierIndex => StageIndex / StagesPerTier;
    public string TierName => _data.GetTierName(TierIndex);
    public MineZoneSO TierZone => _tierZones[Mathf.Clamp(TierIndex, 0, _tierZones.Length - 1)];

    public PickaxeStats CurrentStats => GetStats(StageIndex, SubLevel);
    // 외형은 단계마다 1장 — 서브레벨 레벨업에서는 그대로다.
    public Sprite CurrentSprite => _data.GetStageSprite(StageIndex);

    public PickaxeService(PickaxeDataSO data, MineZoneSO[] zones, WalletService wallet, SaveData save)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        _save = save ?? throw new ArgumentNullException(nameof(save));

        _save.pickaxeStage = Mathf.Clamp(_save.pickaxeStage, 0, StageCount - 1);
        int maxSub = _data.GetMaxSubLevel(_save.pickaxeStage);
        _save.pickaxeSubLevel = Mathf.Clamp(_save.pickaxeSubLevel < 1 ? 1 : _save.pickaxeSubLevel, 1, maxSub);

        if (zones != null)
        {
            for (int i = 0; i < zones.Length; i++)
            {
                MineZoneSO zone = zones[i];
                if (zone != null && !string.IsNullOrWhiteSpace(zone.ZoneId))
                {
                    _zonesById[zone.ZoneId] = zone;
                }
            }
        }

        for (int tier = 0; tier < PickaxeDataSO.TierCount; tier++)
        {
            string zoneId = _data.GetTierZoneId(tier);
            _tierZones[tier] = !string.IsNullOrEmpty(zoneId) && _zonesById.TryGetValue(zoneId, out MineZoneSO zone)
                ? zone
                : null;
        }

        BuildUpgradeCosts();
    }

    public PickaxeStats GetStats(int stageIndex, int subLevel)
    {
        int stage = Mathf.Clamp(stageIndex, 0, StageCount - 1);
        int sub = Mathf.Clamp(subLevel, 1, _data.GetMaxSubLevel(stage));
        return new PickaxeStats(_data.GetDamage(stage, sub), _data.GetAttacksPerSecond(stage, sub),
            _data.GetRange(stage, sub));
    }

    public Sprite GetStageSprite(int stageIndex)
    {
        return _data.GetStageSprite(Mathf.Clamp(stageIndex, 0, StageCount - 1));
    }

    public IReadOnlyList<OreCostEntry> GetUpgradeCost()
    {
        return GetUpgradeCost(StageIndex, SubLevel);
    }

    // stage의 subLevel에서 다음 행동(서브레벨 레벨업 또는 진화)을 할 때의 비용. 최종 최대 레벨이면 빈 목록.
    public IReadOnlyList<OreCostEntry> GetUpgradeCost(int stageIndex, int subLevel)
    {
        int stage = Mathf.Clamp(stageIndex, 0, StageCount - 1);
        int maxSub = _data.GetMaxSubLevel(stage);
        int sub = Mathf.Clamp(subLevel, 1, maxSub);
        if (stage >= StageCount - 1 && sub >= maxSub)
        {
            return Array.Empty<OreCostEntry>();
        }

        int step = sub - 1;
        OreCostEntry[] cost = _actionCosts[stage * PickaxeDataSO.MaxUpgradeStepsPerStage + step];
        return cost ?? Array.Empty<OreCostEntry>();
    }

    public bool HasValidUpgradeCost(int stageIndex, int subLevel)
    {
        int stage = Mathf.Clamp(stageIndex, 0, StageCount - 1);
        int maxSub = _data.GetMaxSubLevel(stage);
        int sub = Mathf.Clamp(subLevel, 1, maxSub);
        if (stage >= StageCount - 1 && sub >= maxSub)
        {
            return false;
        }

        return _costIsValid[stage * PickaxeDataSO.MaxUpgradeStepsPerStage + (sub - 1)];
    }

    public bool CanUpgrade()
    {
        int stage = StageIndex;
        int sub = SubLevel;
        if (stage >= StageCount - 1 && sub >= _data.GetMaxSubLevel(stage))
        {
            return false;
        }

        if (!HasValidUpgradeCost(stage, sub))
        {
            return false;
        }

        return _wallet.CanAfford(_actionCosts[stage * PickaxeDataSO.MaxUpgradeStepsPerStage + (sub - 1)]);
    }

    public bool TryUpgrade()
    {
        int stage = StageIndex;
        int maxSub = _data.GetMaxSubLevel(stage);
        int sub = SubLevel;
        if (stage >= StageCount - 1 && sub >= maxSub)
        {
            return false;
        }

        int slot = stage * PickaxeDataSO.MaxUpgradeStepsPerStage + (sub - 1);
        if (!_costIsValid[slot] || !_wallet.TrySpendOres(_actionCosts[slot]))
        {
            return false;
        }

        if (sub < maxSub)
        {
            _save.pickaxeSubLevel = sub + 1;
        }
        else
        {
            // 진화: 다음 단계 곡괭이의 Lv 1로 넘어가며, 이 순간에만 외형이 바뀐다.
            _save.pickaxeStage = stage + 1;
            _save.pickaxeSubLevel = 1;
        }

        // 옛 v2 저장 필드는 호환용으로만 남기고, 현재 단계 번호를 같이 적어 둔다.
        _save.pickaxeLevel = _save.pickaxeStage + 1;
        PickaxeChanged?.Invoke();
        return true;
    }

    private void BuildUpgradeCosts()
    {
        for (int stage = 0; stage < StageCount; stage++)
        {
            int tier = stage / StagesPerTier;
            int maxSub = _data.GetMaxSubLevel(stage);
            MineZoneSO zone = _tierZones[tier];
            int actionCount = stage >= StageCount - 1 ? maxSub - 1 : maxSub;
            if (zone == null || zone.RegularOres.Count == 0)
            {
                for (int step = 0; step < actionCount; step++)
                {
                    int slot = stage * PickaxeDataSO.MaxUpgradeStepsPerStage + step;
                    _actionCosts[slot] = Array.Empty<OreCostEntry>();
                    _costIsValid[slot] = false;
                }

                if (actionCount > 0)
                {
                    Debug.LogError($"[Pickaxe] {stage + 1}단계 비용을 만들 광산을 찾지 못했습니다. 티어 {tier + 1} 광산 ID를 확인하세요.");
                }

                continue;
            }

            IReadOnlyList<OreDataSO> ores = zone.RegularOres;
            float multiplier = _data.GetTierCostMultiplier(tier);
            for (int step = 0; step < actionCount; step++)
            {
                int slot = stage * PickaxeDataSO.MaxUpgradeStepsPerStage + step;
                var entries = new List<OreCostEntry>(OreCostRules.MaxKinds);
                int slots = Mathf.Min(OreCostRules.MaxKinds, ores.Count);
                for (int oreSlot = 0; oreSlot < slots; oreSlot++)
                {
                    int baseAmount = _data.GetCostBaseAmount(step, oreSlot);
                    OreDataSO ore = ores[oreSlot];
                    if (baseAmount <= 0 || ore == null || string.IsNullOrWhiteSpace(ore.Id))
                    {
                        continue;
                    }

                    int amount = Mathf.Max(1, Mathf.FloorToInt(baseAmount * multiplier + 0.5f));
                    entries.Add(new OreCostEntry { OreId = ore.Id, Amount = amount });
                }

                OreCostEntry[] cost = entries.ToArray();
                _actionCosts[slot] = cost;
                _costIsValid[slot] = OreCostRules.IsValid(cost, zone, out string error);
                if (!_costIsValid[slot])
                {
                    Debug.LogError($"[Pickaxe] {stage + 1}단계 {step + 1}번째 행동 비용이 규칙을 어깁니다: {error}");
                }
            }
        }
    }
}
