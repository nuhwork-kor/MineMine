using System;
using UnityEngine;

public sealed class RareEventController : MonoBehaviour
{
    private enum EventState { Idle, Telegraph, CloseUp, Jackpot }

    private const float PulseSpeed = 5f;
    private const float PulseDepth = 0.15f;

    [Header("Aura (선택)")]
    [SerializeField] private SpriteRenderer _auraPrefab;
    [SerializeField] private float _auraScale = 3f;
    [SerializeField] private Color _auraColor = new Color(1f, 0.85f, 0.3f, 0.35f);

    private MineConfigSO _config;
    private GameFlowController _flow;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private AudioService _audio;
    private GameFeelService _gameFeel;
    private HapticsService _haptics;
    private SpriteRenderer _aura;
    private Sprite _fallbackSprite;
    private OreInstance _ore;
    private EventState _state;
    private float _jackpotTimer;

    public bool IsEventActive => _state == EventState.CloseUp || _state == EventState.Jackpot;
    public int CurrentStage { get; private set; }

    public event Action<OreDataSO, int> CloseUpStarted;
    public event Action<int, int> CrackStageChanged;
    public event Action<OreDataSO, int, int> JackpotAwarded;
    public event Action Closed;

    public void Initialize(MineConfigSO config, OreSimulationManager simulation, GameFlowController flow,
        WalletService wallet, PlayerProgressService progress, AudioService audio, GameFeelService gameFeel,
        Transform worldRoot, HapticsService haptics = null)
    {
        OnRunEnded();
        _config = config;
        _flow = flow;
        _wallet = wallet;
        _progress = progress;
        _audio = audio;
        _gameFeel = gameFeel;
        _haptics = haptics;

        // 한 판에 하나만 등장하므로 아우라도 하나를 준비해 모든 런에서 재사용한다.
        Transform parent = worldRoot != null ? worldRoot : transform;
        if (_aura == null)
        {
            if (_auraPrefab != null)
            {
                _aura = Instantiate(_auraPrefab, parent);
            }
            else
            {
                _aura = new GameObject("Rare Ore Aura").AddComponent<SpriteRenderer>();
                _fallbackSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f),
                    Vector2.one * 0.5f, 1f);
                _aura.sprite = _fallbackSprite;
            }
        }

        _aura.transform.SetParent(parent, false);
        _aura.sortingOrder = Mathf.Max(1, _aura.sortingOrder);
        _aura.gameObject.SetActive(false);
    }

    public bool IsTracking(OreInstance ore)
    {
        return _state == EventState.Telegraph && _ore == ore;
    }

    public void BeginTelegraph(OreInstance ore)
    {
        if (_state != EventState.Idle || ore == null || !ore.IsRareEvent || _aura == null)
        {
            return;
        }

        _ore = ore;
        _state = EventState.Telegraph;
        _aura.transform.position = ore.Position;
        _aura.transform.localScale = Vector3.one * _auraScale;
        _aura.color = _auraColor;
        _aura.gameObject.SetActive(true);
        _audio?.PlayImpact();
        _audio?.StartRareLoop();
    }

    public void BeginCloseUp(OreInstance ore)
    {
        if (!IsTracking(ore) || _flow.State != GameFlowState.Running)
        {
            return;
        }

        // 파쇄 콜백 안에서는 판에 손대지 않고 입력과 타이머만 멈춘다.
        _state = EventState.CloseUp;
        CurrentStage = 0;
        _aura.gameObject.SetActive(false);
        _audio?.StopRareLoop();
        _flow.SetPausedForRareEvent(true);
        _gameFeel?.StopAll();
        _audio?.PlayHit();
        _gameFeel?.PlayHit(ore.Position, false);
        CloseUpStarted?.Invoke(ore.Data, _config.RareEventTapCount);
    }

    public void RegisterTap()
    {
        if (_state != EventState.CloseUp)
        {
            return;
        }

        _audio?.PlayHit();
        _gameFeel?.PlayHit(_ore.Position, false);
        // v4: 진동(햅틱)은 희귀 광석 클로즈업 터치에서만 울린다(일반 광석 파쇄에서는 울리지 않는다).
        _haptics?.PlayLight();
        int totalTaps = _config.RareEventTapCount;
        if (CurrentStage + 1 >= totalTaps)
        {
            Finish();
            return;
        }

        CurrentStage++;
        CrackStageChanged?.Invoke(CurrentStage, totalTaps);
    }

    private void Finish()
    {
        // 보상 이벤트 중 재입력되거나 잭팟 표시 중 연타해도 한 번만 지급한다.
        _state = EventState.Jackpot;
        _jackpotTimer = _config.RareEventJackpotHoldSeconds;
        // v4: 골드 폐지 → 잭팟은 희귀 광석을 보유 원석에 추가로 준다.
        int bonusOre = _config.RareEventBonusOreReward;
        if (bonusOre > 0 && _ore != null && _ore.Data != null)
        {
            _wallet.AddOre(_ore.Data.Id, bonusOre);
        }

        int xp = _config.RareEventBonusXp;
        // 파쇄 XP 합계와 분리해 완주 배율이 잭팟에 다시 적용되지 않게 한다.
        _progress.AddOreXp(xp);
        _audio?.PlayJackpot();
        _gameFeel?.PlayJackpot(_ore.Position);
        JackpotAwarded?.Invoke(_ore.Data, bonusOre, xp);
    }

    private void Update()
    {
        if (_state == EventState.Telegraph)
        {
            Color color = _auraColor;
            color.a = Mathf.Clamp01(color.a + Mathf.Sin(Time.unscaledTime * PulseSpeed) * PulseDepth);
            _aura.color = color;
        }
        else if (_state == EventState.Jackpot)
        {
            _jackpotTimer -= Time.unscaledDeltaTime;
            if (_jackpotTimer <= 0f)
            {
                Close();
            }
        }
    }

    private void Close()
    {
        OnRunEnded();
        _flow.SetPausedForRareEvent(false);
    }

    public void OnRunEnded()
    {
        bool wasActive = IsEventActive;
        _state = EventState.Idle;
        _ore = null;
        CurrentStage = 0;
        _jackpotTimer = 0f;
        _audio?.StopRareLoop();
        if (_aura != null)
        {
            _aura.gameObject.SetActive(false);
        }

        if (wasActive)
        {
            Closed?.Invoke();
        }
    }

    private void OnDisable()
    {
        bool wasActive = IsEventActive;
        OnRunEnded();
        // 플레이 중 컨트롤러만 꺼져도 오버레이 없이 런이 멈춘 채 남지 않게 한다.
        if (wasActive && _flow != null && _flow.isActiveAndEnabled)
        {
            _flow.SetPausedForRareEvent(false);
        }
    }

    private void OnDestroy()
    {
        OnRunEnded();
        if (_aura != null)
        {
            Destroy(_aura.gameObject);
        }

        if (_fallbackSprite != null)
        {
            Destroy(_fallbackSprite);
        }
    }
}
