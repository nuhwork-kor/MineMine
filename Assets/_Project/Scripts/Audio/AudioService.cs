using UnityEngine;

public sealed class AudioService : MonoBehaviour
{
    private const float HitMinInterval = 0.04f;

    [Header("Sources")]
    [SerializeField] private AudioSource _oneShotSource;
    [Tooltip("배경음 슬롯. 비어 있으면 Awake에서 자동으로 추가한다.")]
    [SerializeField] private AudioSource _bgmSource;

    [Header("Clips (없으면 조용히 무시)")]
    [SerializeField] private AudioClip _impactClip;
    [SerializeField] private AudioClip _hitClip;
    [SerializeField] private AudioClip _breakClip;
    [SerializeField] private AudioClip _jackpotClip;
    [Tooltip("현재 BGM 클립은 없다. 나중에 여기에 클립만 연결하면 저장된 BGM 볼륨으로 바로 재생된다.")]
    [SerializeField] private AudioClip _bgmClip;
    [SerializeField, Range(0f, 1f)] private float _oneShotVolume = 1f;

    private float _lastHitTime = float.NegativeInfinity;

    public bool IsSoundEnabled { get; private set; } = true;
    public float SfxVolume { get; private set; } = SaveData.DefaultSfxVolume;
    public float BgmVolume { get; private set; } = SaveData.DefaultBgmVolume;

    private void Awake()
    {
        if (_oneShotSource == null)
        {
            _oneShotSource = gameObject.AddComponent<AudioSource>();
        }

        // 배경음은 효과음과 별도로 일시정지·재개한다.
        if (_bgmSource == null || _bgmSource == _oneShotSource)
        {
            _bgmSource = gameObject.AddComponent<AudioSource>();
        }

        _oneShotSource.playOnAwake = false;
        _oneShotSource.spatialBlend = 0f;
        _oneShotSource.loop = false;
        _bgmSource.playOnAwake = false;
        _bgmSource.spatialBlend = 0f;
        _bgmSource.loop = true;
        ApplyBgmState();
    }

    public void SetSoundEnabled(bool isEnabled)
    {
        IsSoundEnabled = isEnabled;
        ApplyBgmState();
    }

    public void SetSfxVolume(float volume)
    {
        SfxVolume = Mathf.Clamp01(volume);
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
}
