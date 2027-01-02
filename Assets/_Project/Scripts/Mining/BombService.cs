using System;
using UnityEngine;

public sealed class BombService : MonoBehaviour
{
    private MineConfigSO _config;
    private OreSimulationManager _simulation;
    private Vector2 _center;
    private float _timer;
    private int _bombLevel;

    public bool IsActive { get; private set; }

    // v4: 폭탄/강력 스킬이 실제로 터진 순간. 햅틱·이펙트·사운드(진동은 이때만)를 연결한다.
    public event Action<Vector2> Exploded;

    public void Initialize(MineConfigSO config, OreSimulationManager simulation)
    {
        Clear();
        _config = config;
        _simulation = simulation;
    }

    public void SetRunStats(int bombLevel, Rect spawnArea)
    {
        // 매 판 첫 폭발까지 쿨다운 전체를 기다린다.
        _timer = 0f;
        _center = spawnArea.center;
        _bombLevel = Mathf.Max(0, bombLevel);
        IsActive = _bombLevel > 0;
    }

    public void Tick(float deltaTime)
    {
        if (!IsActive || _config == null || _simulation == null ||
            !_simulation.IsInitialized || _simulation.ActiveOreCount == 0 || deltaTime <= 0f)
        {
            return;
        }

        _timer += deltaTime;
        if (_timer >= _config.BombCooldownSeconds)
        {
            _timer -= _config.BombCooldownSeconds;
            int damage = _config.BombDamage + Mathf.Max(0, _bombLevel - 1) * _config.BombDamagePerLevel;
            float radius = _config.BombRadius + Mathf.Max(0, _bombLevel - 1) * _config.BombRadiusPerLevel;
            _simulation.ApplyDamageInCircle(_center, radius, damage);
            Exploded?.Invoke(_center);
        }
    }

    public void Clear()
    {
        IsActive = false;
        _timer = 0f;
        _bombLevel = 0;
    }
}
