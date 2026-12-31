using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

public sealed class GameFeelService : MonoBehaviour
{
    private const float BurstReturnDelay = 0.2f;

    [Header("Camera")]
    [SerializeField] private Camera _camera;

    [Header("Hitstop (unscaled)")]
    [SerializeField, Range(0f, 0.2f)] private float _hitstopSeconds = 0.035f;
    [SerializeField, Range(0f, 0.2f)] private float _hitstopMinInterval = 0.06f;

    [Header("Shake")]
    [SerializeField, Min(0f)] private float _shakeAmplitude = 0.08f;
    [SerializeField, Min(0f)] private float _shakeSeconds = 0.08f;

    [Header("Burst Pool")]
    [SerializeField] private ParticleSystem _sparkPrefab;
    [SerializeField] private Transform _vfxRoot;
    [SerializeField, Min(1)] private int _poolCapacity = 16;
    [SerializeField, Min(0f)] private float _burstMinInterval = 0.05f;

    private readonly List<(ParticleSystem Effect, float Remaining)> _active = new();
    private ObjectPool<ParticleSystem> _pool;
    private Material _sparkMaterial;
    private GameFlowController _flow;
    private Vector3 _baseCameraPosition;
    private float _timeScaleBefore;
    private float _lastHitstopTime = float.NegativeInfinity;
    private float _lastBurstTime = float.NegativeInfinity;
    private float _hitstopRemaining;
    private float _shakeRemaining;
    private float _shakeStrength;
    private bool _isScreenShakeEnabled = true;

    // 설정 OFF면 새 카메라 셰이크를 시작하지 않고 진행 중인 흔들림도 바로 멈춘다.
    public void SetScreenShakeEnabled(bool isEnabled)
    {
        _isScreenShakeEnabled = isEnabled;
        if (!isEnabled)
        {
            StopShake();
        }
    }

    public void Initialize(GameFlowController flow)
    {
        StopAll();
        if (_flow != null)
        {
            _flow.StateChanged -= HandleStateChanged;
        }

        _flow = flow;
        if (_flow != null)
        {
            _flow.StateChanged += HandleStateChanged;
        }

        if (_camera == null)
        {
            _camera = Camera.main;
        }

        if (_camera != null)
        {
            _baseCameraPosition = _camera.transform.position;
        }

        _timeScaleBefore = Time.timeScale;
        if (_pool == null)
        {
            PreparePool();
        }
    }

    public void PlayHit(Vector2 worldPosition, bool isCrit)
    {
        if (!isActiveAndEnabled || _pool == null)
        {
            return;
        }

        float now = Time.unscaledTime;
        if (_hitstopSeconds > 0f && now - _lastHitstopTime >= _hitstopMinInterval)
        {
            _lastHitstopTime = now;
            _hitstopRemaining = _hitstopSeconds;
            Time.timeScale = 0f;
        }

        Shake(isCrit ? 1.25f : 0.6f);
        Emit(worldPosition, isCrit ? 10 : 6);
    }

    public void PlayBreak(Vector2 worldPosition)
    {
        float now = Time.unscaledTime;
        if (!isActiveAndEnabled || _pool == null || now - _lastBurstTime < _burstMinInterval)
        {
            return;
        }

        _lastBurstTime = now;
        Shake(0.7f);
        Emit(worldPosition, 10);
    }

    public void PlayJackpot(Vector2 worldPosition)
    {
        if (!isActiveAndEnabled || _pool == null)
        {
            return;
        }

        Shake(1.5f);
        Emit(worldPosition, 24);
    }

    public void StopAll()
    {
        RestoreHitstop();
        StopShake();
        _lastHitstopTime = float.NegativeInfinity;
        _lastBurstTime = float.NegativeInfinity;
        for (int i = 0; i < _active.Count; i++)
        {
            _pool.Release(_active[i].Effect);
        }

        _active.Clear();
    }

    private void HandleStateChanged(GameFlowState state)
    {
        if (state != GameFlowState.Running)
        {
            StopAll();
        }
    }

    private void Update()
    {
        // 히트스톱 중에도 복원 시점과 이펙트 수명은 실제 시간으로 계산한다.
        float delta = Time.unscaledDeltaTime;
        // 요청 프레임의 delta는 타격 직전까지 지난 시간이므로 차감하지 않는다.
        if (_hitstopRemaining > 0f && Time.unscaledTime > _lastHitstopTime)
        {
            if (_hitstopRemaining <= delta)
            {
                RestoreHitstop();
            }
            else
            {
                _hitstopRemaining -= delta;
            }
        }

        if (_shakeRemaining > 0f)
        {
            _shakeRemaining -= delta;
            if (_shakeRemaining <= 0f || _camera == null || _shakeSeconds <= 0f)
            {
                StopShake();
            }
            else
            {
                float strength = Mathf.Clamp01(_shakeRemaining / _shakeSeconds * _shakeStrength);
                Vector2 offset = Random.insideUnitCircle * (_shakeAmplitude * strength);
                _camera.transform.position = _baseCameraPosition + (Vector3)offset;
            }
        }

        int remaining = 0;
        for (int i = 0; i < _active.Count; i++)
        {
            var burst = _active[i];
            burst.Remaining -= delta;
            if (burst.Remaining <= 0f)
            {
                _pool.Release(burst.Effect);
                continue;
            }

            _active[remaining++] = burst;
        }

        _active.RemoveRange(remaining, _active.Count - remaining);
    }

    private void RestoreHitstop()
    {
        // 이 서비스가 멈춘 경우에만 복원해 다른 일시정지 상태를 덮어쓰지 않는다.
        if (_hitstopRemaining > 0f)
        {
            Time.timeScale = _timeScaleBefore;
            _hitstopRemaining = 0f;
        }
    }

    private void Shake(float strength)
    {
        if (_isScreenShakeEnabled && _camera != null && _shakeSeconds > 0f)
        {
            _shakeStrength = strength;
            _shakeRemaining = _shakeSeconds;
        }
    }

    private void StopShake()
    {
        if (_camera != null && _shakeStrength > 0f)
        {
            _camera.transform.position = _baseCameraPosition;
        }

        _shakeRemaining = 0f;
        _shakeStrength = 0f;
    }

    private void PreparePool()
    {
        int count = Mathf.Max(1, _poolCapacity);
        _pool = new ObjectPool<ParticleSystem>(CreateBurst, actionOnRelease: ReleaseBurst,
            actionOnDestroy: DestroyBurst, defaultCapacity: count, maxSize: count);
        // 한 번에 모두 빌린 뒤 반환해 첫 채굴 중에는 생성하지 않는다.
        _active.Capacity = count;
        for (int i = 0; i < count; i++)
        {
            _active.Add((_pool.Get(), 0f));
        }

        StopAll();
    }

    private ParticleSystem CreateBurst()
    {
        Transform parent = _vfxRoot != null ? _vfxRoot : transform;
        ParticleSystem effect;
        if (_sparkPrefab != null)
        {
            effect = Instantiate(_sparkPrefab, parent);
        }
        else
        {
            var spark = new GameObject("Mining Sparks");
            spark.SetActive(false);
            spark.transform.SetParent(parent, false);
            effect = spark.AddComponent<ParticleSystem>();
            var settings = effect.main;
            settings.startLifetime = 0.25f;
            settings.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            settings.startSize = 0.12f;
            settings.startColor = new Color(1f, 0.78f, 0.25f);
            settings.maxParticles = 40;
            settings.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = effect.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.05f;
            var renderer = spark.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = 3;
            if (_sparkMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    _sparkMaterial = new Material(shader);
                }
            }

            if (_sparkMaterial != null)
            {
                renderer.sharedMaterial = _sparkMaterial;
            }
        }

        effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = effect.main;
        main.loop = false;
        main.playOnAwake = false;
        main.useUnscaledTime = true;
        main.stopAction = ParticleSystemStopAction.None;
        var emission = effect.emission;
        emission.enabled = false;
        return effect;
    }

    private void Emit(Vector2 position, int count)
    {
        // 활성 목록의 순서는 생성 순서와 같으므로 가장 오래된 버스트를 먼저 돌려쓴다.
        if (_pool.CountInactive == 0)
        {
            _pool.Release(_active[0].Effect);
            _active.RemoveAt(0);
        }

        ParticleSystem effect = _pool.Get();
        effect.transform.position = position;
        effect.gameObject.SetActive(true);
        effect.Play();
        effect.Emit(count);
        _active.Add((effect, effect.main.startLifetime.constantMax + BurstReturnDelay));
    }

    private static void ReleaseBurst(ParticleSystem effect)
    {
        if (effect != null)
        {
            effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            effect.gameObject.SetActive(false);
        }
    }

    private static void DestroyBurst(ParticleSystem effect)
    {
        if (effect != null)
        {
            Destroy(effect.gameObject);
        }
    }

    private void OnDisable() => StopAll();

    private void OnDestroy()
    {
        if (_flow != null)
        {
            _flow.StateChanged -= HandleStateChanged;
        }

        StopAll();
        _pool?.Dispose();
        if (_sparkMaterial != null)
        {
            Destroy(_sparkMaterial);
        }
    }
}
