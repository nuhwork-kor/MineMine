using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 환경설정 팝업(⚙)의 표시와 입력 전달만 담당한다. 저장·적용은 SettingsService와 SettingsPresenter가 한다.
/// 2단계 초기화 확인 팝업의 열고 닫힘도 표시 상태라 이 View가 관리하고, 실제 초기화는 확인 버튼에서만 알린다.
/// 드래그 인터페이스는 팝업 위 드래그가 뒤의 허브 캐러셀로 전달되지 않도록 삼키는 용도다(동작 없음).
/// </summary>
public sealed class SettingsView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Root")]
    [SerializeField] private GameObject _root;
    [SerializeField] private Button _openButton;
    [SerializeField] private Button _closeButton;

    [Header("Toggles")]
    [SerializeField] private Button _touchOffsetButton;
    [SerializeField] private Text _touchOffsetLabel;
    [SerializeField] private Button _soundButton;
    [SerializeField] private Text _soundLabel;
    [SerializeField] private Button _screenShakeButton;
    [SerializeField] private Text _screenShakeLabel;
    [SerializeField] private Button _hapticsButton;
    [SerializeField] private Text _hapticsLabel;

    [Header("Volumes")]
    [SerializeField] private Slider _sfxSlider;
    [SerializeField] private Text _sfxValueText;
    [SerializeField] private Slider _bgmSlider;
    [SerializeField] private Text _bgmValueText;

    [Header("Reset (2-Step Confirm)")]
    [SerializeField] private Button _resetButton;
    [SerializeField] private GameObject _confirmRoot;
    [SerializeField] private Button _confirmCancelButton;
    [SerializeField] private Button _confirmResetButton;

    private readonly List<(Button Button, UnityAction Handler)> _buttonListeners = new();
    private readonly List<(Slider Slider, UnityAction<float> Handler)> _sliderListeners = new();

    public event Action TouchOffsetToggleClicked;
    public event Action SoundToggleClicked;
    public event Action ScreenShakeToggleClicked;
    public event Action HapticsToggleClicked;
    public event Action<float> SfxVolumeChanged;
    public event Action<float> BgmVolumeChanged;
    public event Action ResetConfirmed;

    private void Awake()
    {
        Listen(_openButton, () => SetOpen(true));
        Listen(_closeButton, () => SetOpen(false));
        Listen(_touchOffsetButton, () => TouchOffsetToggleClicked?.Invoke());
        Listen(_soundButton, () => SoundToggleClicked?.Invoke());
        Listen(_screenShakeButton, () => ScreenShakeToggleClicked?.Invoke());
        Listen(_hapticsButton, () => HapticsToggleClicked?.Invoke());
        Listen(_resetButton, () => SetConfirmVisible(true));
        Listen(_confirmCancelButton, () => SetConfirmVisible(false));
        Listen(_confirmResetButton, HandleConfirmResetClicked);
        ListenSlider(_sfxSlider, value => SfxVolumeChanged?.Invoke(value));
        ListenSlider(_bgmSlider, value => BgmVolumeChanged?.Invoke(value));
        // 루트는 씬에서 활성 상태로 두어야 Awake가 한 번 돌고, 첫 표시는 닫힌 상태에서 시작한다.
        SetOpen(false);
    }

    public void SetOpen(bool isOpen)
    {
        if (!isOpen)
        {
            SetConfirmVisible(false);
        }

        if (_root != null && _root.activeSelf != isOpen)
        {
            _root.SetActive(isOpen);
        }
    }

    public void SetConfirmVisible(bool isVisible)
    {
        if (_confirmRoot != null && _confirmRoot.activeSelf != isVisible)
        {
            _confirmRoot.SetActive(isVisible);
        }
    }

    public void SetTouchOffset(bool isEnabled) => SetToggle(_touchOffsetLabel, isEnabled);
    public void SetSound(bool isEnabled) => SetToggle(_soundLabel, isEnabled);
    public void SetScreenShake(bool isEnabled) => SetToggle(_screenShakeLabel, isEnabled);
    public void SetHaptics(bool isEnabled) => SetToggle(_hapticsLabel, isEnabled);

    public void SetSfxVolume(float volume)
    {
        if (_sfxSlider != null && !Mathf.Approximately(_sfxSlider.value, volume))
        {
            _sfxSlider.SetValueWithoutNotify(volume);
        }

        SetText(_sfxValueText, FormatPercent(volume));
    }

    public void SetBgmVolume(float volume)
    {
        if (_bgmSlider != null && !Mathf.Approximately(_bgmSlider.value, volume))
        {
            _bgmSlider.SetValueWithoutNotify(volume);
        }

        SetText(_bgmValueText, FormatPercent(volume));
    }

    private void HandleConfirmResetClicked()
    {
        SetConfirmVisible(false);
        ResetConfirmed?.Invoke();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
    }

    public void OnDrag(PointerEventData eventData)
    {
    }

    public void OnEndDrag(PointerEventData eventData)
    {
    }

    private static string FormatPercent(float volume)
    {
        return Mathf.RoundToInt(Mathf.Clamp01(volume) * 100f) + "%";
    }

    private static void SetToggle(Text label, bool isEnabled)
    {
        SetText(label, isEnabled ? "ON" : "OFF");
    }

    private static void SetText(Text target, string text)
    {
        if (target != null && target.text != text)
        {
            target.text = text;
        }
    }

    private void Listen(Button button, UnityAction handler)
    {
        if (button != null)
        {
            button.onClick.AddListener(handler);
            _buttonListeners.Add((button, handler));
        }
    }

    private void ListenSlider(Slider slider, UnityAction<float> handler)
    {
        if (slider != null)
        {
            slider.onValueChanged.AddListener(handler);
            _sliderListeners.Add((slider, handler));
        }
    }

    private void OnDestroy()
    {
        foreach (var listener in _buttonListeners)
        {
            if (listener.Button != null)
            {
                listener.Button.onClick.RemoveListener(listener.Handler);
            }
        }

        foreach (var listener in _sliderListeners)
        {
            if (listener.Slider != null)
            {
                listener.Slider.onValueChanged.RemoveListener(listener.Handler);
            }
        }

        _buttonListeners.Clear();
        _sliderListeners.Clear();
    }
}
