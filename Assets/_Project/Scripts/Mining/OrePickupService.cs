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

    [Header("Magnet")]
    [SerializeField, Min(0f)] private float _initialSpeed = 3f;
    [SerializeField, Min(0f)] private float _acceleration = 25f;
    [SerializeField, Min(0f)] private float _maxSpeed = 18f;
    [SerializeField, Min(0f)] private float _collectRadius = 0.3f;

    private readonly List<(OreInstance Ore, OrePickupView View, Vector2 Position, float Speed)> _activePickups = new();
    private readonly List<OreInstance> _collectedOres = new();
    private ObjectPool<OrePickupView> _pool;
    private OreSimulationManager _simulation;
    private MiningCursorController _cursor;

    public event Action<OreInstance> OreCollected;
    public int ActivePickupCount => _activePickups.Count;

    public void Initialize(OreSimulationManager simulation, MiningCursorController cursor)
    {
        if (simulation == null || cursor == null || _pickupPrefab == null || _pickupRoot == null)
        {
            Debug.LogError("픽업 프리팹, 부모, 시뮬레이션과 커서를 연결하세요.", this);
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
        _cursor = cursor;
        PreparePool(simulation.ActiveOreCount);
        _simulation.OreBroken += HandleOreBroken;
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
            _collectedOres.Capacity = capacity;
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
        OrePickupView view = _pool.Get();
        view.Bind(ore.Data, ore.Position);
        _activePickups.Add((ore, view, ore.Position, _initialSpeed));
    }

    private void Update()
    {
        if (_activePickups.Count == 0 || _cursor == null)
        {
            return;
        }

        Vector2 target = _cursor.CursorWorldPosition;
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
                _collectedOres.Add(pickup.Ore);
                continue;
            }

            // 남은 항목을 앞으로 모아 순회 중 삭제와 반복적인 리스트 이동을 피한다.
            pickup.View.SetWorldPosition(pickup.Position);
            _activePickups[remaining++] = pickup;
        }

        if (_collectedOres.Count == 0)
        {
            return;
        }

        _activePickups.RemoveRange(remaining, _collectedOres.Count);
        // 구독자가 활성 개수를 읽거나 새 픽업을 추가해도 현재 순회에 영향을 주지 않는다.
        try
        {
            for (int i = 0; i < _collectedOres.Count; i++)
            {
                OreCollected?.Invoke(_collectedOres[i]);
            }
        }
        finally
        {
            _collectedOres.Clear();
        }
    }

    private void DisposePool()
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
        _collectedOres.Clear();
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
