using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public enum GameFlowState
{
    Hub,
    Running,
    Result,
    PausedForEvent,
    // v4: HUD 일시정지 팝업으로 멈춘 상태. Update가 타이머를 줄이지 않고 주기 발동·커서도 꺼진다.
    Paused
}

// 한 런의 정산 결과. ResultPopupView 표시와 런 종료 시 저장(GameBootstrap)에서 그대로 소비한다.
[Serializable]
public struct RunResult
{
    public int oresBroken;
    // v4: 골드 대신 이번 런에서 보유 원석이 늘어난 수.
    public int oresCollected;
    public int oreXp;
    public int clearBonusXp;
    public bool isBoardCleared;
}

/// <summary>
/// 10초 런의 상태(Hub/Running/Result/PausedForEvent), 타이머, 한 판 고정 판 완주 판정,
/// 오토 런(판 초기화 + 타이머 리셋 후 다음 런 자동 시작)을 한 곳에서 관리한다.
/// 오토 런은 자동 채굴이 아니라 판 초기화와 자동 시작만 뜻한다.
/// </summary>
// 종료 프레임에도 커서·연쇄 스킬의 파쇄에 따른 일시정지를 타이머 정산보다 먼저 반영한다.
[DefaultExecutionOrder(100)]
public sealed class GameFlowController : MonoBehaviour
{
    private const float ReferenceOrthoSize = 5.4f;
    private const string MissingReferenceMessage =
        "GameFlowController에 설정, 시뮬레이션, 커서, 지갑, 성장·강화 서비스와 광석 테이블을 모두 연결하세요.";

    [Header("Mine Camera")]
    [SerializeField] private Camera _miningCamera;
    [SerializeField] private SpriteRenderer _mineFloor;

    private MineConfigSO _config;
    private OreSimulationManager _simulation;
    private MiningCursorController _cursor;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private OreDataSO[] _oreTable;
    private UpgradeService _upgrades;
    private RareEventController _rareEventController;
    private MineZoneSO[] _zones;
    private SaveData _saveData;
    private string _selectedZoneId;
    private Camera _camera;
    private float _baseOrthoSize;
    private Vector2 _floorViewSize;

    private int _oresBroken;
    private int _oreXp;
    private float _clearBonusXpMultiplier;
    private int _oreTotalAtRunStart;
    private string _pendingRevealZoneId = "";
    private int _lastDisplayedSeconds = -1;
    private bool _pendingBoardClear;
    private bool _isAutoRunRestart;

    public GameFlowState State { get; private set; } = GameFlowState.Hub;
    public bool IsAutoRunEnabled { get; private set; }
    public float RemainingTime { get; private set; }
    public int RemainingOreCount => _simulation != null ? _simulation.ActiveOreCount : 0;
    public int TotalOreCount { get; private set; }
    public RunResult LastRunResult { get; private set; }
    public IReadOnlyList<MineZoneSO> Zones => _zones ?? Array.Empty<MineZoneSO>();
    public MineZoneSO SelectedZone => FindZone(_selectedZoneId);
    // 동시 스폰 수 상한(설정값). 허브 연구소 문구가 같은 상한을 보여 준다.
    public int StatsOreCap => _config != null ? _config.MaxOreCount : 0;
    public int BaseOreCount => _config != null ? _config.DefaultOreCount : 0;

    public event Action<GameFlowState> StateChanged;
    public event Action<int> RunTimerTicked;
    public event Action<int, int> BoardCountChanged;
    public event Action<bool> AutoRunChanged;
    public event Action<RunResult> RunEnded;
    public event Action ZoneSelectionChanged;
    // v4: 연구소에서 광산을 해금했을 때 캐러셀이 그 광산으로 이동하며 연출을 재생하도록 알린다.
    public event Action<string> ZoneRevealQueued;

    // 해금 직후 아직 캐러셀 해금 연출을 재생하지 않은 광산 ID. 연출을 소비하면 빈 문자열이 된다.
    public string PendingRevealZoneId => _pendingRevealZoneId;

    public void Initialize(MineConfigSO config, OreSimulationManager simulation, MiningCursorController cursor,
                           WalletService wallet, PlayerProgressService progress, OreDataSO[] oreTable, UpgradeService upgrades,
                           MineZoneSO[] zones = null, SaveData saveData = null, RareEventController rareEvent = null)
    {
        if (config == null || simulation == null || cursor == null || wallet == null ||
            progress == null || oreTable == null || upgrades == null)
        {
            Debug.LogError(MissingReferenceMessage, this);
            return;
        }

        // 재초기화로 OreBroken 구독이 겹치지 않게 이전 시뮬레이션에서 먼저 해제한다.
        if (_simulation != null)
        {
            _rareEventController?.OnRunEnded();
            _simulation.SetAutoTickEnabled(false);
            _simulation.OreBroken -= HandleOreBroken;
        }

        if (_upgrades != null)
        {
            _upgrades.UpgradeChanged -= HandleUpgradeChanged;
        }

        _config = config;
        _simulation = simulation;
        _cursor = cursor;
        _wallet = wallet;
        _progress = progress;
        _oreTable = oreTable;
        _upgrades = upgrades;
        _rareEventController = rareEvent;
        _camera = _miningCamera != null ? _miningCamera : Camera.main;
        if (_camera != null)
        {
            // 기준 ortho 크기는 첫 초기화 때 한 번만 기억한다. 재초기화(세이브 초기화) 때는 줌을 기준 크기로 되돌린다.
            if (_baseOrthoSize <= 0f)
            {
                _baseOrthoSize = _camera.orthographicSize;
            }
            else
            {
                _camera.orthographicSize = _baseOrthoSize;
            }
        }

        InitializeZones(zones, saveData);

        _upgrades.UpgradeChanged += HandleUpgradeChanged;
        _simulation.OreBroken += HandleOreBroken;
        _simulation.ClearOres();
        _pendingBoardClear = false;
        _pendingRevealZoneId = "";
        TotalOreCount = 0;
        RemainingTime = 0f;
        _cursor.SetMiningEnabled(false);
        _simulation.SetAutoTickEnabled(false);
        EnterHub();
    }

    private void InitializeZones(MineZoneSO[] zones, SaveData saveData)
    {
        // 이전 버전의 저장 파일에는 광산 목록이 없을 수 있다.
        _saveData = saveData ?? new SaveData();
        _saveData.unlockedZoneIds ??= new List<string>();
        _zones = zones == null ? Array.Empty<MineZoneSO>()
            : Array.FindAll(zones, zone => zone != null && !string.IsNullOrWhiteSpace(zone.ZoneId));

        MineZoneSO initial = FindZone(_saveData.selectedZoneId);
        if (initial == null)
        {
            initial = Array.Find(_zones, zone => zone.IsUnlockedByDefault);
        }

        if (initial == null && _zones.Length > 0)
        {
            initial = _zones[0];
        }

        _selectedZoneId = initial != null ? initial.ZoneId : "";
        ApplyZoneBackground(initial);
    }

    private void ApplyZoneBackground(MineZoneSO zone)
    {
        if (_camera != null && zone != null)
        {
            _camera.backgroundColor = zone.BackgroundColor;
        }

        if (_mineFloor != null)
        {
            _mineFloor.sprite = zone != null ? zone.FloorSprite : null;
            _mineFloor.enabled = _mineFloor.sprite != null;
            _floorViewSize = Vector2.zero;
            FitMineFloor();
        }
    }

    private void FitMineFloor()
    {
        if (_mineFloor == null || !_mineFloor.enabled || _camera == null || !_camera.orthographic)
        {
            return;
        }

        float height = _camera.orthographicSize * 2f;
        Vector2 viewSize = new Vector2(height * _camera.aspect, height);
        if (_floorViewSize == viewSize)
        {
            return;
        }

        if (_mineFloor.sprite == null)
        {
            return;
        }

        // 화면을 채우도록 등비 확대하고, 가장자리의 픽셀 반올림 오차도 덮는다.
        Vector2 size = _mineFloor.sprite.bounds.size;
        float scale = Mathf.Max(viewSize.x / size.x, viewSize.y / size.y) * 1.002f;
        _mineFloor.transform.localScale = new Vector3(scale, scale, 1f);
        _floorViewSize = viewSize;
    }

    private MineZoneSO FindZone(string zoneId)
    {
        for (int i = 0; i < Zones.Count; i++)
        {
            MineZoneSO zone = _zones[i];
            if (zone != null && zone.ZoneId == zoneId)
            {
                return zone;
            }
        }

        return null;
    }

    public bool IsZoneUnlocked(string zoneId)
    {
        MineZoneSO zone = FindZone(zoneId);
        return zone != null && (zone.IsUnlockedByDefault || _saveData.unlockedZoneIds.Contains(zoneId));
    }

    // v4 순차 해금: 광산 목록 순서에서 아직 잠긴 첫 광산 = 항상 "바로 다음 잠긴 광산 1개"만 돌려준다.
    public MineZoneSO GetNextLockedZone()
    {
        for (int i = 0; i < Zones.Count; i++)
        {
            MineZoneSO zone = _zones[i];
            if (zone == null)
            {
                continue;
            }

            if (zone.IsUnlockedByDefault || _saveData.unlockedZoneIds.Contains(zone.ZoneId))
            {
                continue;
            }

            return zone;
        }

        return null;
    }

    // 해금 비용 검증 기준: 광산 순서상 바로 이전 광산의 일반 원석만 쓴다.
    private MineZoneSO GetPreviousZone(MineZoneSO zone)
    {
        if (zone == null)
        {
            return null;
        }

        for (int i = 1; i < Zones.Count; i++)
        {
            if (_zones[i] == zone)
            {
                return _zones[i - 1];
            }
        }

        return null;
    }

    // v4: 확인 팝업 없이 한 번 호출로 바로 다음 잠긴 광산만 원석으로 즉시 해금한다.
    // 해금되면 ZoneUnlockedPendingReveal에 광산 ID를 세워 두어, 연구소를 닫을 때 캐러셀이 그 광산으로 이동·연출한다.
    public bool TryUnlockZone(string zoneId)
    {
        MineZoneSO zone = FindZone(zoneId);
        if (State != GameFlowState.Hub || zone == null || IsZoneUnlocked(zoneId))
        {
            return false;
        }

        // 순차 해금: 지금 풀 수 있는 광산은 바로 다음 잠긴 광산 1개뿐이다.
        if (GetNextLockedZone() != zone)
        {
            return false;
        }

        IReadOnlyList<OreCostEntry> cost = zone.UnlockOreCost;
        MineZoneSO previousZone = GetPreviousZone(zone);
        if (!OreCostRules.IsValid(cost, previousZone, out _) || !_wallet.TrySpendOres(cost))
        {
            return false;
        }

        _saveData.unlockedZoneIds.Add(zoneId);
        ZoneUnlockedPendingReveal(zoneId);
        // 선택 이벤트에서 차감된 원석, 해금 목록, 선택 ID를 함께 저장한다.
        return TrySelectZone(zoneId);
    }

    // 해금 연출 대기 플래그. 연구소를 닫은 뒤 캐러셀이 이 광산으로 스르륵 이동하며 해금 연출을 재생한다.
    public void ZoneUnlockedPendingReveal(string zoneId)
    {
        _pendingRevealZoneId = zoneId ?? "";
        if (!string.IsNullOrEmpty(_pendingRevealZoneId))
        {
            ZoneRevealQueued?.Invoke(_pendingRevealZoneId);
        }
    }

    // 대기 중인 해금 연출 광산 ID를 돌려주고 플래그를 비운다.
    public string ConsumePendingRevealZoneId()
    {
        string zoneId = _pendingRevealZoneId;
        _pendingRevealZoneId = "";
        return zoneId;
    }

    public bool TrySelectZone(string zoneId)
    {
        if (State != GameFlowState.Hub || !IsZoneUnlocked(zoneId))
        {
            return false;
        }

        _selectedZoneId = zoneId;
        _saveData.selectedZoneId = zoneId;
        ApplyZoneBackground(FindZone(zoneId));
        ZoneSelectionChanged?.Invoke();
        return true;
    }

    private void EnterHub()
    {
        State = GameFlowState.Hub;
        RefreshHubCameraZoom();
        StateChanged?.Invoke(GameFlowState.Hub);
    }

    private void HandleUpgradeChanged()
    {
        RefreshHubCameraZoom();
    }

    private void RefreshHubCameraZoom()
    {
        if (State != GameFlowState.Hub || _camera == null || !_camera.orthographic || _upgrades == null || _config == null)
        {
            return;
        }

        // 맵 확장·스폰 수에 맞춰 허브(런 사이)에서만 카메라를 줌아웃한다. 플레이 중 카메라는 고정이다.
        float desired = ComputeRequiredOrthoSize(_upgrades.GetEffectiveStats());
        if (!Mathf.Approximately(_camera.orthographicSize, desired))
        {
            _camera.orthographicSize = desired;
        }
    }

    // 스폰 수를 겹치지 않게 담고 맵 너비 확장을 반영하기 위해 필요한 카메라 orthographic size.
    private float ComputeRequiredOrthoSize(EffectiveStats stats)
    {
        float aspect = _camera != null ? _camera.aspect : 16f / 9f;
        float expansionWidth = Mathf.Max(0f, stats.SpawnAreaWidth - _config.SpawnAreaWidth);
        return SpawnAreaCalculator.GetRequiredOrthoSize(_baseOrthoSize, aspect, _config, stats.SpawnCount, expansionWidth);
    }

    // 현재 카메라 가시 영역에서 여백·HUD 클리어런스를 뺀 실제 스폰 사각형. 카메라가 없으면 설정값으로 대체한다.
    private Rect ComputeSpawnArea(EffectiveStats stats)
    {
        if (_camera != null && _camera.orthographic)
        {
            Vector3 cameraPosition = _camera.transform.position;
            return SpawnAreaCalculator.GetSpawnArea(new Vector2(cameraPosition.x, cameraPosition.y),
                _camera.orthographicSize, _camera.aspect, _config);
        }

        float width = Mathf.Max(1f, stats.SpawnAreaWidth);
        float height = Mathf.Max(1f, stats.SpawnAreaHeight);
        return new Rect(-width * 0.5f, -height * 0.5f, width, height);
    }

    // Hub·Result에서 시작하거나, 오토 런 재시작으로 EndRun 내부에서만 다시 불린다.
    public void StartRun()
    {
        if (_config == null || (State != GameFlowState.Hub && State != GameFlowState.Result && !_isAutoRunRestart))
        {
            return;
        }

        _rareEventController?.OnRunEnded();
        _simulation.ClearOres();
        // 오토 런도 같은 진입점을 거쳐 판마다 최신 강화 수치를 한 번만 계산한다.
        EffectiveStats stats = _upgrades.GetEffectiveStats();
        _wallet.SetValueMultiplier(stats.ValueMultiplier);
        // 런 시작 직전에 맵 크기에 맞춰 카메라를 맞춘 뒤(플레이 중에는 고정), 현재 가시 영역에서 스폰 영역을 뺀다.
        float orthoSize = _baseOrthoSize > 0f ? _baseOrthoSize : ReferenceOrthoSize;
        if (_camera != null && _camera.orthographic)
        {
            orthoSize = ComputeRequiredOrthoSize(stats);
            _camera.orthographicSize = orthoSize;
        }
        // 화면이 넓어져도 채굴 면적만 줌 배율에 비례하게 한다. 링과 판정은 같은 값을 쓴다.
        stats.MiningRadius *= Mathf.Pow(orthoSize / ReferenceOrthoSize, 0.5f);
        _cursor.ApplyStats(stats.MiningRadius, stats.TickDamage, stats.TickInterval, stats.CritChance, stats.PickaxeSprite,
            stats.CritDamageMultiplier, stats.FinalDamageMultiplier);

        // v4: 카메라 크기에 맞춰 광석 월드 크기를 다시 계산한다(초반 큰 돌 · 수량이 늘어도 최소 가독 크기 유지).
        float oreScale = SpawnAreaCalculator.GetOreWorldScale(orthoSize, _config);
        _simulation.SetOreScale(oreScale);

        Rect area = ComputeSpawnArea(stats);
        stats.SpawnAreaWidth = area.width;
        stats.SpawnAreaHeight = area.height;
        MineZoneSO zone = SelectedZone;
        ApplyZoneBackground(zone);
        IReadOnlyList<OreDataSO> table = zone != null && zone.RegularOres.Count > 0
            ? zone.RegularOres
            : _oreTable;
        // 희귀 광석이 뽑힌 판에서도 총량 상한을 넘지 않도록 마지막 한 칸을 먼저 비워 둔다.
        OreDataSO rare = RollRareOre(zone, stats);
        int regularCount = Mathf.Min(stats.SpawnCount, StatsOreCap - (rare != null ? 1 : 0));
        int spawned = _simulation.SpawnOres(table, regularCount, area);
        if (spawned == 0 && (regularCount > 0 || rare == null))
        {
            Debug.LogError("Ore Table에 가중치가 양수인 일반 광석이 필요합니다.", this);
            EnterHub();
            return;
        }

        _simulation.BeginSkills(stats, area);
        _simulation.SetAutoTickEnabled(true);
        TotalOreCount = spawned;
        _oresBroken = 0;
        _oreXp = 0;
        _clearBonusXpMultiplier = stats.ClearBonusXpMultiplier;
        _oreTotalAtRunStart = _wallet.GetTotalOreAmount();
        _pendingBoardClear = false;

        RemainingTime = stats.RunDurationSeconds;
        _lastDisplayedSeconds = -1;
        State = GameFlowState.Running;
        _cursor.SetMiningEnabled(true);
        BoardCountChanged?.Invoke(spawned, spawned);
        StateChanged?.Invoke(GameFlowState.Running);
        if (State != GameFlowState.Running)
        {
            return;
        }

        if (rare != null)
        {
            SpawnRareOre(rare, area, oreScale, orthoSize * 2f);
        }

        // HUD가 런 시작 직후 남은 초를 바로 보여 주도록 표시용 초를 1회 강제로 발행한다.
        int initialSeconds = Mathf.CeilToInt(RemainingTime);
        _lastDisplayedSeconds = initialSeconds;
        RunTimerTicked?.Invoke(initialSeconds);
    }

    private OreDataSO RollRareOre(MineZoneSO zone, EffectiveStats stats)
    {
        if (_rareEventController == null || !_rareEventController.isActiveAndEnabled ||
            zone == null || zone.RareEventOres.Count == 0)
        {
            return null;
        }

        float chance = Mathf.Clamp01((_config.RareOreEventChancePerRun + stats.Luck) * (1f + stats.RareDetectionBonus));
        if (chance <= 0f || (chance < 1f && Random.value >= chance))
        {
            return null;
        }

        return PickRareOre(zone.RareEventOres);
    }

    private void SpawnRareOre(OreDataSO data, Rect area, float oreScale, float viewHeight)
    {
        // 희귀 광석은 일반 광석과 겹치지 않도록 가장 덜 붐비는 지터드 칸 중앙에 놓는다.
        Vector2 position = _simulation.FindOpenPosition(area);
        OreInstance ore = _simulation.SpawnOre(data, position);
        if (ore == null)
        {
            return;
        }

        TotalOreCount++;
        _rareEventController.BeginTelegraph(ore, oreScale, viewHeight);
        BoardCountChanged?.Invoke(_simulation.ActiveOreCount, TotalOreCount);
    }

    private static OreDataSO PickRareOre(IReadOnlyList<OreDataSO> ores)
    {
        // 유효 후보가 n개째일 때 1/n 확률로 교체하면 임시 목록 없이 균등하게 하나를 뽑는다.
        OreDataSO selected = null;
        int count = 0;
        for (int i = 0; i < ores.Count; i++)
        {
            OreDataSO data = ores[i];
            if (data == null || !data.IsRareEvent)
            {
                continue;
            }

            count++;
            if (Random.Range(0, count) == 0)
            {
                selected = data;
            }
        }

        return selected;
    }

    public void SetAutoRunEnabled(bool isEnabled)
    {
        if (IsAutoRunEnabled == isEnabled)
        {
            return;
        }

        // 토글 자체는 진행 중인 런을 방해하지 않고, 런 종료 시점에만 적용된다.
        IsAutoRunEnabled = isEnabled;
        AutoRunChanged?.Invoke(isEnabled);
    }

    // v4 HUD 일시정지 팝업 [이어하기] 전 단계: 런 타이머·주기 발동·커서 채굴을 멈추고 Paused 상태로 둔다.
    public void RequestPause()
    {
        if (State != GameFlowState.Running)
        {
            return;
        }

        State = GameFlowState.Paused;
        _simulation.SetAutoTickEnabled(false);
        _cursor.SetMiningEnabled(false);
        StateChanged?.Invoke(State);
    }

    // 일시정지 팝업 [이어하기]: 남은 시간 그대로 런을 계속한다.
    public void RequestResume()
    {
        if (State != GameFlowState.Paused)
        {
            return;
        }

        State = GameFlowState.Running;
        _simulation.SetAutoTickEnabled(true);
        _cursor.SetMiningEnabled(true);
        StateChanged?.Invoke(State);
    }

    // 일시정지 팝업 [재도전]: 현재 광산·오토 런 설정을 유지한 채 판을 초기화하고 타이머를 리셋해 바로 다시 시작한다.
    public void RequestRestartRun()
    {
        if (State != GameFlowState.Running && State != GameFlowState.Paused)
        {
            return;
        }

        _rareEventController?.OnRunEnded();
        _simulation.SetAutoTickEnabled(false);
        _simulation.ClearOres();
        _cursor.SetMiningEnabled(false);
        // StartRun의 상태 검사(Hub/Result 전용)를 오토 런 재시작과 같은 경로로 통과한다.
        _isAutoRunRestart = true;
        StartRun();
        _isAutoRunRestart = false;
    }

    // HUD 일시정지 팝업 [광산 나가기] — 진행 중인 런을 지금 끝내고 결과/요약으로 간다.
    public void RequestLeaveMine()
    {
        if (State != GameFlowState.Running && State != GameFlowState.Paused)
        {
            return;
        }

        // 오토 런 중이어도 [광산 나가기]는 결과 팝업으로 나와야 하므로 먼저 끈다.
        SetAutoRunEnabled(false);
        EndRun(false);
    }

    public void RequestGoToHub()
    {
        if (State != GameFlowState.Result)
        {
            return;
        }

        EnterHub();
    }

    public void RequestRunAgain()
    {
        if (State != GameFlowState.Result)
        {
            return;
        }

        StartRun();
    }

    public void RequestAutoRun()
    {
        if (State != GameFlowState.Result)
        {
            return;
        }

        SetAutoRunEnabled(true);
        StartRun();
    }

    // Week 3 희귀 광석 클로즈업 훅. 일시정지 중에는 Update()가 돌지 않아 타이머와 완주 처리가 보류된다.
    public void SetPausedForRareEvent(bool isPaused)
    {
        if (_config == null)
        {
            return;
        }

        if (isPaused)
        {
            if (State != GameFlowState.Running)
            {
                return;
            }

            State = GameFlowState.PausedForEvent;
            _simulation.SetAutoTickEnabled(false);
            _cursor.SetMiningEnabled(false);
            StateChanged?.Invoke(State);
            return;
        }

        if (State != GameFlowState.PausedForEvent)
        {
            return;
        }

        State = GameFlowState.Running;
        _simulation.SetAutoTickEnabled(true);
        _cursor.SetMiningEnabled(true);
        StateChanged?.Invoke(State);
    }

    private void Update()
    {
        // 일시정지·결과 화면에서도 화면 비율이나 줌이 바뀔 수 있다.
        FitMineFloor();
        if (State != GameFlowState.Running)
        {
            return;
        }

        if (_pendingBoardClear)
        {
            EndRun(true);
            return;
        }

        RemainingTime -= Time.deltaTime;
        if (RemainingTime <= 0f)
        {
            RemainingTime = 0f;
            PublishDisplayedSeconds(0);
            if (State == GameFlowState.Running && !_pendingBoardClear)
            {
                EndRun(false);
            }
            return;
        }

        // 표시용 정수 초가 바뀔 때만 발행한다 (10초 런이면 초당 1회, 매 프레임 발행 금지).
        PublishDisplayedSeconds(Mathf.CeilToInt(RemainingTime));
    }

    private void PublishDisplayedSeconds(int seconds)
    {
        if (_lastDisplayedSeconds == seconds)
        {
            return;
        }

        _lastDisplayedSeconds = seconds;
        RunTimerTicked?.Invoke(seconds);
    }

    private void HandleOreBroken(OreInstance ore)
    {
        if (State != GameFlowState.Running)
        {
            return;
        }

        _oresBroken++;
        // XP 적립은 PlayerProgressService가 OreCollected에서 이미 한다. 여기서는 완주 보너스 계산용 합계만 센다.
        _oreXp += _config.BaseXpPerOre;

        if (_simulation.ActiveOreCount == 0)
        {
            // OreBroken은 ApplyDamageInCircle이 활성 목록을 순회하는 도중에 발생한다.
            // 여기서 바로 ClearOres()/SpawnOres()를 부르면 순회 중인 버퍼가 바뀌므로 다음 Update()에서 처리한다.
            _pendingBoardClear = true;
        }

        BoardCountChanged?.Invoke(_simulation.ActiveOreCount, TotalOreCount);
        if (ore.IsRareEvent && _rareEventController != null && _rareEventController.IsTracking(ore))
        {
            _rareEventController.BeginCloseUp(ore);
        }
    }

    private void EndRun(bool isBoardCleared)
    {
        if (State != GameFlowState.Running && State != GameFlowState.PausedForEvent && State != GameFlowState.Paused)
        {
            return;
        }

        int clearBonusXp = isBoardCleared ? _progress.AddClearBonusXp(_oreXp, _clearBonusXpMultiplier) : 0;
        var result = new RunResult
        {
            oresBroken = _oresBroken,
            oresCollected = Mathf.Max(0, _wallet.GetTotalOreAmount() - _oreTotalAtRunStart),
            oreXp = _oreXp,
            clearBonusXp = clearBonusXp,
            isBoardCleared = isBoardCleared
        };
        LastRunResult = result;
        _pendingBoardClear = false;

        _rareEventController?.OnRunEnded();
        _simulation.SetAutoTickEnabled(false);
        _simulation.ClearOres();
        _cursor.SetMiningEnabled(false);

        RunEnded?.Invoke(result);

        if (IsAutoRunEnabled)
        {
            // 결과 화면을 거치지 않고 판 초기화 + 타이머 리셋으로 다음 런을 바로 이어 간다.
            _isAutoRunRestart = true;
            StartRun();
            _isAutoRunRestart = false;
            return;
        }

        State = GameFlowState.Result;
        BoardCountChanged?.Invoke(0, TotalOreCount);
        StateChanged?.Invoke(GameFlowState.Result);
    }

    private void OnDestroy()
    {
        _rareEventController?.OnRunEnded();
        if (_upgrades != null)
        {
            _upgrades.UpgradeChanged -= HandleUpgradeChanged;
        }

        if (_simulation != null)
        {
            _simulation.OreBroken -= HandleOreBroken;
        }
    }
}
