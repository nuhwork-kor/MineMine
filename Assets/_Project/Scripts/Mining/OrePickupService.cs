using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

public sealed class OrePickupService : MonoBehaviour
{
    [Header("Pickup Pool")]
    [SerializeField] private OrePickupView _pickupPrefab;
    [SerializeField] private Transform _pickupRoot;
    [SerializeField, Min(0)] private int _defaultCapacity = 64;
    [Tooltip("0은 무제한입니다. 채굴 중 생성과 파괴를 피하기 위해 한 판의 광석 수는 보장합니다.")]
    [SerializeField, Min(0)] private int _maxSize = 0;

    [Header("Bag Flight")]
    [SerializeField] private Transform _bagTarget;
    [SerializeField, Min(0f)] private float _initialSpeed = 3f;
    [SerializeField, Min(0f)] private float _acceleration = 25f;
    [SerializeField, Min(0f)] private float _maxSpeed = 18f;
    [SerializeField, Min(0f)] private float _collectRadius = 0.3f;

    private readonly List<(OrePickupView View, Vector2 Position, float Speed)> _activePickups = new();
    private ObjectPool<OrePickupView> _pool;
    private OreSimulationManager _simulation;
    private bool _hasWarnedMissingBagTarget;

    // 광석이 깨지는 시점에 동기적으로 알린다. 활성 개수는 비행 중인 뷰만 센다.
    public event Action<OreInstance> OreCollected;
    public int ActivePickupCount => _activePickups.Count;

    public void Initialize(OreSimulationManager simulation, Transform bagTarget)
    {
        if (simulation == null)
        {
            Debug.LogError("OrePickupService에 광석 시뮬레이션을 연결하세요.", this);
            return;
        }

        if (_simulation != null)
        {
            _simulation.OreBroken -= HandleOreBroken;
        }

        if (_simulation != simulation)
        {
            DisposePool();
        }

        _simulation = simulation;
        _simulation.OreBroken += HandleOreBroken;

        if (bagTarget != null)
        {
            _bagTarget = bagTarget;
        }

        if (!HasBagTarget())
        {
            return;
        }

        if (_pickupPrefab == null || _pickupRoot == null)
        {
            Debug.LogWarning("픽업 프리팹 또는 부모가 없어 비행 연출을 생략합니다.", this);
            return;
        }

        PreparePool(simulation.ActiveOreCount);
    }

    private bool HasBagTarget()
    {
        if (_bagTarget != null)
        {
            return true;
        }

        if (!_hasWarnedMissingBagTarget)
        {
            _hasWarnedMissingBagTarget = true;
            Debug.LogWarning("Bag Target이 없어 픽업 비행을 생략합니다. 광석은 즉시 적립됩니다.", this);
        }

        return false;
    }

    private void PreparePool(int oreCount)
    {
        int capacity = Mathf.Max(_defaultCapacity, oreCount + _activePickups.Count);
        int maxSize = _maxSize > 0 ? Mathf.Max(_maxSize, oreCount) : int.MaxValue;
        _pool ??= new ObjectPool<OrePickupView>(
            createFunc: () => Instantiate(_pickupPrefab, _pickupRoot),
            actionOnRelease: view => view.OnRelease(),
            actionOnDestroy: DestroyView,
            defaultCapacity: Mathf.Min(capacity, maxSize),
            maxSize: maxSize);

        if (_activePickups.Capacity < capacity)
        {
            _activePickups.Capacity = capacity;
        }

        // defaultCapacity는 내부 배열만 확보한다. 첫 틱에 한 판이 모두 깨질 수도 있어 뷰도 미리 만든다.
        if (_pool.CountInactive >= oreCount)
        {
            return;
        }

        var views = new OrePickupView[oreCount];
        for (int i = 0; i < views.Length; i++)
        {
            views[i] = _pool.Get();
        }

        for (int i = 0; i < views.Length; i++)
        {
            _pool.Release(views[i]);
        }
    }

    private void HandleOreBroken(OreInstance ore)
    {
        // 런 종료나 씬 전환으로 비행이 끊겨도 보상이 누락되지 않도록 먼저 적립한다.
        OreCollected?.Invoke(ore);
        if (!HasBagTarget() || _pool == null)
        {
            return;
        }

        OrePickupView view = _pool.Get();
        view.Bind(ore.Data, ore.Position);
        _activePickups.Add((view, ore.Position, _initialSpeed));
    }

    private void Update()
    {
        if (_activePickups.Count == 0)
        {
            return;
        }

        if (!HasBagTarget())
        {
            ReleaseActivePickups();
            return;
        }

        Vector2 target = _bagTarget.position;
        float deltaTime = Time.deltaTime;
        float collectRadiusSquared = _collectRadius * _collectRadius;
        int remaining = 0;
        for (int i = 0; i < _activePickups.Count; i++)
        {
            var pickup = _activePickups[i];
            pickup.Speed = Mathf.Min(_maxSpeed, pickup.Speed + _acceleration * deltaTime);
            pickup.Position = Vector2.MoveTowards(pickup.Position, target, pickup.Speed * deltaTime);
            if ((pickup.Position - target).sqrMagnitude <= collectRadiusSquared)
            {
                _pool.Release(pickup.View);
                continue;
            }

            // 남은 항목을 앞으로 모아 순회 중 삭제와 반복적인 리스트 이동을 피한다.
            pickup.View.SetWorldPosition(pickup.Position);
            _activePickups[remaining++] = pickup;
        }

        _activePickups.RemoveRange(remaining, _activePickups.Count - remaining);
    }

    private void ReleaseActivePickups()
    {
        for (int i = 0; i < _activePickups.Count; i++)
        {
            OrePickupView view = _activePickups[i].View;
            if (view != null)
            {
                _pool.Release(view);
            }
        }

        _activePickups.Clear();
    }

    private void DisposePool()
    {
        ReleaseActivePickups();
        _pool?.Dispose();
        _pool = null;
    }

    private static void DestroyView(OrePickupView view)
    {
        if (view != null)
        {
            Destroy(view.gameObject);
        }
    }

    private void OnDestroy()
    {
        if (_simulation != null)
        {
            _simulation.OreBroken -= HandleOreBroken;
        }

        DisposePool();
        OreCollected = null;
    }
}
