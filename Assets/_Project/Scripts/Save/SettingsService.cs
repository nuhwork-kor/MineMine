using System;
using UnityEngine;

/// <summary>
/// 설정(터치 오프셋·사운드·볼륨·화면 흔들림·햅틱)의 단일 진입점.
/// 모든 값은 SaveData에 두고, 바뀔 때 관련 서비스에 즉시 적용한 뒤 변경 이벤트로 UI에 알린다.
/// </summary>
public sealed class SettingsService : IDisposable
{
    private readonly SaveData _data;
    private MiningCursorController _cursor;
    private AudioService _audioService;
    private GameFeelService _gameFeelService;

    public bool IsTouchOffsetEnabled => _data.isTouchOffsetEnabled;
    public bool IsSoundEnabled => _data.isSoundEnabled;
    public float SfxVolume => _data.sfxVolume;
    public float BgmVolume => _data.bgmVolume;
    public bool IsScreenShakeEnabled => _data.isScreenShakeEnabled;
    public bool IsHapticsEnabled => _data.isHapticsEnabled;

    public event Action<bool> TouchOffsetEnabledChanged;
    public event Action<bool> SoundEnabledChanged;
    public event Action<float> SfxVolumeChanged;
    public event Action<float> BgmVolumeChanged;
    public event Action<bool> ScreenShakeEnabledChanged;
    public event Action<bool> HapticsEnabledChanged;

    public SettingsService(SaveData data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
    }

    public void Initialize(MiningCursorController cursor, AudioService audioService = null, GameFeelService gameFeelService = null)
    {
        Dispose();
        _cursor = cursor;
        if (_cursor != null)
        {
            _cursor.SetTouchOffsetEnabled(IsTouchOffsetEnabled);
            TouchOffsetEnabledChanged += _cursor.SetTouchOffsetEnabled;
        }

        // 저장된 설정을 시작 시점에 관련 서비스로 한 번에 적용한다.
        _audioService = audioService;
        _gameFeelService = gameFeelService;
        ApplyToServices();
    }

    // 세이브 초기화처럼 저장값이 한꺼번에 바뀐 뒤 서비스와 UI를 다시 맞출 때 쓴다.
    public void Reapply()
    {
        ApplyToServices();
        TouchOffsetEnabledChanged?.Invoke(IsTouchOffsetEnabled);
        SoundEnabledChanged?.Invoke(IsSoundEnabled);
        SfxVolumeChanged?.Invoke(SfxVolume);
        BgmVolumeChanged?.Invoke(BgmVolume);
        ScreenShakeEnabledChanged?.Invoke(IsScreenShakeEnabled);
        HapticsEnabledChanged?.Invoke(IsHapticsEnabled);
    }

    public void SetTouchOffsetEnabled(bool isEnabled)
    {
        if (IsTouchOffsetEnabled == isEnabled)
        {
            return;
        }

        _data.isTouchOffsetEnabled = isEnabled;
        TouchOffsetEnabledChanged?.Invoke(isEnabled);
    }

    public void SetSoundEnabled(bool isEnabled)
    {
        if (IsSoundEnabled == isEnabled)
        {
            return;
        }

        _data.isSoundEnabled = isEnabled;
        _audioService?.SetSoundEnabled(isEnabled);
        SoundEnabledChanged?.Invoke(isEnabled);
    }

    public void SetSfxVolume(float volume)
    {
        volume = Mathf.Clamp01(volume);
        if (Mathf.Approximately(SfxVolume, volume))
        {
            return;
        }

        _data.sfxVolume = volume;
        _audioService?.SetSfxVolume(volume);
        SfxVolumeChanged?.Invoke(volume);
    }

    public void SetBgmVolume(float volume)
    {
        volume = Mathf.Clamp01(volume);
        if (Mathf.Approximately(BgmVolume, volume))
        {
            return;
        }

        _data.bgmVolume = volume;
        _audioService?.SetBgmVolume(volume);
        BgmVolumeChanged?.Invoke(volume);
    }

    public void SetScreenShakeEnabled(bool isEnabled)
    {
        if (IsScreenShakeEnabled == isEnabled)
        {
            return;
        }

        _data.isScreenShakeEnabled = isEnabled;
        _gameFeelService?.SetScreenShakeEnabled(isEnabled);
        ScreenShakeEnabledChanged?.Invoke(isEnabled);
    }

    public void SetHapticsEnabled(bool isEnabled)
    {
        if (IsHapticsEnabled == isEnabled)
        {
            return;
        }

        _data.isHapticsEnabled = isEnabled;
        HapticsEnabledChanged?.Invoke(isEnabled);
    }

    public void Dispose()
    {
        if (_cursor is not null)
        {
            TouchOffsetEnabledChanged -= _cursor.SetTouchOffsetEnabled;
            _cursor = null;
        }

        _audioService = null;
        _gameFeelService = null;
    }

    private void ApplyToServices()
    {
        _audioService?.SetSoundEnabled(IsSoundEnabled);
        _audioService?.SetSfxVolume(SfxVolume);
        _audioService?.SetBgmVolume(BgmVolume);
        _gameFeelService?.SetScreenShakeEnabled(IsScreenShakeEnabled);
    }
}
