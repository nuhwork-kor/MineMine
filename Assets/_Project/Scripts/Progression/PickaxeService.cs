using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>곡괭이 한 레벨의 채굴 수치. 공속은 초당 타격 수(APS)다.</summary>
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
/// 곡괭이 Lv 1~30 성장(v4). 기본 공격력·공속·타격 범위 성장의 중심을 맡는다.
/// 레벨은 SaveData.pickaxeLevel에 저장하고, 5레벨 단위(Lv 5/10/15/20/25)마다 IsEvolutionReady가 켜져 버튼이 "진화!"로 바뀐다.
/// 모든 강화 비용은 그 레벨이 속한 티어 광산의 일반 원석 5종 안에서만 만든다(다른 광산 원석 섞기 금지).
/// </summary>
public sealed class PickaxeService
{
    public const int LevelsPerTier = PickaxeDataSO.LevelsPerTier;
    public const int MaxLevel = PickaxeDataSO.MaxLevel;

    private readonly PickaxeDataSO _data;
    private readonly WalletService _wallet;
    private readonly SaveData _save;
    private readonly Dictionary<string, MineZoneSO> _zonesById = new();
    private readonly MineZoneSO[] _tierZones = new MineZoneSO[PickaxeDataSO.TierCount];
    private readonly OreCostEntry[][] _upgradeCosts = new OreCostEntry[MaxLevel][];
    private readonly bool[] _costIsValid = new bool[MaxLevel];

    public event Action PickaxeChanged;

    public PickaxeDataSO Data => _data;

    public int Level => Mathf.Clamp(_save.pickaxeLevel, 1, MaxLevel);
    public bool IsMaxLevel => Level >= MaxLevel;

    // 각 티어의 마지막 레벨(Lv 5, 10, 15, 20, 25)에서 다음 강화가 다음 티어로 진화한다.
    public bool IsEvolutionReady => Level < MaxLevel && Level % LevelsPerTier == 0;

    // 다음 강화 버튼 라벨. 진화 직전이면 "진화!"로 바뀐다.
    public string NextActionLabel => IsMaxLevel ? "MAX" : (IsEvolutionReady ? "진화!" : "레벨업");

    public int TierIndex => (Level - 1) / LevelsPerTier;
    public int TierLevel => (Level - 1) % LevelsPerTier + 1;
    public string TierName => _data.GetTierName(TierIndex);
    public MineZoneSO TierZone => _tierZones[Mathf.Clamp(TierIndex, 0, _tierZones.Length - 1)];

    public PickaxeStats CurrentStats => GetStats(Level);
    public Sprite CurrentSprite => _data.GetSprite(Level);

    public PickaxeService(PickaxeDataSO data, MineZoneSO[] zones, WalletService wallet, SaveData save)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        _save = save ?? throw new ArgumentNullException(nameof(save));

        if (_save.pickaxeLevel < 1)
        {
            _save.pickaxeLevel = 1;
        }
        else if (_save.pickaxeLevel > MaxLevel)
        {
            _save.pickaxeLevel = MaxLevel;
        }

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

    public PickaxeStats GetStats(int level)
    {
        int clamped = Mathf.Clamp(level, 1, MaxLevel);
        return new PickaxeStats(_data.GetDamage(clamped), _data.GetAttacksPerSecond(clamped), _data.GetRange(clamped));
    }

    public Sprite GetSprite(int level)
    {
        return _data.GetSprite(Mathf.Clamp(level, 1, MaxLevel));
    }

    public IReadOnlyList<OreCostEntry> GetUpgradeCost()
    {
        return GetUpgradeCost(Level);
    }

    // level에서 level+1로 올릴 때의 비용. 최대 레벨이거나 비용이 없으면 빈 목록.
    public IReadOnlyList<OreCostEntry> GetUpgradeCost(int level)
    {
        if (level < 1 || level >= MaxLevel)
        {
            return Array.Empty<OreCostEntry>();
        }

        OreCostEntry[] cost = _upgradeCosts[level];
        return cost ?? Array.Empty<OreCostEntry>();
    }

    public bool HasValidUpgradeCost(int level)
    {
        return level >= 1 && level < MaxLevel && _costIsValid[level];
    }

    public bool CanUpgrade()
    {
        int level = Level;
        if (IsMaxLevel || !HasValidUpgradeCost(level))
        {
            return false;
        }

        return _wallet.CanAfford(_upgradeCosts[level]);
    }

    public bool TryUpgrade()
    {
        int level = Level;
        if (IsMaxLevel || !HasValidUpgradeCost(level) || !_wallet.TrySpendOres(_upgradeCosts[level]))
        {
            return false;
        }

        // 진화(Lv 5/10/15/20/25 → 다음 티어)도 같은 규칙의 레벨업 한 번이며, 외형은 레벨별 스프라이트로 바뀐다.
        _save.pickaxeLevel = Mathf.Min(MaxLevel, level + 1);
        PickaxeChanged?.Invoke();
        return true;
    }

    private void BuildUpgradeCosts()
    {
        for (int level = 1; level < MaxLevel; level++)
        {
            int tier = (level - 1) / LevelsPerTier;
            int step = (level - 1) % LevelsPerTier;
            MineZoneSO zone = _tierZones[tier];
            if (zone == null || zone.RegularOres.Count == 0)
            {
                _upgradeCosts[level] = Array.Empty<OreCostEntry>();
                _costIsValid[level] = false;
                Debug.LogError($"[Pickaxe] Lv {level} 비용을 만들 광산을 찾지 못했습니다. 티어 {tier} 광산 ID를 확인하세요.");
                continue;
            }

            IReadOnlyList<OreDataSO> ores = zone.RegularOres;
            float multiplier = _data.GetTierCostMultiplier(tier);
            var entries = new List<OreCostEntry>(OreCostRules.MaxKinds);
            int slots = Mathf.Min(OreCostRules.MaxKinds, ores.Count);
            for (int slot = 0; slot < slots; slot++)
            {
                int baseAmount = _data.GetCostBaseAmount(step, slot);
                OreDataSO ore = ores[slot];
                if (baseAmount <= 0 || ore == null || string.IsNullOrWhiteSpace(ore.Id))
                {
                    continue;
                }

                int amount = Mathf.Max(1, Mathf.FloorToInt(baseAmount * multiplier + 0.5f));
                entries.Add(new OreCostEntry { OreId = ore.Id, Amount = amount });
            }

            OreCostEntry[] cost = entries.ToArray();
            _upgradeCosts[level] = cost;
            _costIsValid[level] = OreCostRules.IsValid(cost, zone, out string error);
            if (!_costIsValid[level])
            {
                Debug.LogError($"[Pickaxe] Lv {level} 비용이 규칙을 어깁니다: {error}");
            }
        }
    }
}
