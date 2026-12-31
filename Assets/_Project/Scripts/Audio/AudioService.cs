using UnityEngine;

public sealed class AudioService : MonoBehaviour
{
    private const float HitMinInterval = 0.04f;

    [Header("Sources")]
    [SerializeField] private AudioSource _oneShotSource;
    [SerializeField] private AudioSource _loopSource;
    [Tooltip("배경음 슬롯. 비어 있으면 Awake에서 자동으로 추가한다.")]
    [SerializeField] private AudioSource _bgmSource;

    [Header("Clips (없으면 조용히 무시)")]
    [SerializeField] private AudioClip _impactClip;
    [SerializeField] private AudioClip _hitClip;
    [SerializeField] private AudioClip _breakClip;
    [SerializeField] private AudioClip _jackpotClip;
    [SerializeField] private AudioClip _rareLoopClip;
    [Tooltip("현재 BGM 클립은 없다. 나중에 여기에 클립만 연결하면 저장된 BGM 볼륨으로 바로 재생된다.")]
    [SerializeField] private AudioClip _bgmClip;
    [SerializeField, Range(0f, 1f)] private float _oneShotVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float _loopVolume = 0.5f;

    private float _lastHitTime = float.NegativeInfinity;

    public bool IsSoundEnabled { get; private set; } = true;
    // SFX 볼륨(0~1)은 한 번 재생·루프음에 곱해져 즉시 반영된다. BGM 볼륨은 BGM 소스에 바로 적용된다.
    public float SfxVolume { get; private set; } = SaveData.DefaultSfxVolume;
    public float BgmVolume { get; private set; } = SaveData.DefaultBgmVolume;
    public bool IsRareLoopPlaying => _loopSource != null && _loopSource.isPlaying;

    private void Awake()
    {
        if (_oneShotSource == null)
        {
            _oneShotSource = gameObject.AddComponent<AudioSource>();
        }

        // 루프를 중지할 때 파쇄음이나 잭팟까지 끊기지 않도록 별도 소스를 쓴다.
        if (_loopSource == null || _loopSource == _oneShotSource)
        {
            _loopSource = gameObject.AddComponent<AudioSource>();
        }

        // 배경음은 한 번 재생·루프와도 생명주기가 달라 별도 소스로 둔다.
        if (_bgmSource == null || _bgmSource == _oneShotSource || _bgmSource == _loopSource)
        {
            _bgmSource = gameObject.AddComponent<AudioSource>();
        }

        _oneShotSource.playOnAwake = false;
        _oneShotSource.spatialBlend = 0f;
        _oneShotSource.loop = false;
        _loopSource.playOnAwake = false;
        _loopSource.spatialBlend = 0f;
        _loopSource.loop = true;
        _bgmSource.playOnAwake = false;
        _bgmSource.spatialBlend = 0f;
        _bgmSource.loop = true;
        ApplyBgmState();
    }

    public void SetSoundEnabled(bool isEnabled)
    {
        IsSoundEnabled = isEnabled;
        if (!isEnabled)
        {
            StopRareLoop();
        }

        ApplyBgmState();
    }

    public void SetSfxVolume(float volume)
    {
        SfxVolume = Mathf.Clamp01(volume);
        // 이미 재생 중인 루프음은 볼륨을 바로 바꾸고, 한 번 재생음은 다음 재생부터 새 값이 곱해진다.
        if (_loopSource != null && _loopSource.isPlaying)
        {
            _loopSource.volume = _loopVolume * SfxVolume;
        }
    }

    public void SetBgmVolume(float volume)
    {
        BgmVolume = Mathf.Clamp01(volume);
        ApplyBgmState();
    }

    public void PlayImpact() => PlayOneShot(_impactClip);
    public void PlayBreak() => PlayOneShot(_breakClip);
    public void PlayJackpot() => PlayOneShot(_jackpotClip);

    public void PlayHit()
    {
        float now = Time.unscaledTime;
        if (now - _lastHitTime < HitMinInterval)
        {
            return;
        }

        if (PlayOneShot(_hitClip))
        {
            _lastHitTime = now;
        }
    }

    private bool PlayOneShot(AudioClip clip)
    {
        float volume = _oneShotVolume * SfxVolume;
        if (!IsSoundEnabled || !isActiveAndEnabled || clip == null || _oneShotSource == null ||
            !_oneShotSource.isActiveAndEnabled || volume <= 0f)
        {
            return false;
        }

        _oneShotSource.PlayOneShot(clip, volume);
        return true;
    }

    public void StartRareLoop()
    {
        if (!IsSoundEnabled || !isActiveAndEnabled || _rareLoopClip == null || _loopSource == null ||
            !_loopSource.isActiveAndEnabled || IsRareLoopPlaying)
        {
            return;
        }

        _loopSource.clip = _rareLoopClip;
        _loopSource.loop = true;
        _loopSource.volume = _loopVolume * SfxVolume;
        _loopSource.Play();
    }

    public void StopRareLoop()
    {
        if (_loopSource == null)
        {
            return;
        }

        if (_loopSource.isPlaying)
        {
            _loopSource.Stop();
        }

        _loopSource.loop = false;
    }

    // BGM 슬롯은 클립·사운드 ON/OFF·볼륨 상태를 매번 같은 규칙으로 반영한다.
    private void ApplyBgmState()
    {
        if (_bgmSource == null)
        {
            return;
        }

        if (_bgmClip != null && _bgmSource.clip != _bgmClip)
        {
            _bgmSource.clip = _bgmClip;
        }

        _bgmSource.loop = true;
        _bgmSource.volume = BgmVolume;
        if (!IsSoundEnabled)
        {
            if (_bgmSource.isPlaying)
            {
                _bgmSource.Pause();
            }

            return;
        }

        if (_bgmSource.clip != null && !_bgmSource.isPlaying && _bgmSource.isActiveAndEnabled)
        {
            _bgmSource.Play();
        }
    }

    private void OnDisable() => StopRareLoop();
    private void OnDestroy() => StopRareLoop();
}
