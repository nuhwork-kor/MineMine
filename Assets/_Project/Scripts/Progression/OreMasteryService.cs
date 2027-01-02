using System;
using System.Collections.Generic;

public sealed class OreMasteryService : IDisposable
{
    private readonly SaveData _data;
    private readonly WalletService _wallet;
    private readonly List<OreDataSO> _registeredOres = new();
    private readonly Dictionary<string, OreDataSO> _oresById = new();

    public event Action MasteryChanged;      // 레벨 변경 또는 수집량 변경으로 표시 갱신이 필요할 때
    public event Action MasteryLevelUp;      // 실제로 마스터리 레벨이 올랐을 때만 발생 (저장 트리거)
    public IReadOnlyList<OreDataSO> RegisteredOres => _registeredOres;

    public OreMasteryService(SaveData data, WalletService wallet, OreDataSO[] registeredOres)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        foreach (OreDataSO ore in registeredOres ?? Array.Empty<OreDataSO>())
        {
            if (ore != null && !string.IsNullOrWhiteSpace(ore.Id) && _oresById.TryAdd(ore.Id, ore))
            {
                _registeredOres.Add(ore);
            }
        }

        _wallet.OreCountChanged += HandleOreCountChanged;
    }

    public int GetMasteryLevel(string oreId) => SavedLevels.Get(_data.oreMasteryLevels, oreId);
    public int GetCollectedCount(string oreId) => _wallet.GetOreCount(oreId);

    public int GetXpPerLevel(string oreId)
    {
        return oreId != null && _oresById.TryGetValue(oreId, out OreDataSO ore) ? ore.MasteryXpPerLevel : 0;
    }

    public int GetLevelUpCount(string oreId)
    {
        int xp = GetXpPerLevel(oreId);
        // 수집량을 소비하지 않으므로 이미 올린 레벨만 제외한다.
        return xp > 0 ? Math.Max(0, GetCollectedCount(oreId) / xp - GetMasteryLevel(oreId)) : 0;
    }

    public bool CanLevelUp(string oreId) => GetLevelUpCount(oreId) > 0;

    public bool HasAnyLevelUpAvailable()
    {
        foreach (OreDataSO ore in _registeredOres)
        {
            if (CanLevelUp(ore.Id))
            {
                return true;
            }
        }

        return false;
    }

    // v4: 쌓인 수집량이 여러 임계치를 넘었을 때(오버플로) 한 번에 대기 중인 레벨을 모두 올린다.
    // [모두 레벨업](LevelUpAll)과 같은 규칙이라 개별 [레벨업!]도 연속 클릭 없이 밀린 레벨이 정리된다.
    public bool TryLevelUp(string oreId)
    {
        int count = GetLevelUpCount(oreId);
        if (count <= 0)
        {
            return false;
        }

        SavedLevels.Add(_data.oreMasteryLevels, oreId, count);
        MasteryChanged?.Invoke();
        MasteryLevelUp?.Invoke();
        return true;
    }

    public int LevelUpAll()
    {
        int total = 0;
        foreach (OreDataSO ore in _registeredOres)
        {
            int count = GetLevelUpCount(ore.Id);
            if (count > 0)
            {
                SavedLevels.Add(_data.oreMasteryLevels, ore.Id, count);
                total += count;
            }
        }

        if (total > 0)
        {
            MasteryChanged?.Invoke();
            MasteryLevelUp?.Invoke();
        }

        return total;
    }

    public float GetPassiveBonus(MasteryStatType statType)
    {
        if (statType == MasteryStatType.None || statType == MasteryStatType.Bomb)
        {
            return 0f;
        }

        float bonus = 0f;
        foreach (OreDataSO ore in _registeredOres)
        {
            if (ore.MasteryStatType == statType)
            {
                bonus += GetMasteryLevel(ore.Id) * ore.MasteryBonusPerLevel;
            }
        }

        return bonus;
    }

    public void Dispose()
    {
        _wallet.OreCountChanged -= HandleOreCountChanged;
    }

    private void HandleOreCountChanged(string oreId, int count)
    {
        // 수집은 버튼과 배지만 갱신한다. 레벨은 사용자가 선택할 때 올린다.
        MasteryChanged?.Invoke();
    }
}
