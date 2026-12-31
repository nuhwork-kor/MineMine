using System;
using UnityEngine;

public sealed class PlayerProgressService : IDisposable
{
    private readonly MineConfigSO _config;
    private readonly SaveData _data;
    private OrePickupService _pickupService;

    public int Level => _data.playerLevel;
    public int Xp => _data.playerXp;
    public int XpToNextLevel => (int)Math.Min(int.MaxValue,
        _config.BaseLevelUpXp + (Level - 1L) * _config.LevelUpXpIncrement);
    public int SkillPoints => _data.skillPoints;
    public event Action<int> LevelChanged;
    public event Action<int, int> XpChanged;
    public event Action<int> SkillPointsChanged;

    public PlayerProgressService(MineConfigSO config, SaveData data)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _data.playerLevel = Mathf.Max(1, _data.playerLevel);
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

    public void AddOreXp(int amount)
    {
        if (amount > 0)
        {
            AddXp(amount);
        }
    }

    public int AddClearBonusXp(int runOreXp, float multiplier)
    {
        if (runOreXp <= 0 || multiplier <= 0f)
        {
            return 0;
        }

        int bonus = Mathf.FloorToInt(runOreXp * multiplier);
        if (bonus <= 0)
        {
            return 0;
        }

        AddXp(bonus);
        return bonus;
    }

    public bool TrySpendSkillPoint()
    {
        return TrySpendSkillPoints(1);
    }

    public bool TrySpendSkillPoints(int amount)
    {
        if (amount <= 0 || amount > SkillPoints)
        {
            return false;
        }

        _data.skillPoints -= amount;
        SkillPointsChanged?.Invoke(SkillPoints);
        return true;
    }

    public void Dispose()
    {
        if (_pickupService is not null)
        {
            _pickupService.OreCollected -= HandleOreCollected;
            _pickupService = null;
        }
    }

    private void HandleOreCollected(OreInstance ore)
    {
        AddOreXp(_config.BaseXpPerOre);
    }

    private void AddXp(int amount)
    {
        int previousLevel = Level;
        int previousXp = Xp;
        int previousRequired = XpToNextLevel;
        int previousPoints = SkillPoints;

        // 완주 보너스로 여러 레벨을 넘어도 최종 상태만 한 번씩 알린다.
        long xp = (long)Xp + amount;
        int required = previousRequired;
        while (xp >= required && Level < int.MaxValue)
        {
            xp -= required;
            _data.playerLevel++;
            _data.skillPoints = (int)Math.Min(int.MaxValue, (long)SkillPoints + _config.SkillPointsPerLevel);
            required = XpToNextLevel;
        }

        _data.playerXp = (int)Math.Min(int.MaxValue, xp);
        if (Level != previousLevel)
        {
            LevelChanged?.Invoke(Level);
        }

        if (SkillPoints != previousPoints)
        {
            SkillPointsChanged?.Invoke(SkillPoints);
        }

        // 레벨업 전후 잔여 XP가 같아도 다음 레벨 요구량이 바뀔 수 있다.
        if (Xp != previousXp || required != previousRequired)
        {
            XpChanged?.Invoke(Xp, required);
        }
    }
}
