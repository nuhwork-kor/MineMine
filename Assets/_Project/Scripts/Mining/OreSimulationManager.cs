using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public sealed class OreSimulationManager : MonoBehaviour
{
    [Header("Spatial Grid")]
    [SerializeField] private float _gridCellSize = 2f;

    private readonly List<(OreInstance Ore, OreView View)> _activeOres = new();
    private readonly Dictionary<OreInstance, int> _activeIndices = new();
    private readonly List<OreInstance> _queryBuffer = new();
    private readonly List<OreInstance> _brokenBuffer = new();
    private readonly List<(OreDataSO Data, double CumulativeWeight)> _spawnTable = new();

    private MineConfigSO _config;
    private OrePoolService _pool;
    private OreSpatialGrid _grid;
    private bool _isApplyingDamage;
    private DroneController _droneController;
    private BombService _bombService;
    private bool _isAutoTickEnabled;

    public event Action<OreInstance> OreBroken;
    public event Action<OreInstance, int> OreDamaged;

    public int ActiveOreCount => _activeOres.Count;
    public bool IsInitialized => _config != null && _pool != null;
    internal bool IsAutoTickEnabled => _isAutoTickEnabled;

    public void Initialize(MineConfigSO config, OrePoolService pool)
    {
        // 풀을 교체하기 전에 기존 뷰를 대여했던 풀로 돌려보낸다.
        ClearOres();
        _config = config;
        _pool = pool;
        _grid = IsInitialized ? new OreSpatialGrid(_gridCellSize) : null;
        _isAutoTickEnabled = false;
    }

    public void SetAutoTickers(DroneController drone, BombService bomb)
    {
        _droneController = drone;
        _bombService = bomb;
    }

    public void SetAutoTickEnabled(bool isEnabled)
    {
        _isAutoTickEnabled = isEnabled;
    }

    // 기존 광석을 비우지 않고 추가하므로, 런 초기화·재스폰 시에는 반드시 ClearOres()를 먼저 호출해야 한다.
    public int SpawnOres(IReadOnlyList<OreDataSO> oreTable, int count, Rect spawnArea)
    {
        if (!IsInitialized || count <= 0 || oreTable == null || oreTable.Count == 0)
        {
            return 0;
        }

        double totalWeight = BuildSpawnTable(oreTable);
        if (_spawnTable.Count == 0)
        {
            return 0;
        }

        int spawned = 0;
        for (int i = 0; i < count; i++)
        {
            OreDataSO data = SelectOre(totalWeight);
            Vector2 position = new Vector2(
                Random.Range(spawnArea.xMin, spawnArea.xMax),
                Random.Range(spawnArea.yMin, spawnArea.yMax));
            if (SpawnOre(data, position) == null)
            {
                break;
            }

            spawned++;
        }

        return spawned;
    }

    // 가중치 테이블을 거치지 않아 광산 전용 희귀 광석도 같은 풀과 그리드에 등록할 수 있다.
    public OreInstance SpawnOre(OreDataSO data, Vector2 position)
    {
        if (!IsInitialized || data == null)
        {
            return null;
        }

        OreView view = _pool.Get();
        if (view == null)
        {
            return null;
        }

        var ore = new OreInstance(data, position);
        view.Bind(ore);
        _grid.Insert(ore);
        _activeIndices.Add(ore, _activeOres.Count);
        _activeOres.Add((ore, view));

        // 첫 타격에 모든 광석이 깨져도 피해 처리 중에 버퍼가 커지지 않도록 한다.
        if (_queryBuffer.Capacity < _activeOres.Count)
        {
            _queryBuffer.Capacity = _activeOres.Capacity;
            _brokenBuffer.Capacity = _activeOres.Capacity;
        }

        return ore;
    }

    public int ApplyDamageInCircle(Vector2 center, float radius, int damage)
    {
        // 이벤트 구독자가 같은 호출 안에서 다시 피해를 주면 순회 중인 버퍼가 덮어써진다.
        if (!IsInitialized || radius <= 0f || damage <= 0 || _isApplyingDamage)
        {
            return 0;
        }

        _isApplyingDamage = true;
        try
        {
            _grid.QueryCircle(center, radius, _queryBuffer);
            for (int i = 0; i < _queryBuffer.Count; i++)
            {
                OreInstance ore = _queryBuffer[i];
                int applied = ore.ApplyDamage(damage);
                if (applied <= 0)
                {
                    continue;
                }

                _activeOres[_activeIndices[ore]].View.Refresh();
                if (!ore.IsAlive)
                {
                    _brokenBuffer.Add(ore);
                }

                OreDamaged?.Invoke(ore, applied);
            }

            int brokenCount = _brokenBuffer.Count;
            // 한 틱에 함께 깨진 일반 광석까지 정산한 뒤 희귀 광석이 런을 일시정지하게 한다.
            OreInstance rare = null;
            for (int i = 0; i < _brokenBuffer.Count; i++)
            {
                OreInstance broken = _brokenBuffer[i];
                if (broken.IsRareEvent && rare == null)
                {
                    rare = broken;
                    continue;
                }

                ReleaseBrokenOre(broken);
            }

            if (rare != null)
            {
                ReleaseBrokenOre(rare);
            }

            return brokenCount;
        }
        finally
        {
            _queryBuffer.Clear();
            _brokenBuffer.Clear();
            _isApplyingDamage = false;
        }
    }

    // 드론이 다른 드론과 겹치지 않도록, 아직 아무도 노리지 않은 가장 가까운 살아 있는 광석을 찾는다.
    // 모든 광석이 이미 다른 드론의 목표라면 가장 가까운 광석이라도 반환해 드론이 멈추지 않게 한다.
    public bool TryFindNearestOre(Vector2 position, List<OreInstance> claimedOres, out OreInstance target)
    {
        target = null;
        if (!IsInitialized || _activeOres.Count == 0)
        {
            return false;
        }

        bool hasClaimed = claimedOres != null && claimedOres.Count > 0;
        OreInstance nearestClaimed = null;
        float nearestClaimedSqr = float.MaxValue;
        float nearestSqr = float.MaxValue;
        for (int i = 0; i < _activeOres.Count; i++)
        {
            OreInstance ore = _activeOres[i].Ore;
            if (!ore.IsAlive)
            {
                continue;
            }

            float sqrDistance = (ore.Position - position).sqrMagnitude;
            if (hasClaimed && claimedOres.Contains(ore))
            {
                if (sqrDistance < nearestClaimedSqr)
                {
                    nearestClaimed = ore;
                    nearestClaimedSqr = sqrDistance;
                }

                continue;
            }

            if (sqrDistance < nearestSqr)
            {
                target = ore;
                nearestSqr = sqrDistance;
            }
        }

        if (target == null)
        {
            target = nearestClaimed;
        }

        return target != null;
    }

    public void ClearOres()
    {
        for (int i = 0; i < _activeOres.Count; i++)
        {
            _pool.Release(_activeOres[i].View);
        }

        _grid?.Clear();
        _activeOres.Clear();
        _activeIndices.Clear();
        _queryBuffer.Clear();
        _brokenBuffer.Clear();
        _spawnTable.Clear();
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        for (int i = 0; i < _activeOres.Count; i++)
        {
            var active = _activeOres[i];
            if (!active.Ore.IsHitHighlighted)
            {
                continue;
            }

            active.Ore.Tick(deltaTime);
            if (!active.Ore.IsHitHighlighted)
            {
                active.View.Refresh();
            }
        }

        // 피해 처리로 활성 광석 목록이 바뀔 수 있으므로 하이라이트 순회가 끝나고 실행한다.
        if (!_isAutoTickEnabled)
        {
            return;
        }

        _droneController?.Tick(deltaTime);
        if (_isAutoTickEnabled)
        {
            _bombService?.Tick(deltaTime);
        }
    }

    private void OnDestroy()
    {
        _isAutoTickEnabled = false;
        _droneController = null;
        _bombService = null;
        OreDamaged = null;
        OreBroken = null;
        ClearOres();
        _pool = null;
        _config = null;
        _grid = null;
    }

    private double BuildSpawnTable(IReadOnlyList<OreDataSO> oreTable)
    {
        _spawnTable.Clear();
        double totalWeight = 0;
        for (int i = 0; i < oreTable.Count; i++)
        {
            OreDataSO data = oreTable[i];
            if (data == null || data.IsRareEvent || data.SpawnWeight <= 0f)
            {
                continue;
            }

            totalWeight += data.SpawnWeight;
            _spawnTable.Add((data, totalWeight));
        }

        return totalWeight;
    }

    private OreDataSO SelectOre(double totalWeight)
    {
        double roll = Random.value * totalWeight;
        for (int i = 0; i < _spawnTable.Count; i++)
        {
            if (roll < _spawnTable[i].CumulativeWeight)
            {
                return _spawnTable[i].Data;
            }
        }

        // Random.value는 상한인 1도 반환할 수 있다.
        return _spawnTable[_spawnTable.Count - 1].Data;
    }

    private void ReleaseBrokenOre(OreInstance ore)
    {
        _grid.Remove(ore);
        int index = _activeIndices[ore];
        OreView view = _activeOres[index].View;

        // 순서가 중요하지 않으므로 마지막 광석을 빈자리로 옮겨 나머지 인덱스를 유지한다.
        int lastIndex = _activeOres.Count - 1;
        if (index != lastIndex)
        {
            var last = _activeOres[lastIndex];
            _activeOres[index] = last;
            _activeIndices[last.Ore] = index;
        }

        _activeOres.RemoveAt(lastIndex);
        _activeIndices.Remove(ore);
        _pool.Release(view);
        OreBroken?.Invoke(ore);
    }
}
