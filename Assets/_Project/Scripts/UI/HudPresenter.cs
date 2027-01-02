using System;
using UnityEngine;

/// <summary>
/// HUD MVP의 Presenter. 런 흐름·지갑·성장·설정 이벤트를 구독해 HudView를 갱신하고,
/// View의 버튼 클릭을 해당 서비스 호출로 연결한다. Update() 루프 없이 이벤트가 올 때만 갱신한다.
/// </summary>
public sealed class HudPresenter : IDisposable
{
    private HudView _view;
    private GameFlowController _flow;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private SettingsService _settings;

    public void Initialize(HudView view, GameFlowController flow, WalletService wallet,
                           PlayerProgressService progress, SettingsService settings)
    {
        if (view == null || flow == null || wallet == null || progress == null || settings == null)
        {
            Debug.LogError("HudPresenter에 HudView, GameFlowController, WalletService, PlayerProgressService, SettingsService를 모두 연결하세요.");
            return;
        }

        Dispose();

        _view = view;
        _flow = flow;
        _wallet = wallet;
        _progress = progress;
        _settings = settings;

        _flow.RunTimerTicked += _view.SetTimer;
        _flow.BoardCountChanged += _view.SetOreCount;
        _flow.AutoRunChanged += _view.SetAutoRun;
        _flow.StateChanged += HandleStateChanged;
        _wallet.OreInventoryChanged += HandleOreInventoryChanged;
        _progress.LevelChanged += _view.SetLevel;
        _progress.XpChanged += _view.SetXp;
        _settings.TouchOffsetEnabledChanged += _view.SetTouchOffset;

        _view.AutoRunToggleClicked += HandleAutoRunToggleClicked;
        _view.LeaveMineClicked += HandleLeaveMineClicked;
        _view.TouchOffsetToggleClicked += HandleTouchOffsetToggleClicked;

        // 구독 전에 이미 지나간 현재 값을 1회 맞춰 둔다.
        _view.SetOreTotal(_wallet.GetTotalOreAmount());
        _view.SetLevel(_progress.Level);
        _view.SetXp(_progress.Xp, _progress.XpToNextLevel);
        _view.SetAutoRun(_flow.IsAutoRunEnabled);
        _view.SetTouchOffset(_settings.IsTouchOffsetEnabled);
        _view.SetOreCount(_flow.RemainingOreCount, _flow.TotalOreCount);
        _view.SetVisible(false);
    }

    public void Dispose()
    {
        if (_view != null)
        {
            if (_flow != null)
            {
                _flow.RunTimerTicked -= _view.SetTimer;
                _flow.BoardCountChanged -= _view.SetOreCount;
                _flow.AutoRunChanged -= _view.SetAutoRun;
                _flow.StateChanged -= HandleStateChanged;
            }

            if (_wallet != null)
            {
                _wallet.OreInventoryChanged -= HandleOreInventoryChanged;
            }

            if (_progress != null)
            {
                _progress.LevelChanged -= _view.SetLevel;
                _progress.XpChanged -= _view.SetXp;
            }

            if (_settings != null)
            {
                _settings.TouchOffsetEnabledChanged -= _view.SetTouchOffset;
            }

            _view.AutoRunToggleClicked -= HandleAutoRunToggleClicked;
            _view.LeaveMineClicked -= HandleLeaveMineClicked;
            _view.TouchOffsetToggleClicked -= HandleTouchOffsetToggleClicked;
        }

        _view = null;
        _flow = null;
        _wallet = null;
        _progress = null;
        _settings = null;
    }

    private void HandleStateChanged(GameFlowState state)
    {
        // 희귀 이벤트 일시정지 중에도 HUD는 그대로 보여 준다.
        _view.SetVisible(state == GameFlowState.Running || state == GameFlowState.PausedForEvent);
    }

    private void HandleOreInventoryChanged(string oreId, int count)
    {
        if (_view != null && _wallet != null)
        {
            _view.SetOreTotal(_wallet.GetTotalOreAmount());
        }
    }

    private void HandleAutoRunToggleClicked()
    {
        if (_flow != null)
        {
            _flow.SetAutoRunEnabled(!_flow.IsAutoRunEnabled);
        }
    }

    private void HandleLeaveMineClicked()
    {
        if (_flow != null)
        {
            _flow.RequestLeaveMine();
        }
    }

    private void HandleTouchOffsetToggleClicked()
    {
        if (_settings != null)
        {
            _settings.SetTouchOffsetEnabled(!_settings.IsTouchOffsetEnabled);
        }
    }
}
