using System;

public sealed class SettingsService : IDisposable
{
    private readonly SaveData _data;
    private MiningCursorController _cursor;

    public bool IsTouchOffsetEnabled => _data.isTouchOffsetEnabled;
    public event Action<bool> TouchOffsetEnabledChanged;

    public SettingsService(SaveData data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
    }

    public void Initialize(MiningCursorController cursor)
    {
        Dispose();
        _cursor = cursor;
        if (_cursor != null)
        {
            _cursor.SetTouchOffsetEnabled(IsTouchOffsetEnabled);
            TouchOffsetEnabledChanged += _cursor.SetTouchOffsetEnabled;
        }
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

    public void Dispose()
    {
        if (_cursor is not null)
        {
            TouchOffsetEnabledChanged -= _cursor.SetTouchOffsetEnabled;
            _cursor = null;
        }
    }
}
