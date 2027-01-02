using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// v4 HUD Presenter. 런 흐름·지갑·성장 이벤트를 구독해 HudView를 갱신하고,
/// 버튼 클릭을 GameFlowController(일시정지·이어하기·재도전·나가기)와 SettingsView(⚙ 환경설정 열기)로 연결한다.
/// Update() 루프 없이 이벤트가 올 때만 갱신한다.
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
        _wallet.OreInventoryChanged += HandleOreInventoryChanged;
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
        RefreshOreSummary();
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

        if (state == GameFlowState.Running)
        {
            RefreshOreSummary();
        }
    }

    private void HandleOreInventoryChanged(string oreId, int count)
    {
        // 런 중에만 보이는 HUD다. 허브·결과 화면에서는 원석이 바뀌어도 요약을 다시 만들지 않는다.
        if (_flow.State == GameFlowState.Running || _flow.State == GameFlowState.PausedForEvent)
        {
            RefreshOreSummary();
        }
    }

    // 좌하단 BagTarget 요약: 보유 원석 총량 + 현재 광산 일반 원석 중 가치가 높은 상위 3종(보유 수).
    private void RefreshOreSummary()
    {
        if (_view == null || _wallet == null || _flow == null)
        {
            return;
        }

        int total = _wallet.GetTotalOreAmount();
        MineZoneSO zone = _flow.SelectedZone;
        IReadOnlyList<OreDataSO> ores = zone != null ? zone.RegularOres : null;
        if (ores == null || ores.Count == 0)
        {
            _view.SetOreSummary("보유 원석 " + total);
            return;
        }

        // 일반 원석 목록은 가치 오름차순이다. 뒤에서 최대 3종을 골라 "이름 보유수"로 요약한다.
        int start = Mathf.Max(0, ores.Count - 3);
        var builder = new StringBuilder(64);
        builder.Append("보유 원석 ");
        builder.Append(total);
        builder.Append('\n');
        int appended = 0;
        for (int i = start; i < ores.Count; i++)
        {
            OreDataSO ore = ores[i];
            if (ore == null)
            {
                continue;
            }

            if (appended > 0)
            {
                builder.Append(" · ");
            }

            builder.Append(ore.DisplayName);
            builder.Append(' ');
            builder.Append(_wallet.GetOreAmount(ore.Id));
            appended++;
        }

        _view.SetOreSummary(builder.ToString());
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
