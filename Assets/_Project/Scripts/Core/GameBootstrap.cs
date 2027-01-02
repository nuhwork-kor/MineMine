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
    [Tooltip("v4 곡괭이 Lv 1~30 밸런스·스프라이트·원석 비용 표. 비어 있으면 기본값 인스턴스로 시작한다.")]
    [SerializeField] private PickaxeDataSO _pickaxeData;

    [Header("Ore Pool")]
    [SerializeField] private OreView _orePrefab;
    [SerializeField] private Transform _oreRoot;

    [Header("Scene References")]
    [SerializeField] private OreSimulationManager _simulation;
    [SerializeField] private MiningCursorController _cursor;
    [SerializeField] private OrePickupService _pickupService;
    [SerializeField] private Transform _bagTarget;
    [Tooltip("v4.1: HUD 좌하단 UI 가방 아이콘(BagTarget RectTransform). 픽업이 화면 좌표 기준으로 이 아이콘에 쏙 들어간다.")]
    [SerializeField] private RectTransform _uiBagTarget;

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
    [Tooltip("v4 곡괭이 업그레이드 창(허브 PickaxePanel). 비어 있으면 PickaxePresenter가 경고만 남기고 건너뛴다.")]
    [SerializeField] private PickaxeView _pickaxeView;
    [SerializeField] private EncyclopediaView _encyclopediaView;
    [SerializeField] private SettingsView _settingsView;

    private JsonSaveService _saveService;
    private SaveData _saveData;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private OreMasteryService _mastery;
    private UpgradeService _upgrades;
    private PickaxeService _pickaxe;
    private PickaxeDataSO _runtimePickaxeData;
    private SettingsService _settings;
    private HapticsService _haptics;
    private OrePoolService _pool;
    private bool _hasRareEvent;
    private HudPresenter _hudPresenter;
    private HubPresenter _hubPresenter;
    private PickaxePresenter _pickaxePresenter;
    private EncyclopediaPresenter _encyclopediaPresenter;
    private SettingsPresenter _settingsPresenter;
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
        PickaxeDataSO pickaxeData = _pickaxeData;
        if (pickaxeData == null)
        {
            // 에디터 툴을 아직 돌리지 않은 씬에서도 기본 밸런스로 동작하게 한다(씬/에셋 수정 없음).
            pickaxeData = ScriptableObject.CreateInstance<PickaxeDataSO>();
            _runtimePickaxeData = pickaxeData;
            Debug.LogWarning("GameBootstrap._pickaxeData가 비어 있어 기본 PickaxeDataSO로 시작합니다. MineMine → Setup v4 (All-in-One)을 실행하세요.", this);
        }

        _pickaxe = new PickaxeService(pickaxeData, _zones, _wallet, _saveData);
        _upgrades = new UpgradeService(_config, _saveData, _wallet, _progress, _mastery, _pickaxe, _skillNodes, _facilities, _zones);
        _settings = new SettingsService(_saveData);

        _pool = new OrePoolService(_orePrefab, _oreRoot, _config.DefaultOreCount, 0);
        _simulation.Initialize(_config, _pool);
        _droneController?.Initialize(_config, _simulation, _wallet);
        _bombService?.Initialize(_config, _simulation);
        _simulation.SetAutoTickers(_droneController, _bombService);

        _cursor.Initialize(_config, _simulation, _settings.IsTouchOffsetEnabled);
        // 가방 위치는 연출에만 필요하므로 연결하지 않아도 적립 구독까지 진행한다.
        _pickupService.Initialize(_simulation, _bagTarget, _uiBagTarget);
        _wallet.Initialize(_pickupService);
        _progress.Initialize(_pickupService);
        _haptics = new HapticsService(_settings);
        if (_bombService != null)
        {
            _bombService.Exploded += HandleBombExploded;
        }

        _gameFeelService?.Initialize(_flow);
        _simulation.OreBroken += HandleOreBrokenFeedback;
        // 저장된 설정(터치 오프셋·사운드·볼륨·화면 흔들림)을 서비스에 한 번에 적용하고, 이후 변경도 SettingsService가 전달한다.
        _settings.Initialize(_cursor, _audioService, _gameFeelService);
        _settings.SoundEnabledChanged += HandleSettingsChanged;
        _settings.TouchOffsetEnabledChanged += HandleSettingsChanged;
        _settings.SfxVolumeChanged += HandleVolumeChanged;
        _settings.BgmVolumeChanged += HandleVolumeChanged;
        _settings.ScreenShakeEnabledChanged += HandleSettingsChanged;
        _settings.HapticsEnabledChanged += HandleSettingsChanged;

        // 탭을 받을 화면이 없는 기존 씬에서는 클로즈업에 진입하지 않는다.
        bool hasRareEvent = _rareEventController != null && _rareEventView != null;
        _hasRareEvent = hasRareEvent;
        if (hasRareEvent)
        {
            _rareEventController.Initialize(_config, _simulation, _flow, _wallet, _progress,
                _audioService, _gameFeelService, _oreRoot, _haptics);
            _rareEventController.JackpotAwarded += HandleJackpotAwarded;
            _rarePresenter = new RareEventPresenter();
            _rarePresenter.Initialize(_rareEventView, _rareEventController);
        }

        _flow.Initialize(_config, _simulation, _cursor, _wallet, _progress, _oreTable, _upgrades,
            _droneController, _bombService, _zones, _saveData, hasRareEvent ? _rareEventController : null);
        _flow.ZoneSelectionChanged += SaveAll;

        _hudPresenter = new HudPresenter();
        // 일시정지 팝업 [환경설정]이 같은 SettingsView(⚙ 팝업)를 연다.
        _hudPresenter.Initialize(_hudView, _flow, _wallet, _progress, _settings, _settingsView);

        _resultPopupView.Initialize(_flow);

        _flow.RunEnded += HandleRunEnded;
        _mastery.MasteryLevelUp += SaveAll;
        _upgrades.UpgradeChanged += SaveAll;
        _pickaxe.PickaxeChanged += SaveAll;

        bool hasHub = _hubView != null && _encyclopediaView != null;
        if (hasHub)
        {
            _hubPresenter = new HubPresenter();
            _hubPresenter.Initialize(_hubView, _flow, _wallet, _progress, _upgrades);
            _pickaxePresenter = new PickaxePresenter();
            _pickaxePresenter.Initialize(_pickaxeView, _pickaxe, _wallet, _upgrades, _hubView);
            _encyclopediaPresenter = new EncyclopediaPresenter();
            _encyclopediaPresenter.Initialize(_encyclopediaView, _mastery, _flow.Zones);
            if (_settingsView != null)
            {
                _settingsPresenter = new SettingsPresenter();
                _settingsPresenter.Initialize(_settingsView, _settings, HandleResetSaveRequested);
            }
        }
        else
        {
            Debug.LogWarning("Hub UI가 연결되지 않아 바로 런을 시작합니다. (MineMine → Setup v4 (All-in-One)으로 구성)", this);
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
            // v4: 일반 광석 1개 파쇄에는 진동(햅틱)을 울리지 않는다.
        }
    }

    // v4: 진동은 폭탄/강력 스킬이 발동될 때 이펙트·사운드와 함께만 울린다.
    private void HandleBombExploded(Vector2 position)
    {
        _gameFeelService?.PlayBreak(position);
        _audioService?.PlayImpact();
        _haptics?.PlayMedium();
    }

    private void HandleJackpotAwarded(OreDataSO ore, int bonusOre, int xp)
    {
        // 잭팟처럼 큰 순간에만 중간 강도 진동을 울린다.
        _haptics?.PlayMedium();
    }

    private void HandleSettingsChanged(bool _)
    {
        // 토글 직후 바로 저장해 앱이 갑자기 종료되어도 설정이 남게 한다.
        SaveAll();
    }

    private void HandleVolumeChanged(float _)
    {
        // 볼륨 슬라이더도 즉시 저장해 재실행 후 유지되게 한다.
        SaveAll();
    }

    // 환경설정의 2단계 확인을 마친 세이브 초기화. 서비스들이 들고 있는 SaveData 객체 참조를 유지한 채
    // 기본값으로 되돌리고, 흐름·설정·UI Presenter를 다시 맞춰 현재 화면에 즉시 반영한다.
    private void HandleResetSaveRequested()
    {
        _saveData.ResetToDefaults();
        SaveAll();
        _flow.SetAutoRunEnabled(false);
        _flow.Initialize(_config, _simulation, _cursor, _wallet, _progress, _oreTable, _upgrades,
            _droneController, _bombService, _zones, _saveData, _hasRareEvent ? _rareEventController : null);
        _settings.Reapply();
        _hudPresenter?.Initialize(_hudView, _flow, _wallet, _progress, _settings, _settingsView);
        if (_hubPresenter != null)
        {
            _hubPresenter.Initialize(_hubView, _flow, _wallet, _progress, _upgrades);
            _pickaxePresenter?.Initialize(_pickaxeView, _pickaxe, _wallet, _upgrades, _hubView);
            _encyclopediaPresenter.Initialize(_encyclopediaView, _mastery, _flow.Zones);
        }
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

        if (_bombService != null)
        {
            _bombService.Exploded -= HandleBombExploded;
        }

        _rarePresenter?.Dispose();
        if (_rareEventController != null && _hasRareEvent)
        {
            _rareEventController.JackpotAwarded -= HandleJackpotAwarded;
        }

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

        if (_pickaxe != null)
        {
            _pickaxe.PickaxeChanged -= SaveAll;
        }

        if (_runtimePickaxeData != null)
        {
            Destroy(_runtimePickaxeData);
            _runtimePickaxeData = null;
        }

        _hubPresenter?.Dispose();
        _pickaxePresenter?.Dispose();
        _encyclopediaPresenter?.Dispose();
        _settingsPresenter?.Dispose();
        _hudPresenter?.Dispose();
        _hudPresenter = null;
        if (_settings != null)
        {
            _settings.SoundEnabledChanged -= HandleSettingsChanged;
            _settings.TouchOffsetEnabledChanged -= HandleSettingsChanged;
            _settings.SfxVolumeChanged -= HandleVolumeChanged;
            _settings.BgmVolumeChanged -= HandleVolumeChanged;
            _settings.ScreenShakeEnabledChanged -= HandleSettingsChanged;
            _settings.HapticsEnabledChanged -= HandleSettingsChanged;
        }

        _settings?.Dispose();
        _mastery?.Dispose();
        _progress?.Dispose();
        _wallet?.Dispose();
        _pool?.Dispose();
    }
}
