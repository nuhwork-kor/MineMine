using System;
using UnityEngine;

/// <summary>
/// 환경설정 MVP의 Presenter. SettingsView의 입력을 SettingsService로 넘기고,
/// 설정 변경 이벤트를 구독해 팝업의 토글·슬라이더 표시를 맞춘다.
/// 세이브 초기화는 2단계 확인을 마친 뒤 Bootstrap이 넘겨준 콜백으로 실행한다.
/// </summary>
public sealed class SettingsPresenter : IDisposable
{
    private SettingsView _view;
    private SettingsService _settings;
    private Action _resetSave;

    public void Initialize(SettingsView view, SettingsService settings, Action resetSave)
    {
        Dispose();
        if (view == null || settings == null)
        {
            Debug.LogWarning("SettingsPresenter에 SettingsView와 SettingsService를 연결하세요.");
            return;
        }

        _view = view;
        _settings = settings;
        _resetSave = resetSave;

        _settings.TouchOffsetEnabledChanged += _view.SetTouchOffset;
        _settings.SoundEnabledChanged += _view.SetSound;
        _settings.SfxVolumeChanged += _view.SetSfxVolume;
        _settings.BgmVolumeChanged += _view.SetBgmVolume;
        _settings.ScreenShakeEnabledChanged += _view.SetScreenShake;
        _settings.HapticsEnabledChanged += _view.SetHaptics;

        _view.TouchOffsetToggleClicked += HandleTouchOffsetToggleClicked;
        _view.SoundToggleClicked += HandleSoundToggleClicked;
        _view.ScreenShakeToggleClicked += HandleScreenShakeToggleClicked;
        _view.HapticsToggleClicked += HandleHapticsToggleClicked;
        _view.SfxVolumeChanged += HandleSfxVolumeChanged;
        _view.BgmVolumeChanged += HandleBgmVolumeChanged;
        _view.ResetConfirmed += HandleResetConfirmed;

        // 구독 전에 이미 지나간 현재 값을 1회 맞춰 둔다.
        _view.SetTouchOffset(_settings.IsTouchOffsetEnabled);
        _view.SetSound(_settings.IsSoundEnabled);
        _view.SetSfxVolume(_settings.SfxVolume);
        _view.SetBgmVolume(_settings.BgmVolume);
        _view.SetScreenShake(_settings.IsScreenShakeEnabled);
        _view.SetHaptics(_settings.IsHapticsEnabled);
    }

    public void Dispose()
    {
        if (_view is null)
        {
            return;
        }

        _settings.TouchOffsetEnabledChanged -= _view.SetTouchOffset;
        _settings.SoundEnabledChanged -= _view.SetSound;
        _settings.SfxVolumeChanged -= _view.SetSfxVolume;
        _settings.BgmVolumeChanged -= _view.SetBgmVolume;
        _settings.ScreenShakeEnabledChanged -= _view.SetScreenShake;
        _settings.HapticsEnabledChanged -= _view.SetHaptics;

        _view.TouchOffsetToggleClicked -= HandleTouchOffsetToggleClicked;
        _view.SoundToggleClicked -= HandleSoundToggleClicked;
        _view.ScreenShakeToggleClicked -= HandleScreenShakeToggleClicked;
        _view.HapticsToggleClicked -= HandleHapticsToggleClicked;
        _view.SfxVolumeChanged -= HandleSfxVolumeChanged;
        _view.BgmVolumeChanged -= HandleBgmVolumeChanged;
        _view.ResetConfirmed -= HandleResetConfirmed;
        _view = null;
        _settings = null;
        _resetSave = null;
    }

    private void HandleTouchOffsetToggleClicked() => _settings.SetTouchOffsetEnabled(!_settings.IsTouchOffsetEnabled);

    private void HandleSoundToggleClicked() => _settings.SetSoundEnabled(!_settings.IsSoundEnabled);

    private void HandleScreenShakeToggleClicked() => _settings.SetScreenShakeEnabled(!_settings.IsScreenShakeEnabled);

    private void HandleHapticsToggleClicked() => _settings.SetHapticsEnabled(!_settings.IsHapticsEnabled);

    private void HandleSfxVolumeChanged(float volume) => _settings.SetSfxVolume(volume);

    private void HandleBgmVolumeChanged(float volume) => _settings.SetBgmVolume(volume);

    private void HandleResetConfirmed() => _resetSave?.Invoke();
}
