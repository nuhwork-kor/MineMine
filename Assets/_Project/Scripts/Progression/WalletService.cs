using System;
using UnityEngine;

public sealed class WalletService : IDisposable
{
    private readonly SaveData _data;
    private OrePickupService _pickupService;

    public int Gold => _data.gold;
    public float ValueMultiplier { get; private set; } = 1f;
    public event Action<int> GoldChanged;
    public event Action<string, int> OreCountChanged;

    public WalletService(SaveData data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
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

    public int GetOreCount(string oreId)
    {
        int index = FindOreIndex(oreId);
        return index >= 0 ? _data.oreCounts[index].count : 0;
    }

    public void AddGold(int amount)
    {
        if (amount <= 0 || Gold == int.MaxValue)
        {
            return;
        }

        _data.gold = (int)Math.Min(int.MaxValue, (long)Gold + amount);
        GoldChanged?.Invoke(Gold);
    }

    public bool TrySpendGold(int amount)
    {
        if (amount <= 0 || amount > Gold)
        {
            return false;
        }

        _data.gold -= amount;
        GoldChanged?.Invoke(Gold);
        return true;
    }

    public void SetValueMultiplier(float multiplier)
    {
        ValueMultiplier = Mathf.Max(0f, multiplier);
    }

    public void Dispose()
    {
        if (_pickupService is not null)
        {
            _pickupService.OreCollected -= HandleOreCollected;
            _pickupService = null;
        }
    }

    private int FindOreIndex(string oreId)
    {
        for (int i = 0; i < _data.oreCounts.Count; i++)
        {
            if (_data.oreCounts[i].oreId == oreId)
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

        // 도감에 쓸 누적 수집 수는 가치 배율이나 골드 소비에 영향을 받지 않는다.
        int index = FindOreIndex(data.Id);
        OreCountEntry entry = index >= 0 ? _data.oreCounts[index] : new OreCountEntry { oreId = data.Id };
        if (entry.count < int.MaxValue)
        {
            entry.count++;
            if (index >= 0)
            {
                _data.oreCounts[index] = entry;
            }
            else
            {
                _data.oreCounts.Add(entry);
            }

            OreCountChanged?.Invoke(entry.oreId, entry.count);
        }

        int gold = Mathf.Max(0, Mathf.RoundToInt(data.Value * ValueMultiplier));
        AddGold(gold);
    }
}
