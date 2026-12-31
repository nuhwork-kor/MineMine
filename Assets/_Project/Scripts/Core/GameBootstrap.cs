using UnityEngine;

public sealed class GameBootstrap : MonoBehaviour
{
    [Header("Mining")]
    [SerializeField] private MineConfigSO _config;
    [SerializeField] private OreDataSO[] _oreTable;
    [SerializeField] private Rect _spawnArea = new Rect(-8.5f, -4.5f, 17f, 9f);

    [Header("Ore Pool")]
    [SerializeField] private OreView _orePrefab;
    [SerializeField] private Transform _oreRoot;

    [Header("Scene References")]
    [SerializeField] private OreSimulationManager _simulation;
    [SerializeField] private MiningCursorController _cursor;
    [SerializeField] private OrePickupService _pickupService;
    [SerializeField] private Transform _bagTarget;

    private JsonSaveService _saveService;
    private SaveData _saveData;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private SettingsService _settings;
    private OrePoolService _pool;

    private void Start()
    {
        if (_config == null || _oreTable == null || _oreTable.Length == 0 ||
            _orePrefab == null || _oreRoot == null || _simulation == null ||
            _cursor == null || _pickupService == null)
        {
            Debug.LogError("GameBootstrap의 설정, 광석 테이블과 씬 참조를 확인하세요.", this);
            return;
        }

        _saveService = new JsonSaveService();
        _saveData = _saveService.Load();
        _wallet = new WalletService(_saveData);
        _progress = new PlayerProgressService(_config, _saveData);
        _settings = new SettingsService(_saveData);

        _pool = new OrePoolService(_orePrefab, _oreRoot, _config.DefaultOreCount, 0);
        _simulation.Initialize(_config, _pool);
        if (_simulation.SpawnOres(_oreTable, _config.DefaultOreCount, _spawnArea) == 0)
        {
            Debug.LogError("Ore Table에 가중치가 양수인 일반 광석이 필요합니다.", this);
            return;
        }

        _cursor.Initialize(_config, _simulation, _settings.IsTouchOffsetEnabled);
        // 가방 위치는 연출에만 필요하므로 연결하지 않아도 적립 구독까지 진행한다.
        _pickupService.Initialize(_simulation, _bagTarget);
        _wallet.Initialize(_pickupService);
        _progress.Initialize(_pickupService);
        _settings.Initialize(_cursor);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            SaveAll();
        }
    }

    private void OnApplicationQuit()
    {
        SaveAll();
    }

    private void SaveAll()
    {
        _saveService?.Save(_saveData);
    }

    private void OnDestroy()
    {
        _settings?.Dispose();
        _progress?.Dispose();
        _wallet?.Dispose();
        _pool?.Dispose();
    }
}
