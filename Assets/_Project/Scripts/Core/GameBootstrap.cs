using UnityEngine;

public sealed class GameBootstrap : MonoBehaviour
{
    [Header("Mining")]
    [SerializeField] private MineConfigSO _config;
    [SerializeField] private OreDataSO[] _oreTable;

    [Header("Ore Pool")]
    [SerializeField] private OreView _orePrefab;
    [SerializeField] private Transform _oreRoot;

    [Header("Scene References")]
    [SerializeField] private OreSimulationManager _simulation;
    [SerializeField] private MiningCursorController _cursor;
    [SerializeField] private OrePickupService _pickupService;
    [SerializeField] private Transform _bagTarget;

    [Header("Flow & UI")]
    [SerializeField] private GameFlowController _flow;
    [SerializeField] private HudView _hudView;
    [SerializeField] private ResultPopupView _resultPopupView;

    private JsonSaveService _saveService;
    private SaveData _saveData;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private SettingsService _settings;
    private OrePoolService _pool;
    private HudPresenter _hudPresenter;

    private void Start()
    {
        if (_config == null || _oreTable == null || _oreTable.Length == 0 ||
            _orePrefab == null || _oreRoot == null || _simulation == null ||
            _cursor == null || _pickupService == null ||
            _flow == null || _hudView == null || _resultPopupView == null)
        {
            Debug.LogError("GameBootstrap의 설정, 광석 테이블, 씬 참조와 Flow/UI 참조를 확인하세요.", this);
            return;
        }

        _saveService = new JsonSaveService();
        _saveData = _saveService.Load();
        _wallet = new WalletService(_saveData);
        _progress = new PlayerProgressService(_config, _saveData);
        _settings = new SettingsService(_saveData);

        _pool = new OrePoolService(_orePrefab, _oreRoot, _config.DefaultOreCount, 0);
        _simulation.Initialize(_config, _pool);

        _cursor.Initialize(_config, _simulation, _settings.IsTouchOffsetEnabled);
        // 가방 위치는 연출에만 필요하므로 연결하지 않아도 적립 구독까지 진행한다.
        _pickupService.Initialize(_simulation, _bagTarget);
        _wallet.Initialize(_pickupService);
        _progress.Initialize(_pickupService);
        _settings.Initialize(_cursor);

        // 스폰은 GameFlowController가 MineConfigSO의 스폰 영역으로 직접 한다.
        _flow.Initialize(_config, _simulation, _cursor, _wallet, _progress, _oreTable);

        _hudPresenter = new HudPresenter();
        _hudPresenter.Initialize(_hudView, _flow, _wallet, _progress, _settings);

        _resultPopupView.Initialize(_flow);

        _flow.RunEnded += HandleRunEnded;

        // MM-05에는 허브 UI가 아직 없으므로 Play 하자마자 첫 런을 시작한다.
        // MM-07에서 허브가 붙으면 [Enter Mine]이 시작을 맡고 이 호출은 조건부로 바뀐다.
        _flow.StartRun();
    }

    private void HandleRunEnded(RunResult result)
    {
        // 런이 정산될 때마다 저장해 앱이 갑자기 종료되어도 보상을 잃지 않게 한다.
        SaveAll();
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
        if (_flow != null)
        {
            _flow.RunEnded -= HandleRunEnded;
        }

        _hudPresenter?.Dispose();
        _hudPresenter = null;
        _settings?.Dispose();
        _progress?.Dispose();
        _wallet?.Dispose();
        _pool?.Dispose();
    }
}
