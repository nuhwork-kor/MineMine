using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public sealed class DroneController : MonoBehaviour
{
    private const float ArrivalDistance = 0.1f;

    [Header("View")]
    [SerializeField] private Transform _droneRoot;
    [SerializeField] private SpriteRenderer _dronePrefab;

    private sealed class DroneView
    {
        internal readonly SpriteRenderer Renderer;
        internal readonly Transform Transform;
        internal readonly GameObject GameObject;
        internal Vector2 Position;
        internal Vector2 Target;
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
    private MineConfigSO _config;
    private OreSimulationManager _simulation;
    private Sprite _fallbackSprite;
    private Rect _patrolArea;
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
        // 채굴 지름보다 좁은 축은 중앙에 고정해 목표점의 최소·최대 좌표가 뒤집히지 않게 한다.
        float width = Mathf.Max(0f, spawnArea.width - stats.DroneRadius * 2f);
        float height = Mathf.Max(0f, spawnArea.height - stats.DroneRadius * 2f);
        _patrolArea = new Rect(0f, 0f, width, height) { center = spawnArea.center };

        for (int i = 0; i < stats.DroneCount; i++)
        {
            DroneView drone = _pool.Count > 0 ? _pool.Pop() : CreateView();
            drone.Position = RandomPoint(spawnArea);
            drone.Target = RandomPoint(_patrolArea);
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
            if (_stats.DroneSpeed > 0f)
            {
                drone.Position = Vector2.MoveTowards(drone.Position, drone.Target, _stats.DroneSpeed * deltaTime);
                drone.Transform.position = drone.Position;
                if ((drone.Position - drone.Target).sqrMagnitude <= ArrivalDistance * ArrivalDistance)
                {
                    drone.Target = RandomPoint(_patrolArea);
                }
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

    public void Clear()
    {
        while (_activeDrones.Count > 0)
        {
            DroneView drone = _activeDrones.Dequeue();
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

        // 프리팹이 없는 씬에서도 드론 위치를 확인할 수 있게 흰 픽셀 하나를 공유한다.
        if (_fallbackSprite == null)
        {
            _fallbackSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), Vector2.one * 0.5f, 1f);
        }

        var view = new DroneView(new GameObject("Drone").AddComponent<SpriteRenderer>());
        view.Transform.SetParent(parent, false);
        view.Renderer.sprite = _fallbackSprite;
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

        if (_fallbackSprite != null)
        {
            Destroy(_fallbackSprite);
        }
    }
}
