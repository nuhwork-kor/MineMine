using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인게임 HUD의 표시와 버튼 클릭 전달만 담당한다. 상태 구독과 문자열 포맷은 HudPresenter가 한다.
/// Zero-GC 원칙: Update()를 두지 않고, 값이 바뀐 이벤트가 들어오는 시점에만 Text를 갱신한다.
/// </summary>
public sealed class HudView : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] private GameObject _root;

    [Header("Texts")]
    [SerializeField] private Text _timerText;
    [SerializeField] private Text _oreCountText;
    [SerializeField] private Text _goldText;
    [SerializeField] private Text _levelText;
    [SerializeField] private Text _xpText;

    [Header("XP Bar")]
    [SerializeField] private Image _xpBarFill;

    [Header("Buttons")]
    [SerializeField] private Button _autoRunButton;
    [SerializeField] private Text _autoRunLabel;
    [SerializeField] private Button _leaveMineButton;
    [SerializeField] private Button _touchOffsetButton;
    [SerializeField] private Text _touchOffsetLabel;

    public event Action AutoRunToggleClicked;
    public event Action LeaveMineClicked;
    public event Action TouchOffsetToggleClicked;

    private void Awake()
    {
        // 버튼 클릭 연결은 Awake에서 1회만 하고 OnDestroy에서 같은 리스너를 해제한다.
        if (_autoRunButton != null)
        {
            _autoRunButton.onClick.AddListener(HandleAutoRunButtonClicked);
        }

        if (_leaveMineButton != null)
        {
            _leaveMineButton.onClick.AddListener(HandleLeaveMineButtonClicked);
        }

        if (_touchOffsetButton != null)
        {
            _touchOffsetButton.onClick.AddListener(HandleTouchOffsetButtonClicked);
        }
    }

    public void SetVisible(bool isVisible)
    {
        if (_root != null)
        {
            _root.SetActive(isVisible);
        }
    }

    public void SetTimer(int seconds)
    {
        if (_timerText != null)
        {
            _timerText.text = "Time " + seconds + "s";
        }
    }

    public void SetOreCount(int remaining, int total)
    {
        if (_oreCountText != null)
        {
            _oreCountText.text = "Ores " + remaining + "/" + total;
        }
    }

    // v4 원석 직결 경제: 골드 대신 보유 원석 총량을 보여 준다(_goldText 슬롯 재사용).
    public void SetOreTotal(int total)
    {
        if (_goldText != null)
        {
            _goldText.text = "Ores " + total;
        }
    }

    public void SetLevel(int level)
    {
        if (_levelText != null)
        {
            _levelText.text = "Lv " + level;
        }
    }

    public void SetXp(int current, int required)
    {
        if (_xpText != null)
        {
            _xpText.text = "XP " + current + "/" + required;
        }

        if (_xpBarFill != null)
        {
            _xpBarFill.fillAmount = required > 0 ? Mathf.Clamp01(current / (float)required) : 0f;
        }
    }

    public void SetAutoRun(bool isEnabled)
    {
        if (_autoRunLabel != null)
        {
            _autoRunLabel.text = isEnabled ? "Auto Run: ON" : "Auto Run: OFF";
        }
    }

    public void SetTouchOffset(bool isEnabled)
    {
        if (_touchOffsetLabel != null)
        {
            _touchOffsetLabel.text = isEnabled ? "Touch Offset: ON" : "Touch Offset: OFF";
        }
    }

    private void OnDestroy()
    {
        if (_autoRunButton != null)
        {
            _autoRunButton.onClick.RemoveListener(HandleAutoRunButtonClicked);
        }

        if (_leaveMineButton != null)
        {
            _leaveMineButton.onClick.RemoveListener(HandleLeaveMineButtonClicked);
        }

        if (_touchOffsetButton != null)
        {
            _touchOffsetButton.onClick.RemoveListener(HandleTouchOffsetButtonClicked);
        }

        AutoRunToggleClicked = null;
        LeaveMineClicked = null;
        TouchOffsetToggleClicked = null;
    }

    private void HandleAutoRunButtonClicked()
    {
        AutoRunToggleClicked?.Invoke();
    }

    private void HandleLeaveMineButtonClicked()
    {
        LeaveMineClicked?.Invoke();
    }

    private void HandleTouchOffsetButtonClicked()
    {
        TouchOffsetToggleClicked?.Invoke();
    }
}
