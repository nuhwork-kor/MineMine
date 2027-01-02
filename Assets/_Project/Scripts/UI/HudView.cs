using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// v4 인게임 HUD의 표시와 버튼 클릭 전달만 담당한다. 상태 구독과 문자열 포맷은 HudPresenter가 한다.
/// - 상단: 남은 시간·광석 수, 좌상단 레벨/XP 바, 우상단 일시정지 버튼(icon_pause).
/// - 좌하단: BagTarget(가방 아이콘 icon_bag) + 보유 핵심 원석 요약.
/// - 우하단: Auto Run 토글. (기존 우상단 골드 표시와 Leave Mine 버튼은 일시정지 팝업으로 대체)
/// - 중앙 일시정지 팝업: 이번 런 진행률 한 줄 + [이어하기]·[재도전]·[환경설정]·[광산 나가기].
/// Zero-GC 원칙: Update()를 두지 않고, 값이 바뀐 이벤트가 들어오는 시점에만 Text를 갱신한다.
/// </summary>
public sealed class HudView : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] private GameObject _root;

    [Header("Texts")]
    [SerializeField] private Text _timerText;
    [SerializeField] private Text _oreCountText;
    [SerializeField] private Text _levelText;
    [SerializeField] private Text _xpText;
    [SerializeField] private Text _oreSummaryText;

    [Header("XP Bar")]
    [SerializeField] private Image _xpBarFill;

    [Header("Buttons")]
    [SerializeField] private Button _pauseButton;
    [SerializeField] private Button _autoRunButton;
    [SerializeField] private Text _autoRunLabel;

    [Header("Pause Popup")]
    [SerializeField] private GameObject _pausePopup;
    [SerializeField] private Text _pauseProgressText;
    [SerializeField] private Button _resumeButton;
    [SerializeField] private Button _restartButton;
    [SerializeField] private Button _pauseSettingsButton;
    [SerializeField] private Button _leaveMineButton;

    public event Action AutoRunToggleClicked;
    public event Action PauseClicked;
    public event Action ResumeClicked;
    public event Action RestartClicked;
    public event Action PauseSettingsClicked;
    public event Action LeaveMineClicked;

    private void Awake()
    {
        // 버튼 클릭 연결은 Awake에서 1회만 하고 OnDestroy에서 같은 리스너를 해제한다.
        Listen(_pauseButton, HandlePauseButtonClicked);
        Listen(_autoRunButton, HandleAutoRunButtonClicked);
        Listen(_resumeButton, HandleResumeButtonClicked);
        Listen(_restartButton, HandleRestartButtonClicked);
        Listen(_pauseSettingsButton, HandlePauseSettingsButtonClicked);
        Listen(_leaveMineButton, HandleLeaveMineButtonClicked);
        // 팝업은 씬에서 활성 상태로 두어야 Awake가 한 번 돌고, 첫 표시는 닫힌 상태에서 시작한다.
        SetPauseVisible(false);
    }

    public void SetVisible(bool isVisible)
    {
        if (_root != null && _root.activeSelf != isVisible)
        {
            _root.SetActive(isVisible);
        }
    }

    public void SetTimer(int seconds)
    {
        SetText(_timerText, "Time " + seconds + "s");
    }

    public void SetOreCount(int remaining, int total)
    {
        SetText(_oreCountText, "Ores " + remaining + "/" + total);
    }

    public void SetLevel(int level)
    {
        SetText(_levelText, "Lv " + level);
    }

    public void SetXp(int current, int required)
    {
        SetText(_xpText, "XP " + current + "/" + required);
        if (_xpBarFill != null)
        {
            float fill = required > 0 ? Mathf.Clamp01(current / (float)required) : 0f;
            if (!Mathf.Approximately(_xpBarFill.fillAmount, fill))
            {
                _xpBarFill.fillAmount = fill;
            }
        }
    }

    public void SetAutoRun(bool isEnabled)
    {
        SetText(_autoRunLabel, isEnabled ? "Auto Run: ON" : "Auto Run: OFF");
    }

    // 좌하단 BagTarget 옆 요약: "보유 원석 N" + 현재 광산 핵심 원석 최대 3종(보유 수).
    public void SetOreSummary(string text)
    {
        SetText(_oreSummaryText, text);
    }

    public void SetPauseVisible(bool isVisible)
    {
        if (_pausePopup != null && _pausePopup.activeSelf != isVisible)
        {
            _pausePopup.SetActive(isVisible);
        }
    }

    public void SetPauseProgress(string text)
    {
        SetText(_pauseProgressText, text);
    }

    private static void SetText(Text target, string text)
    {
        if (target != null && target.text != text)
        {
            target.text = text;
        }
    }

    private void Listen(Button button, UnityEngine.Events.UnityAction handler)
    {
        if (button != null)
        {
            button.onClick.AddListener(handler);
        }
    }

    private void OnDestroy()
    {
        if (_pauseButton != null)
        {
            _pauseButton.onClick.RemoveListener(HandlePauseButtonClicked);
        }

        if (_autoRunButton != null)
        {
            _autoRunButton.onClick.RemoveListener(HandleAutoRunButtonClicked);
        }

        if (_resumeButton != null)
        {
            _resumeButton.onClick.RemoveListener(HandleResumeButtonClicked);
        }

        if (_restartButton != null)
        {
            _restartButton.onClick.RemoveListener(HandleRestartButtonClicked);
        }

        if (_pauseSettingsButton != null)
        {
            _pauseSettingsButton.onClick.RemoveListener(HandlePauseSettingsButtonClicked);
        }

        if (_leaveMineButton != null)
        {
            _leaveMineButton.onClick.RemoveListener(HandleLeaveMineButtonClicked);
        }

        AutoRunToggleClicked = null;
        PauseClicked = null;
        ResumeClicked = null;
        RestartClicked = null;
        PauseSettingsClicked = null;
        LeaveMineClicked = null;
    }

    private void HandlePauseButtonClicked() => PauseClicked?.Invoke();

    private void HandleAutoRunButtonClicked() => AutoRunToggleClicked?.Invoke();

    private void HandleResumeButtonClicked() => ResumeClicked?.Invoke();

    private void HandleRestartButtonClicked() => RestartClicked?.Invoke();

    private void HandlePauseSettingsButtonClicked() => PauseSettingsClicked?.Invoke();

    private void HandleLeaveMineButtonClicked() => LeaveMineClicked?.Invoke();
}
