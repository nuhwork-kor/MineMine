using System;
using UnityEngine;

public sealed class GameBootstrap : MonoBehaviour
{
    [Header("Mining")]
    [SerializeField] private MineConfigSO _config;
    [SerializeField] private OreDataSO[] _oreTable;

    [Header("Zones")]
    [SerializeField] private MineZoneSO[] _zones = Array.Empty<MineZoneSO>();

    [Header("Progression Data")]
    [SerializeField] private SkillNodeSO[] _skillNodes = Array.Empty<SkillNodeSO>();
    [SerializeField] private FacilityUpgradeSO[] _facilities = Array.Empty<FacilityUpgradeSO>();

    [Header("Ore Pool")]
    [SerializeField] private OreView _orePrefab;
    [SerializeField] private Transform _oreRoot;

    [Header("Scene References")]
    [SerializeField] private OreSimulationManager _simulation;
    [SerializeField] private MiningCursorController _cursor;
    [SerializeField] private OrePickupService _pickupService;
    [SerializeField] private Transform _bagTarget;

    [Header("Week 3 Auto Miners")]
    [SerializeField] private DroneController _droneController;
    [SerializeField] private BombService _bombService;

    [Header("Rare Event (Week 3)")]
    [SerializeField] private RareEventController _rareEventController;
    [SerializeField] private RareEventView _rareEventView;

    [Header("Feedback (Week 3)")]
    [SerializeField] private AudioService _audioService;
    [SerializeField] private GameFeelService _gameFeelService;

    [Header("Flow & UI")]
    [SerializeField] private GameFlowController _flow;
    [SerializeField] private HudView _hudView;
    [SerializeField] private ResultPopupView _resultPopupView;

    [Header("Hub UI")]
    [SerializeField] private HubView _hubView;
    [SerializeField] private EncyclopediaView _encyclopediaView;

    private JsonSaveService _saveService;
    private SaveData _saveData;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private OreMasteryService _mastery;
    private UpgradeService _upgrades;
    private SettingsService _settings;
    private OrePoolService _pool;
    private HudPresenter _hudPresenter;
    private HubPresenter _hubPresenter;
    private EncyclopediaPresenter _encyclopediaPresenter;
    private RareEventPresenter _rarePresenter;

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
        _mastery = new OreMasteryService(_saveData, _wallet, _oreTable);
        _upgrades = new UpgradeService(_config, _saveData, _wallet, _progress, _mastery, _skillNodes, _facilities);
        _settings = new SettingsService(_saveData);

        _pool = new OrePoolService(_orePrefab, _oreRoot, _config.DefaultOreCount, 0);
        _simulation.Initialize(_config, _pool);
        _droneController?.Initialize(_config, _simulation);
        _bombService?.Initialize(_config, _simulation);
        _simulation.SetAutoTickers(_droneController, _bombService);

        _cursor.Initialize(_config, _simulation, _settings.IsTouchOffsetEnabled);
        // 가방 위치는 연출에만 필요하므로 연결하지 않아도 적립 구독까지 진행한다.
        _pickupService.Initialize(_simulation, _bagTarget);
        _wallet.Initialize(_pickupService);
        _progress.Initialize(_pickupService);
        // 저장된 사운드 ON/OFF 값을 한 번에 적용하고, 이후 토글 변경도 SettingsService가 AudioService에 전달한다.
        _settings.Initialize(_cursor, _audioService);
        _settings.SoundEnabledChanged += HandleSoundEnabledChanged;
        _settings.TouchOffsetEnabledChanged += HandleTouchOffsetEnabledChanged;
        _gameFeelService?.Initialize(_flow);
        _simulation.OreBroken += HandleOreBrokenFeedback;

        // 탭을 받을 화면이 없는 기존 씬에서는 클로즈업에 진입하지 않는다.
        bool hasRareEvent = _rareEventController != null && _rareEventView != null;
        if (hasRareEvent)
        {
            _rareEventController.Initialize(_config, _simulation, _flow, _wallet, _progress,
                _audioService, _gameFeelService, _oreRoot);
            _rarePresenter = new RareEventPresenter();
            _rarePresenter.Initialize(_rareEventView, _rareEventController);
        }

        _flow.Initialize(_config, _simulation, _cursor, _wallet, _progress, _oreTable, _upgrades,
            _droneController, _bombService, _zones, _saveData, hasRareEvent ? _rareEventController : null);
        _flow.ZoneSelectionChanged += SaveAll;

        _hudPresenter = new HudPresenter();
        _hudPresenter.Initialize(_hudView, _flow, _wallet, _progress, _settings);

        _resultPopupView.Initialize(_flow);

        _flow.RunEnded += HandleRunEnded;
        _mastery.MasteryLevelUp += SaveAll;
        _upgrades.UpgradeChanged += SaveAll;

        bool hasHub = _hubView != null && _encyclopediaView != null;
        if (hasHub)
        {
            _hubPresenter = new HubPresenter();
            _hubPresenter.Initialize(_hubView, _flow, _wallet, _progress, _upgrades, _settings);
            _encyclopediaPresenter = new EncyclopediaPresenter();
            _encyclopediaPresenter.Initialize(_encyclopediaView, _mastery, _flow.Zones);
        }
        else
        {
            Debug.LogWarning("Hub UI가 연결되지 않아 바로 런을 시작합니다. (MineMine → Setup Week 2 UI로 구성)", this);
            if (_hubView != null)
            {
                _hubView.SetVisible(false);
            }

            _flow.StartRun();
        }
    }

    private void HandleOreBrokenFeedback(OreInstance ore)
    {
        _audioService?.PlayBreak();
        if (ore != null)
        {
            _gameFeelService?.PlayBreak(ore.Position);
        }
    }

    private void HandleSoundEnabledChanged(bool isEnabled)
    {
        // 사운드 토글 직후 바로 저장해 앱이 갑자기 종료되어도 설정이 남게 한다.
        SaveAll();
    }

    private void HandleTouchOffsetEnabledChanged(bool isEnabled)
    {
        // 허브·HUD의 터치 오프셋 토글도 즉시 저장해 재실행 후 유지되게 한다.
        SaveAll();
    }

    private void HandleRunEnded(RunResult result)
    {
        _audioService?.StopRareLoop();
        _gameFeelService?.StopAll();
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
        if (_simulation != null)
        {
            _simulation.OreBroken -= HandleOreBrokenFeedback;
        }

        _rarePresenter?.Dispose();
        _rareEventController?.OnRunEnded();
        _gameFeelService?.StopAll();
        _audioService?.StopRareLoop();

        if (_flow != null)
        {
            _flow.RunEnded -= HandleRunEnded;
            _flow.ZoneSelectionChanged -= SaveAll;
        }

        if (_mastery != null)
        {
            _mastery.MasteryLevelUp -= SaveAll;
        }

        if (_upgrades != null)
        {
            _upgrades.UpgradeChanged -= SaveAll;
        }

        _hubPresenter?.Dispose();
        _encyclopediaPresenter?.Dispose();
        _hudPresenter?.Dispose();
        _hudPresenter = null;
        if (_settings != null)
        {
            _settings.SoundEnabledChanged -= HandleSoundEnabledChanged;
            _settings.TouchOffsetEnabledChanged -= HandleTouchOffsetEnabledChanged;
        }

        _settings?.Dispose();
        _mastery?.Dispose();
        _progress?.Dispose();
        _wallet?.Dispose();
        _pool?.Dispose();
    }
}
