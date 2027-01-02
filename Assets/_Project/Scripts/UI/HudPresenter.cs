using System;
using UnityEngine;

/// <summary>
/// v4.1 HUD Presenter. 런 흐름·성장 이벤트를 구독해 HudView를 갱신하고,
/// 버튼 클릭을 GameFlowController(일시정지·이어하기·재도전·나가기)와 SettingsView(⚙ 환경설정 열기)로 연결한다.
/// Update() 루프 없이 이벤트가 올 때만 갱신한다. 좌하단 가방은 아이콘만 두고 목록 텍스트를 만들지 않는다.
/// </summary>
public sealed class HudPresenter : IDisposable
{
    private HudView _view;
    private GameFlowController _flow;
    private WalletService _wallet;
    private PlayerProgressService _progress;
    private SettingsView _settingsView;

    public void Initialize(HudView view, GameFlowController flow, WalletService wallet,
                           PlayerProgressService progress, SettingsService settings, SettingsView settingsView = null)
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
        _settingsView = settingsView;

        _flow.RunTimerTicked += _view.SetTimer;
        _flow.BoardCountChanged += _view.SetOreCount;
        _flow.AutoRunChanged += _view.SetAutoRun;
        _flow.StateChanged += HandleStateChanged;
        _progress.LevelChanged += _view.SetLevel;
        _progress.XpChanged += _view.SetXp;

        _view.AutoRunToggleClicked += HandleAutoRunToggleClicked;
        _view.PauseClicked += HandlePauseClicked;
        _view.ResumeClicked += HandleResumeClicked;
        _view.RestartClicked += HandleRestartClicked;
        _view.PauseSettingsClicked += HandlePauseSettingsClicked;
        _view.LeaveMineClicked += HandleLeaveMineClicked;

        // 구독 전에 이미 지나간 현재 값을 1회 맞춰 둔다.
        _view.SetLevel(_progress.Level);
        _view.SetXp(_progress.Xp, _progress.XpToNextLevel);
        _view.SetAutoRun(_flow.IsAutoRunEnabled);
        _view.SetOreCount(_flow.RemainingOreCount, _flow.TotalOreCount);
        _view.SetPauseVisible(false);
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

            if (_progress != null)
            {
                _progress.LevelChanged -= _view.SetLevel;
                _progress.XpChanged -= _view.SetXp;
            }

            _view.AutoRunToggleClicked -= HandleAutoRunToggleClicked;
            _view.PauseClicked -= HandlePauseClicked;
            _view.ResumeClicked -= HandleResumeClicked;
            _view.RestartClicked -= HandleRestartClicked;
            _view.PauseSettingsClicked -= HandlePauseSettingsClicked;
            _view.LeaveMineClicked -= HandleLeaveMineClicked;
        }

        _view = null;
        _flow = null;
        _wallet = null;
        _progress = null;
        _settingsView = null;
    }

    private void HandleStateChanged(GameFlowState state)
    {
        // 희귀 이벤트·일시정지 중에도 HUD는 그대로 보여 준다.
        _view.SetVisible(state == GameFlowState.Running || state == GameFlowState.PausedForEvent ||
                         state == GameFlowState.Paused);

        if (state == GameFlowState.Paused)
        {
            _view.SetPauseProgress(FormatPauseProgress());
            _view.SetPauseVisible(true);
        }
        else
        {
            _view.SetPauseVisible(false);
        }
    }

    // 일시정지 팝업 상단 한 줄: 이번 런 진행률(캔 광석/남은 시간).
    private string FormatPauseProgress()
    {
        int total = Mathf.Max(0, _flow.TotalOreCount);
        int remaining = Mathf.Clamp(_flow.RemainingOreCount, 0, total);
        int broken = Mathf.Max(0, total - remaining);
        int seconds = Mathf.Max(0, Mathf.CeilToInt(_flow.RemainingTime));
        return $"이번 런 진행률 — 캔 광석 {broken}/{total} · 남은 시간 {seconds}초";
    }

    private void HandleAutoRunToggleClicked()
    {
        if (_flow != null)
        {
            _flow.SetAutoRunEnabled(!_flow.IsAutoRunEnabled);
        }
    }

    private void HandlePauseClicked()
    {
        if (_flow != null)
        {
            _flow.RequestPause();
        }
    }

    private void HandleResumeClicked()
    {
        if (_flow != null)
        {
            _flow.RequestResume();
        }
    }

    private void HandleRestartClicked()
    {
        if (_flow != null)
        {
            _flow.RequestRestartRun();
        }
    }

    private void HandlePauseSettingsClicked()
    {
        // 환경설정 팝업(SettingsView)은 캔버스 최상단에 있어 일시정지 위에 그대로 겹쳐 열린다.
        _settingsView?.SetOpen(true);
    }

    private void HandleLeaveMineClicked()
    {
        if (_flow != null)
        {
            _flow.RequestLeaveMine();
        }
    }
}
