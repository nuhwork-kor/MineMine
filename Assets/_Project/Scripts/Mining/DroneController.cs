using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public sealed class DroneController : MonoBehaviour
{
    [Header("View")]
    [SerializeField] private Transform _droneRoot;
    [SerializeField] private SpriteRenderer _dronePrefab;
    [Header("Fallback (프리팹이 없을 때 드론 표시)")]
    [Tooltip("프리팹 대신 쓸 스프라이트. 비어 있으면 흰 1×1 대신 아래 색·크기의 임시 사각형을 쓴다.")]
    [SerializeField] private Sprite _fallbackSprite;
    [SerializeField] private Color _fallbackColor = new Color(0.45f, 0.85f, 1f, 0.95f);
    [SerializeField, Min(0.05f)] private float _fallbackScale = 0.6f;

    private sealed class DroneView
    {
        internal readonly SpriteRenderer Renderer;
        internal readonly Transform Transform;
        internal readonly GameObject GameObject;
        internal Vector2 Position;
        internal OreInstance Target;
        internal float TickTimer;

        internal DroneView(SpriteRenderer renderer)
        {
            Renderer = renderer;
            Transform = renderer.transform;
            GameObject = renderer.gameObject;
        }
    }

    private readonly Stack<DroneView> _pool = new();
    private readonly Queue<DroneView> _activeDrones = new();
    private readonly List<OreInstance> _claimedTargets = new();
    private MineConfigSO _config;
    private OreSimulationManager _simulation;
    private Sprite _runtimeFallbackSprite;
    private bool _ownsRuntimeFallbackSprite;
    private EffectiveStats _stats;

    public int ActiveDroneCount => _activeDrones.Count;

    public void Initialize(MineConfigSO config, OreSimulationManager simulation)
    {
        Clear();
        _config = config;
        _simulation = simulation;
    }

    public void SetRunStats(EffectiveStats stats, Rect spawnArea)
    {
        Clear();
        if (_config == null || _simulation == null || stats.DroneCount <= 0 || stats.DroneDamage <= 0)
        {
            return;
        }

        _stats = stats;
        // 목표를 다시 찾을 때마다 제외 목록이 새로 커지지 않도록 드론 수만큼 미리 잡아 둔다.
        if (_claimedTargets.Capacity < stats.DroneCount)
        {
            _claimedTargets.Capacity = stats.DroneCount;
        }

        for (int i = 0; i < stats.DroneCount; i++)
        {
            DroneView drone = _pool.Count > 0 ? _pool.Pop() : CreateView();
            drone.Position = RandomPoint(spawnArea);
            drone.TickTimer = 0f;
            drone.Transform.position = drone.Position;
            drone.GameObject.SetActive(true);
            _activeDrones.Enqueue(drone);
        }
    }

    public void Tick(float deltaTime)
    {
        if (_config == null || _simulation == null || deltaTime <= 0f)
        {
            return;
        }

        float interval = _config.DroneTickInterval;
        foreach (DroneView drone in _activeDrones)
        {
            // 목표가 없거나 깨졌을 때만 다시 찾는다. 살아 있는 목표는 매 프레임 재탐색하지 않는다.
            if (drone.Target == null || !drone.Target.IsAlive)
            {
                CollectClaimedTargets(drone);
                drone.Target = _simulation.TryFindNearestOre(drone.Position, _claimedTargets, out OreInstance target) ? target : null;
            }

            if (drone.Target != null && _stats.DroneSpeed > 0f)
            {
                drone.Position = Vector2.MoveTowards(drone.Position, drone.Target.Position, _stats.DroneSpeed * deltaTime);
                drone.Transform.position = drone.Position;
            }

            drone.TickTimer += deltaTime;
            if (drone.TickTimer >= interval)
            {
                drone.TickTimer -= interval;
                if (_simulation.IsInitialized && _simulation.ActiveOreCount > 0)
                {
                    _simulation.ApplyDamageInCircle(drone.Position, _stats.DroneRadius, _stats.DroneDamage);
                    // 앞선 드론이 희귀 광석을 깼다면 같은 프레임의 나머지 드론도 멈춘다.
                    if (!_simulation.IsAutoTickEnabled)
                    {
                        return;
                    }
                }
            }
        }
    }

    private void CollectClaimedTargets(DroneView self)
    {
        _claimedTargets.Clear();
        foreach (DroneView other in _activeDrones)
        {
            if (other != self && other.Target != null && other.Target.IsAlive)
            {
                _claimedTargets.Add(other.Target);
            }
        }
    }

    public void Clear()
    {
        while (_activeDrones.Count > 0)
        {
            DroneView drone = _activeDrones.Dequeue();
            drone.Target = null;
            if (drone.GameObject != null)
            {
                drone.GameObject.SetActive(false);
                _pool.Push(drone);
            }
        }
    }

    private DroneView CreateView()
    {
        Transform parent = _droneRoot != null ? _droneRoot : transform;
        if (_dronePrefab != null)
        {
            return new DroneView(Instantiate(_dronePrefab, parent));
        }

        // 프리팹이 없는 씬에서도 드론이 보이도록 설정된 스프라이트·색·크기로 표시한다.
        // 예전에는 흰 1×1 흰색 사각형이 그대로 대형 드론처럼 보여 Play 화면에 흰 사각형으로 남았다.
        if (_runtimeFallbackSprite == null)
        {
            if (_fallbackSprite != null)
            {
                _runtimeFallbackSprite = _fallbackSprite;
                _ownsRuntimeFallbackSprite = false;
            }
            else
            {
                _runtimeFallbackSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), Vector2.one * 0.5f, 1f);
                _ownsRuntimeFallbackSprite = true;
            }
        }

        var view = new DroneView(new GameObject("Drone").AddComponent<SpriteRenderer>());
        view.Transform.SetParent(parent, false);
        view.Transform.localScale = Vector3.one * _fallbackScale;
        view.Renderer.sprite = _runtimeFallbackSprite;
        view.Renderer.color = _fallbackColor;
        view.Renderer.sortingOrder = 1;
        return view;
    }

    private static Vector2 RandomPoint(Rect area)
    {
        return new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
    }

    private void OnDestroy()
    {
        Clear();
        while (_pool.Count > 0)
        {
            GameObject view = _pool.Pop().GameObject;
            if (view != null)
            {
                Destroy(view);
            }
        }

        if (_runtimeFallbackSprite != null && _ownsRuntimeFallbackSprite)
        {
            Destroy(_runtimeFallbackSprite);
        }
    }
}
