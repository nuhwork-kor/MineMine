using System;
using UnityEngine;

public sealed class RareEventController : MonoBehaviour
{
    private enum EventState { Idle, Telegraph, CloseUp, Jackpot }

    private const float PulseSpeed = 5f;
    private const float MinAuraScreenFraction = 0.09f;
    private const int HaloSize = 128;

    [Header("Aura")]
    [SerializeField] private Material _haloMaterial;
    [Tooltip("광석 뒤에 겹치는 선택형 장식. 후광은 프리팹 없이도 표시한다.")]
    [SerializeField] private SpriteRenderer _auraPrefab;
    [Tooltip("광석 크기 대비 후광 지름. 밝은 고리의 지름은 후광의 절반이다.")]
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
    private Sprite _haloSprite;
    private Texture2D _haloTexture;
    private float _auraDiameter;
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
            _aura = new GameObject("Rare Ore Halo").AddComponent<SpriteRenderer>();
            _haloSprite = CreateHaloSprite();
            _aura.sprite = _haloSprite;
            _aura.sortingOrder = 2;
            if (_haloMaterial != null)
            {
                _aura.sharedMaterial = _haloMaterial;
            }

            if (_auraPrefab != null)
            {
                SpriteRenderer accent = Instantiate(_auraPrefab, _aura.transform);
                accent.sortingOrder = -1;
                accent.color = _auraColor;
            }
        }

        _aura.transform.SetParent(parent, false);
        _aura.gameObject.SetActive(false);
    }

    private Sprite CreateHaloSprite()
    {
        // 중앙은 투명하게 두고, 밝은 바닥에서도 고리가 보이도록 금빛 테두리와 주황색 외곽선을 함께 굽는다.
        var pixels = new Color32[HaloSize * HaloSize];
        Color rim = Color.Lerp(_auraColor, Color.white, 0.6f);
        Color outline = new Color(0.85f, 0.28f, 0.02f);
        for (int y = 0; y < HaloSize; y++)
        {
            for (int x = 0; x < HaloSize; x++)
            {
                float dx = (x + 0.5f) * 2f / HaloSize - 1f;
                float dy = (y + 0.5f) * 2f / HaloSize - 1f;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                float distance = Mathf.Abs(radius - 0.5f);
                float glow = Mathf.Clamp01(1f - distance * 2f);
                float edge = Mathf.Clamp01(1f - Mathf.Abs(radius - 0.55f) * 24f);
                float core = Mathf.Clamp01((0.045f - distance) * 50f);
                Color color = Color.Lerp(Color.Lerp(_auraColor, outline, edge), rim, core);
                color.a = Mathf.Max(glow * glow * 0.65f, Mathf.Max(edge, core));
                pixels[y * HaloSize + x] = color;
            }
        }

        _haloTexture = new Texture2D(HaloSize, HaloSize, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        _haloTexture.SetPixels32(pixels);
        _haloTexture.Apply(false, true);
        return Sprite.Create(_haloTexture, new Rect(0f, 0f, HaloSize, HaloSize),
            Vector2.one * 0.5f, HaloSize, 0, SpriteMeshType.FullRect);
    }

    public bool IsTracking(OreInstance ore)
    {
        return _state == EventState.Telegraph && _ore == ore;
    }

    public void BeginTelegraph(OreInstance ore, float oreScale, float viewHeight)
    {
        if (_state != EventState.Idle || ore == null || !ore.IsRareEvent || _aura == null)
        {
            return;
        }

        _ore = ore;
        _state = EventState.Telegraph;
        _aura.transform.position = ore.Position;
        _auraDiameter = Mathf.Max(oreScale * _auraScale, viewHeight * MinAuraScreenFraction);
        UpdatePulse();
        _aura.gameObject.SetActive(true);
    }

    private void UpdatePulse()
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * PulseSpeed);
        _aura.transform.localScale = Vector3.one * (_auraDiameter * Mathf.Lerp(0.92f, 1.08f, pulse));
        _aura.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.72f, 1f, pulse));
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
            UpdatePulse();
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

        if (_haloSprite != null)
        {
            Destroy(_haloSprite);
        }

        if (_haloTexture != null)
        {
            Destroy(_haloTexture);
        }
    }
}
