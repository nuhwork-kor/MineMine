using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public sealed class OreSimulationManager : MonoBehaviour, IPickaxeSkillBoard
{
    [Header("Spatial Grid")]
    [SerializeField] private float _gridCellSize = 2f;

    private readonly List<(OreInstance Ore, OreView View)> _activeOres = new();
    private readonly Dictionary<OreInstance, int> _activeIndices = new();
    private readonly List<OreInstance> _queryBuffer = new();
    private readonly List<OreInstance> _brokenBuffer = new();
    private readonly List<(OreDataSO Data, double CumulativeWeight)> _spawnTable = new();
    private readonly List<int> _cellIndices = new();

    private MineConfigSO _config;
    private OrePoolService _pool;
    private OreSpatialGrid _grid;
    private bool _isApplyingDamage;
    private PickaxeSkillService _skills;
    private PickaxeSkillFx _skillFx;
    private bool _isAutoTickEnabled;
    private float _oreWorldScale;

    public event Action<OreInstance> OreBroken;

    public int ActiveOreCount => _activeOres.Count;
    public bool IsInitialized => _config != null && _pool != null;
    public bool CanAttack => _isAutoTickEnabled && ActiveOreCount > 0;
    internal bool IsAutoCollecting => _skills != null && _skills.IsAutoCollecting;

    public void Initialize(MineConfigSO config, OrePoolService pool, PickaxeSkillService skills, PickaxeSkillFx skillFx)
    {
        // 풀을 교체하기 전에 기존 뷰를 대여했던 풀로 돌려보낸다.
        ClearOres();
        DisconnectSkills();
        _skills = skills;
        _skillFx = skillFx;
        if (_skillFx != null)
        {
            _skillFx.Initialize();
            _skills.Effect += _skillFx.Show;
        }

        _config = config;
        _pool = pool;
        _grid = IsInitialized ? new OreSpatialGrid(_gridCellSize) : null;
        _isAutoTickEnabled = false;
        _oreWorldScale = 0f;
    }

    private void DisconnectSkills()
    {
        if (_skills != null && _skillFx != null)
        {
            _skills.Effect -= _skillFx.Show;
        }
        _skills = null;
    }

    public void BeginSkills(EffectiveStats stats, Rect area)
    {
        _skills.BeginRun(stats, area);
    }

    public void Strike(Vector2 center, float radius, int damage)
    {
        if (!_isAutoTickEnabled || _isApplyingDamage)
        {
            return;
        }

        _skills.BeginFrame(Time.frameCount);
        ApplyDamageInCircle(center, radius, damage);
        _skills.Resolve();
    }

    public void SetAutoTickEnabled(bool isEnabled)
    {
        _isAutoTickEnabled = isEnabled;
    }

    // v4: 런 시작 시 카메라 크기에 맞춰 계산한 광석 월드 크기. 이후 스폰되는 모든 광석 뷰에 적용된다.
    public void SetOreScale(float scale)
    {
        _oreWorldScale = scale > 0f ? scale : 0f;
        if (_oreWorldScale <= 0f)
        {
            return;
        }

        for (int i = 0; i < _activeOres.Count; i++)
        {
            _activeOres[i].View.SetWorldScale(_oreWorldScale);
        }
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

        // 맵 전체 영역을 count에 맞는 칸으로 나눠 칸마다 하나씩 배치한다(지터드 그리드).
        // 칸 수가 count보다 항상 크거나 같아서 칸이 모자라도 재시도 없이 전부 배치된다.
        ComputeGrid(count, spawnArea.width, spawnArea.height, out int cols, out int rows);
        int totalCells = cols * rows;
        // 칸 수가 count보다 작아지는 경우는 없지만, 혹시 모르면 남은 칸만큼만 배치하고 조용히 끝낸다.
        int placeCount = Mathf.Min(count, totalCells);
        PrepareCellIndices(totalCells, placeCount);

        float cellWidth = spawnArea.width / cols;
        float cellHeight = spawnArea.height / rows;
        float jitterRatio = _config != null ? _config.SpawnJitterRatio : 0f;

        int spawned = 0;
        for (int i = 0; i < placeCount; i++)
        {
            OreDataSO data = SelectOre(totalWeight);
            Vector2 position = GetJitteredCellPosition(_cellIndices[i], cols, spawnArea, cellWidth, cellHeight, jitterRatio);
            if (SpawnOre(data, position) == null)
            {
                break;
            }

            spawned++;
        }

        return spawned;
    }

    // 희귀 광석처럼 한 마리만 추가로 놓을 때, 일반 광석과 겹치지 않도록 가장 덜 붐비는 칸 중앙을 고른다.
    public Vector2 FindOpenPosition(Rect spawnArea)
    {
        float jitterRatio = _config != null ? _config.SpawnJitterRatio : 0f;
        int count = Mathf.Max(1, _activeOres.Count + 1);
        ComputeGrid(count, spawnArea.width, spawnArea.height, out int cols, out int rows);
        float cellWidth = spawnArea.width / cols;
        float cellHeight = spawnArea.height / rows;
        int totalCells = cols * rows;

        // 각 칸 중앙에서 가장 가까운 광석까지의 거리가 가장 먼 칸을 고른다. 같은 거리면 균등한 확률로 다시 고른다.
        int bestCell = 0;
        float bestDistanceSqr = -1f;
        int bestTies = 0;
        for (int cell = 0; cell < totalCells; cell++)
        {
            Vector2 center = GetCellCenter(cell, cols, spawnArea, cellWidth, cellHeight);
            float nearestSqr = float.MaxValue;
            for (int i = 0; i < _activeOres.Count; i++)
            {
                float sqr = (_activeOres[i].Ore.Position - center).sqrMagnitude;
                if (sqr < nearestSqr)
                {
                    nearestSqr = sqr;
                }
            }

            if (nearestSqr > bestDistanceSqr)
            {
                bestDistanceSqr = nearestSqr;
                bestCell = cell;
                bestTies = 1;
            }
            else if (nearestSqr == bestDistanceSqr)
            {
                bestTies++;
                if (Random.Range(0, bestTies) == 0)
                {
                    bestCell = cell;
                }
            }
        }

        return GetJitteredCellPosition(bestCell, cols, spawnArea, cellWidth, cellHeight, jitterRatio);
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
        if (_oreWorldScale > 0f)
        {
            view.SetWorldScale(_oreWorldScale);
        }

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

    public int ApplyDamageInCircle(Vector2 center, float radius, int damage, int maxTargets = int.MaxValue,
        float beamHalfWidth = 0f, OreInstance only = null)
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
            int count = Mathf.Min(maxTargets, _queryBuffer.Count);
            for (int i = 0; i < count; i++)
            {
                // 파편은 필요한 수만 가까운 순으로 앞에 옮긴다. 전체 정렬이나 별도 목록은 필요 없다.
                if (count < _queryBuffer.Count)
                {
                    int nearest = i;
                    for (int j = i + 1; j < _queryBuffer.Count; j++)
                    {
                        if ((_queryBuffer[j].Position - center).sqrMagnitude < (_queryBuffer[nearest].Position - center).sqrMagnitude)
                        {
                            nearest = j;
                        }
                    }
                    (_queryBuffer[i], _queryBuffer[nearest]) = (_queryBuffer[nearest], _queryBuffer[i]);
                }

                OreInstance ore = _queryBuffer[i];
                if ((only != null && ore != only) || (beamHalfWidth > 0f && Mathf.Abs(ore.Position.y - center.y) > beamHalfWidth))
                {
                    continue;
                }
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

                _skills.OnHit(ore);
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

    public OreInstance FindNextTarget(Vector2 center, float radius, List<OreInstance> visited)
    {
        _grid.QueryCircle(center, radius, _queryBuffer);
        OreInstance best = null;
        float closest = float.MaxValue;
        foreach (OreInstance ore in _queryBuffer)
        {
            float distance = (ore.Position - center).sqrMagnitude;
            if (distance < closest && !visited.Contains(ore))
            {
                closest = distance;
                best = ore;
            }
        }
        return best;
    }

    public Vector2 RandomOrePosition()
    {
        return _activeOres[Random.Range(0, ActiveOreCount)].Ore.Position;
    }

    public Vector2 FindDenseCenter(float radius)
    {
        // 모든 광석을 중심으로 다시 조회하는 대신 판 전체에서 최대 16개 후보를 고르게 뽑는다.
        int samples = Mathf.Min(16, ActiveOreCount);
        int highest = 0;
        Vector2 best = default;
        for (int i = 0; i < samples; i++)
        {
            Vector2 center = _activeOres[i * ActiveOreCount / samples].Ore.Position;
            int count = _grid.QueryCircle(center, radius, _queryBuffer);
            if (count > highest)
            {
                highest = count;
                best = center;
            }
        }
        return best;
    }

    public void ClearOres()
    {
        _skills?.Clear();
        if (_skillFx != null)
        {
            _skillFx.Clear();
        }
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
        _cellIndices.Clear();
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

        if (_skillFx != null)
        {
            _skillFx.Tick(deltaTime);
        }

        // 피해로 활성 목록이 바뀔 수 있어 하이라이트 순회가 끝난 뒤에만 실행한다.
        if (_isAutoTickEnabled)
        {
            _skills.BeginFrame(Time.frameCount);
            _skills.Tick(deltaTime);
        }
    }

    private void OnDestroy()
    {
        _isAutoTickEnabled = false;
        DisconnectSkills();
        OreBroken = null;
        ClearOres();
        _pool = null;
        _config = null;
        _grid = null;
    }

    // 맵 전체를 count개 광석이 고르게 퍼질 cols×rows 칸으로 나눈다.
    // 빈 칸 낭비가 적고 칸 모양이 정사각형에 가까운 조합을 고른다(예: 4개 → 2×2, 1,000개 → 40×25).
    private static void ComputeGrid(int count, float width, float height, out int cols, out int rows)
    {
        float areaAspect = Mathf.Max(0.0001f, width) / Mathf.Max(0.0001f, height);
        cols = 1;
        rows = count;
        float bestScore = float.MaxValue;
        for (int candidateCols = 1; candidateCols <= count; candidateCols++)
        {
            int candidateRows = (count + candidateCols - 1) / candidateCols;
            int totalCells = candidateCols * candidateRows;
            float waste = (totalCells - count) / (float)count;
            float cellAspect = areaAspect * candidateRows / candidateCols;
            float score = waste + Mathf.Abs(Mathf.Log(cellAspect)) * 0.5f;
            if (score < bestScore)
            {
                bestScore = score;
                cols = candidateCols;
                rows = candidateRows;
            }
        }
    }

    // 칸이 count보다 많으면 칸 번호를 섞어 앞쪽 count개만 쓴다.
    // 전체를 섞지 않고 앞쪽 count개만 뽑는 부분 Fisher-Yates라 O(count)이고, 한쪽 줄만 비는 현상을 막는다.
    private void PrepareCellIndices(int totalCells, int placeCount)
    {
        _cellIndices.Clear();
        for (int i = 0; i < totalCells; i++)
        {
            _cellIndices.Add(i);
        }

        for (int i = 0; i < placeCount; i++)
        {
            int j = Random.Range(i, totalCells);
            (_cellIndices[i], _cellIndices[j]) = (_cellIndices[j], _cellIndices[i]);
        }
    }

    private static Vector2 GetJitteredCellPosition(int cellIndex, int cols, Rect spawnArea, float cellWidth,
        float cellHeight, float jitterRatio)
    {
        Vector2 center = GetCellCenter(cellIndex, cols, spawnArea, cellWidth, cellHeight);
        // jitterRatio가 0.45 이하이므로 흔들림이 자기 칸 안에 머물러 이웃 칸 광석과 겹치지 않는다.
        float offsetX = Random.Range(-1f, 1f) * cellWidth * jitterRatio;
        float offsetY = Random.Range(-1f, 1f) * cellHeight * jitterRatio;
        return new Vector2(center.x + offsetX, center.y + offsetY);
    }

    private static Vector2 GetCellCenter(int cellIndex, int cols, Rect spawnArea, float cellWidth, float cellHeight)
    {
        int col = cellIndex % cols;
        int row = cellIndex / cols;
        return new Vector2(
            spawnArea.xMin + (col + 0.5f) * cellWidth,
            spawnArea.yMin + (row + 0.5f) * cellHeight);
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
