using System;

public sealed class SettingsService : IDisposable
{
    private readonly SaveData _data;
    private MiningCursorController _cursor;
    private AudioService _audioService;

    public bool IsTouchOffsetEnabled => _data.isTouchOffsetEnabled;
    public bool IsSoundEnabled => _data.isSoundEnabled;
    public event Action<bool> TouchOffsetEnabledChanged;
    public event Action<bool> SoundEnabledChanged;

    public SettingsService(SaveData data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
    }

    public void Initialize(MiningCursorController cursor, AudioService audioService = null)
    {
        Dispose();
        _cursor = cursor;
        if (_cursor != null)
        {
            _cursor.SetTouchOffsetEnabled(IsTouchOffsetEnabled);
            TouchOffsetEnabledChanged += _cursor.SetTouchOffsetEnabled;
        }

        // 사운드 설정은 이 서비스가 소유하므로 저장된 값을 시작 시점에 AudioService에 한 번 적용한다.
        _audioService = audioService;
        _audioService?.SetSoundEnabled(IsSoundEnabled);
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

    public void Dispose()
    {
        if (_cursor is not null)
        {
            TouchOffsetEnabledChanged -= _cursor.SetTouchOffsetEnabled;
            _cursor = null;
        }

        _audioService = null;
    }
}
