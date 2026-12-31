using UnityEngine;

public sealed class BombService : MonoBehaviour
{
    private MineConfigSO _config;
    private OreSimulationManager _simulation;
    private Vector2 _center;
    private float _timer;

    public bool IsActive { get; private set; }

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
        IsActive = bombLevel > 0;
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
            _simulation.ApplyDamageInCircle(_center, _config.BombRadius, _config.BombDamage);
        }
    }

    public void Clear()
    {
        IsActive = false;
        _timer = 0f;
    }
}
