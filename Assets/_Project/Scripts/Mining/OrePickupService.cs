using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

public sealed class OrePickupService : MonoBehaviour
{
    private const float ReferenceOrthoSize = 5.4f;
    private const float BagPunchDuration = 0.16f;
    private const float BagPunchScale = 0.16f;

    [Header("Pickup Pool")]
    [SerializeField] private OrePickupView _pickupPrefab;
    [SerializeField] private Transform _pickupRoot;
    [SerializeField, Min(0)] private int _defaultCapacity = 64;
    [Tooltip("0은 무제한입니다. 채굴 중 생성과 파괴를 피하기 위해 한 판의 광석 수는 보장합니다.")]
    [SerializeField, Min(0)] private int _maxSize = 0;

    [Header("Bag Flight")]
    [Tooltip("v4.1: 화면 좌하단 HUD의 UI 가방 아이콘(RectTransform). 매 프레임 스크린 좌표 → 월드 좌표로 바꿔 정확히 날아간다.")]
    [SerializeField] private RectTransform _bagTargetRect;
    [Tooltip("예전 월드 가방 목적지(호환용). _bagTargetRect가 비어 있을 때만 쓴다.")]
    [SerializeField] private Transform _bagTarget;
    [SerializeField, Min(0f)] private float _initialSpeed = 3f;
    [SerializeField, Min(0f)] private float _acceleration = 25f;
    [SerializeField, Min(0f)] private float _maxSpeed = 18f;
    [SerializeField, Min(0f)] private float _collectRadius = 0.3f;

    private readonly List<(OrePickupView View, Vector2 Position, float Speed)> _activePickups = new();
    private ObjectPool<OrePickupView> _pool;
    private OreSimulationManager _simulation;
    private Camera _camera;
    private Canvas _bagCanvas;
    private bool _hasWarnedMissingBagTarget;
    private float _bagPunchRemaining;

    // 광석이 깨지는 시점에 동기적으로 알린다. 활성 개수는 비행 중인 뷰만 센다.
    public event Action<OreInstance> OreCollected;
    public int ActivePickupCount => _activePickups.Count;

    public void Initialize(OreSimulationManager simulation, Transform bagTarget, RectTransform uiBagTarget = null)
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

        if (uiBagTarget != null)
        {
            _bagTargetRect = uiBagTarget;
            _bagCanvas = null;
        }

        _camera = Camera.main;
        if (_camera == null)
        {
            _camera = FindFirstObjectByType<Camera>();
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
        if (_bagTargetRect != null || _bagTarget != null)
        {
            return true;
        }

        if (!_hasWarnedMissingBagTarget)
        {
            _hasWarnedMissingBagTarget = true;
            Debug.LogWarning("가방 목적지(UI 가방 아이콘 또는 Bag Target)가 없어 픽업 비행을 생략합니다. 광석은 즉시 적립됩니다.", this);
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
        // 소용돌이는 같은 적립 경로를 한 번만 거치고 비행 없이 가방으로 바로 회수한다.
        if (_simulation.IsAutoCollecting)
        {
            TriggerBagPunch();
            return;
        }

        if (!HasBagTarget() || _pool == null)
        {
            return;
        }

        // 해상도·캔버스 스케일·카메라가 확정된 뒤의 UI 가방 위치를 기준으로 출발점을 잡는다.
        OrePickupView view = _pool.Get();
        view.Bind(ore.Data, ore.Position);
        _activePickups.Add((view, ore.Position, _initialSpeed));
    }

    private void Update()
    {
        UpdateBagPunch();
        if (_activePickups.Count == 0)
        {
            return;
        }

        if (!TryGetBagWorldTarget(out Vector2 target))
        {
            ReleaseActivePickups();
            return;
        }

        // 카메라가 줌아웃되어 맵이 넓어져도 비행 체감 시간이 비슷하도록 속도를 화면 높이에 맞춰 키운다.
        float speedScale = _camera != null ? Mathf.Max(1f, _camera.orthographicSize / ReferenceOrthoSize) : 1f;
        float deltaTime = Time.deltaTime;
        float collectRadiusSquared = _collectRadius * _collectRadius;
        int remaining = 0;
        for (int i = 0; i < _activePickups.Count; i++)
        {
            var pickup = _activePickups[i];
            pickup.Speed = Mathf.Min(_maxSpeed * speedScale, pickup.Speed + _acceleration * speedScale * deltaTime);
            pickup.Position = Vector2.MoveTowards(pickup.Position, target, pickup.Speed * deltaTime);
            if ((pickup.Position - target).sqrMagnitude <= collectRadiusSquared)
            {
                TriggerBagPunch();
                _pool.Release(pickup.View);
                continue;
            }

            // 남은 항목을 앞으로 모아 순회 중 삭제와 반복적인 리스트 이동을 피한다.
            pickup.View.SetWorldPosition(pickup.Position);
            _activePickups[remaining++] = pickup;
        }

        _activePickups.RemoveRange(remaining, _activePickups.Count - remaining);
    }

    // 매 프레임 UI 가방 아이콘의 실제 스크린 중심을 월드 목표점으로 바꾼다.
    // Screen Space Overlay(camera 없음)와 Screen Space Camera(canvas.worldCamera)를 모두 지원한다.
    private bool TryGetBagWorldTarget(out Vector2 target)
    {
        target = default;

        if (_camera == null)
        {
            _camera = Camera.main;
        }

        if (_bagTargetRect != null && _camera != null)
        {
            if (_bagCanvas == null)
            {
                _bagCanvas = _bagTargetRect.GetComponentInParent<Canvas>();
            }

            Camera uiCamera = _bagCanvas != null && _bagCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _bagCanvas.worldCamera
                : null;
            Vector3 worldCenter = _bagTargetRect.TransformPoint((Vector3)_bagTargetRect.rect.center);
            Vector3 screenPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, worldCenter);
            // 카메라가 z축에서 내려다보는 월드 평면(z = 0) 위의 좌표로 변환한다(직교·원근 모두 동일 공식).
            float planeDistance = Mathf.Abs(_camera.transform.position.z);
            Vector3 worldPoint = _camera.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, planeDistance));
            target = new Vector2(worldPoint.x, worldPoint.y);
            return true;
        }

        if (_bagTarget != null)
        {
            target = _bagTarget.position;
            return true;
        }

        return false;
    }

    private void TriggerBagPunch()
    {
        if (_bagTargetRect == null)
        {
            return;
        }

        _bagPunchRemaining = BagPunchDuration;
    }

    // 가방에 쏙 들어가는 순간 아이콘을 짧게 부풀렸다 되돌린다(스케일 펀치).
    private void UpdateBagPunch()
    {
        if (_bagTargetRect == null || _bagPunchRemaining <= 0f)
        {
            return;
        }

        _bagPunchRemaining = Mathf.Max(0f, _bagPunchRemaining - Time.unscaledDeltaTime);
        if (_bagPunchRemaining <= 0f)
        {
            _bagTargetRect.localScale = Vector3.one;
            return;
        }

        float progress = 1f - _bagPunchRemaining / BagPunchDuration;
        float scale = 1f + BagPunchScale * Mathf.Sin(progress * Mathf.PI);
        _bagTargetRect.localScale = new Vector3(scale, scale, 1f);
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
