using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// v4 원석 직결 경제 지갑. 골드는 폐지되었고 광석을 캐서 얻은 원석(oreInventory)을 그대로 모아
/// 강화·진화·광산 해금에 쓴다. oreCounts는 도감 누적 수집 수(마스터리 경험치)로 보존한다.
/// </summary>
public sealed class WalletService : IDisposable
{
    private readonly SaveData _data;
    private OrePickupService _pickupService;

    // 광석 가치는 골드 대신 "원석 추가 획득" 기대 배수(1.0 = 1개, 1.3 = 30% 확률로 +1개)로 쓰인다.
    public float ValueMultiplier { get; private set; } = 1f;

    // 도감·마스터리용 누적 수집 수 변경.
    public event Action<string, int> OreCountChanged;
    // 보유(소비 가능) 원석 변경.
    public event Action<string, int> OreInventoryChanged;

    public WalletService(SaveData data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _data.oreCounts ??= new List<OreCountEntry>();
        _data.oreInventory ??= new List<OreCountEntry>();
    }

    public void Initialize(OrePickupService pickupService)
    {
        Dispose();
        _pickupService = pickupService;
        if (_pickupService != null)
        {
            _pickupService.OreCollected += HandleOreCollected;
        }
    }

    // 도감·마스터리 기준 누적 수집 수.
    public int GetOreCount(string oreId)
    {
        int index = FindOreIndex(_data.oreCounts, oreId);
        return index >= 0 ? _data.oreCounts[index].count : 0;
    }

    // 강화에 쓸 수 있는 보유 원석 수.
    public int GetOreAmount(string oreId)
    {
        int index = FindOreIndex(_data.oreInventory, oreId);
        return index >= 0 ? _data.oreInventory[index].count : 0;
    }

    public int GetTotalOreAmount()
    {
        long total = 0;
        for (int i = 0; i < _data.oreInventory.Count; i++)
        {
            total += _data.oreInventory[i].count;
        }

        return total > int.MaxValue ? int.MaxValue : (int)total;
    }

    // 보너스 드랍·잭팟처럼 채굴 이벤트 밖에서 얻는 보유 원석. 도감 누적 수는 건드리지 않는다.
    public void AddOre(string oreId, int amount)
    {
        if (string.IsNullOrWhiteSpace(oreId) || amount <= 0)
        {
            return;
        }

        int index = FindOreIndex(_data.oreInventory, oreId);
        OreCountEntry entry = index >= 0 ? _data.oreInventory[index] : new OreCountEntry { oreId = oreId };
        if (entry.count >= int.MaxValue)
        {
            return;
        }

        entry.count = (int)Math.Min(int.MaxValue, (long)entry.count + amount);
        if (index >= 0)
        {
            _data.oreInventory[index] = entry;
        }
        else
        {
            _data.oreInventory.Add(entry);
        }

        OreInventoryChanged?.Invoke(entry.oreId, entry.count);
    }

    public bool CanAfford(IReadOnlyList<OreCostEntry> cost)
    {
        if (cost == null || cost.Count == 0)
        {
            return true;
        }

        for (int i = 0; i < cost.Count; i++)
        {
            OreCostEntry entry = cost[i];
            if (entry.Amount <= 0)
            {
                continue;
            }

            // 같은 원석이 중복으로 들어와도 합계로 판정한다(규칙상 중복은 금지되지만 방어적으로 처리).
            long required = 0;
            for (int j = 0; j < cost.Count; j++)
            {
                if (cost[j].OreId == entry.OreId)
                {
                    required += Math.Max(0, cost[j].Amount);
                }
            }

            if (required > GetOreAmount(entry.OreId))
            {
                return false;
            }
        }

        return true;
    }

    // 여러 원석 비용을 한 번에 검사·차감한다. 하나라도 부족하면 아무것도 차감하지 않는다.
    public bool TrySpendOres(IReadOnlyList<OreCostEntry> cost)
    {
        if (cost == null || cost.Count == 0)
        {
            return true;
        }

        if (!CanAfford(cost))
        {
            return false;
        }

        for (int i = 0; i < cost.Count; i++)
        {
            OreCostEntry entry = cost[i];
            if (entry.Amount <= 0 || string.IsNullOrWhiteSpace(entry.OreId))
            {
                continue;
            }

            int index = FindOreIndex(_data.oreInventory, entry.OreId);
            if (index < 0)
            {
                continue;
            }

            OreCountEntry owned = _data.oreInventory[index];
            owned.count = Math.Max(0, owned.count - entry.Amount);
            _data.oreInventory[index] = owned;
            OreInventoryChanged?.Invoke(owned.oreId, owned.count);
        }

        return true;
    }

    public void SetValueMultiplier(float multiplier)
    {
        ValueMultiplier = Mathf.Max(1f, multiplier);
    }

    public void Dispose()
    {
        if (_pickupService is not null)
        {
            _pickupService.OreCollected -= HandleOreCollected;
            _pickupService = null;
        }
    }

    private static int FindOreIndex(List<OreCountEntry> ores, string oreId)
    {
        for (int i = 0; i < ores.Count; i++)
        {
            if (ores[i].oreId == oreId)
            {
                return i;
            }
        }

        return -1;
    }

    private void HandleOreCollected(OreInstance ore)
    {
        OreDataSO data = ore?.Data;
        if (data == null || string.IsNullOrWhiteSpace(data.Id))
        {
            return;
        }

        // 가치 배율은 기대값(예: 1.3 = 70% 확률 1개 + 30% 확률 2개) 그대로 원석 개수에 반영된다.
        int gained = Mathf.Max(1, Mathf.FloorToInt(ValueMultiplier + Random.value));

        // 1) 도감 누적 수집 수.
        int countIndex = FindOreIndex(_data.oreCounts, data.Id);
        OreCountEntry countEntry = countIndex >= 0 ? _data.oreCounts[countIndex] : new OreCountEntry { oreId = data.Id };
        countEntry.count = (int)Math.Min(int.MaxValue, (long)countEntry.count + gained);
        if (countIndex >= 0)
        {
            _data.oreCounts[countIndex] = countEntry;
        }
        else
        {
            _data.oreCounts.Add(countEntry);
        }

        OreCountChanged?.Invoke(countEntry.oreId, countEntry.count);

        // 2) 강화에 쓸 보유 원석.
        int inventoryIndex = FindOreIndex(_data.oreInventory, data.Id);
        OreCountEntry inventoryEntry = inventoryIndex >= 0
            ? _data.oreInventory[inventoryIndex]
            : new OreCountEntry { oreId = data.Id };
        inventoryEntry.count = (int)Math.Min(int.MaxValue, (long)inventoryEntry.count + gained);
        if (inventoryIndex >= 0)
        {
            _data.oreInventory[inventoryIndex] = inventoryEntry;
        }
        else
        {
            _data.oreInventory.Add(inventoryEntry);
        }

        OreInventoryChanged?.Invoke(inventoryEntry.oreId, inventoryEntry.count);
    }
}
