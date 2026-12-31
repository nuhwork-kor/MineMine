using UnityEngine;

public sealed class AudioService : MonoBehaviour
{
    private const float HitMinInterval = 0.04f;

    [Header("Sources")]
    [SerializeField] private AudioSource _oneShotSource;
    [SerializeField] private AudioSource _loopSource;

    [Header("Clips (없으면 조용히 무시)")]
    [SerializeField] private AudioClip _impactClip;
    [SerializeField] private AudioClip _hitClip;
    [SerializeField] private AudioClip _breakClip;
    [SerializeField] private AudioClip _jackpotClip;
    [SerializeField] private AudioClip _rareLoopClip;
    [SerializeField, Range(0f, 1f)] private float _oneShotVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float _loopVolume = 0.5f;

    private float _lastHitTime = float.NegativeInfinity;

    public bool IsSoundEnabled { get; private set; } = true;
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

        _oneShotSource.playOnAwake = false;
        _oneShotSource.spatialBlend = 0f;
        _oneShotSource.loop = false;
        _loopSource.playOnAwake = false;
        _loopSource.spatialBlend = 0f;
        _loopSource.loop = true;
    }

    public void SetSoundEnabled(bool isEnabled)
    {
        IsSoundEnabled = isEnabled;
        if (!isEnabled)
        {
            StopRareLoop();
        }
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
        if (!IsSoundEnabled || !isActiveAndEnabled || clip == null || _oneShotSource == null ||
            !_oneShotSource.isActiveAndEnabled)
        {
            return false;
        }

        _oneShotSource.PlayOneShot(clip, _oneShotVolume);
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
        _loopSource.volume = _loopVolume;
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

    private void OnDisable() => StopRareLoop();
    private void OnDestroy() => StopRareLoop();
}
