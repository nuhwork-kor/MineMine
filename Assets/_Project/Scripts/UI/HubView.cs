using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

public enum HubOverlay { None, Skills, Lab, Encyclopedia }

/// <summary>
/// 허브 UI v3(광산 캐러셀 + 좌하단 3버튼 + 오버레이)의 표시와 입력 전달만 담당한다.
/// 현재 인덱스·해금 상태·문구 포맷은 HubPresenter가 하고, 이 View는 드래그/스냅 표시만 한다.
/// 표시 문구는 한글(MM-16)이며 코드·저장 식별자(Id)는 바꾸지 않는다.
/// </summary>
public sealed class HubView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const float HiddenSlideOffset = 1.51f;

    [Header("Root")]
    [SerializeField] private GameObject _root;

    [Header("Top-Left Status")]
    [SerializeField] private GameObject _statusBar;
    [SerializeField] private Text _goldText;
    [SerializeField] private Text _playerLevelText;
    [SerializeField] private Text _xpText;
    [SerializeField] private Image _xpBarFill;
    [SerializeField] private Text _skillPointsText;

    [Header("Carousel")]
    [SerializeField] private RectTransform _carouselViewport;
    [SerializeField] private RectTransform _carouselTrack;
    [SerializeField] private Image[] _slideBackgrounds = Array.Empty<Image>();
    [SerializeField] private Image[] _slideIcons = Array.Empty<Image>();
    [Tooltip("MineZoneSO._previewSprite가 비어 있을 때 쓰는 실루엣 아이콘 스프라이트.")]
    [SerializeField] private Sprite _fallbackIconSprite;
    [SerializeField] private Button _prevButton;
    [SerializeField] private Button _nextButton;
    [SerializeField] private Button _zoneActionButton;
    [SerializeField] private Text _zoneActionText;
    [SerializeField] private Text _zoneNameText;
    [SerializeField, Min(1f)] private float _slideSpacing = 700f;
    [SerializeField, Min(0.01f)] private float _snapSmoothTime = 0.14f;
    [Tooltip("드래그 거리가 슬라이드 간격의 이 비율을 넘으면 다음/이전 광산으로 넘긴다.")]
    [SerializeField, Range(0.01f, 0.5f)] private float _swipeThreshold = 0.18f;

    [Header("Bottom-Left Buttons")]
    [SerializeField] private Button _skillsButton;
    [SerializeField] private Button _labButton;
    [SerializeField] private Button _encyclopediaButton;

    [Header("Overlays")]
    [SerializeField] private GameObject _skillsPanel;
    [SerializeField] private GameObject _labPanel;
    [SerializeField] private GameObject _encyclopediaPanel;
    [SerializeField] private Button _skillsCloseButton;
    [SerializeField] private Button _labCloseButton;
    [SerializeField] private Button _encyclopediaCloseButton;

    [Header("Skills Overlay")]
    [SerializeField] private SkillNodeSO[] _skillNodes = Array.Empty<SkillNodeSO>();
    [SerializeField] private Button[] _skillNodeButtons = Array.Empty<Button>();
    [SerializeField] private Text[] _skillNodeTexts = Array.Empty<Text>();

    [Header("Lab Overlay (Drone + Facilities)")]
    [SerializeField] private FacilityUpgradeSO _droneFacility;
    [SerializeField] private Text _droneLevelText;
    [SerializeField] private Text _droneStatsText;
    [SerializeField] private Text _droneButtonText;
    [SerializeField] private Button _droneUpgradeButton;
    [SerializeField] private FacilityUpgradeSO[] _labFacilities = Array.Empty<FacilityUpgradeSO>();
    [SerializeField] private Button[] _labButtons = Array.Empty<Button>();
    [SerializeField] private Text[] _labTexts = Array.Empty<Text>();

    private readonly List<(Button Button, UnityAction Handler)> _listeners = new();
    private int _slideCount;
    private float _displayPosition;
    private float _targetPosition;
    private float _smoothVelocity;
    private float _lastLaidOutPosition = float.NaN;
    private bool _isDragging;
    private float _dragStartLocalX;
    private float _dragLocalDelta;
    private HubOverlay _openOverlay = HubOverlay.None;

    public event Action<int> CarouselStepRequested;
    public event Action ZoneActionClicked;
    public event Action<HubOverlay> OverlayRequested;
    public event Action OverlayCloseRequested;
    public event Action<int> SkillNodeClicked;
    public event Action DroneUpgradeClicked;
    public event Action<int> LabUpgradeClicked;

    public IReadOnlyList<SkillNodeSO> SkillNodes => _skillNodes ?? Array.Empty<SkillNodeSO>();
    public FacilityUpgradeSO DroneFacility => _droneFacility;
    public IReadOnlyList<FacilityUpgradeSO> LabFacilities => _labFacilities ?? Array.Empty<FacilityUpgradeSO>();

    private void Awake()
    {
        Listen(_prevButton, () => CarouselStepRequested?.Invoke(-1));
        Listen(_nextButton, () => CarouselStepRequested?.Invoke(1));
        Listen(_zoneActionButton, () => ZoneActionClicked?.Invoke());
        Listen(_skillsButton, () => OverlayRequested?.Invoke(HubOverlay.Skills));
        Listen(_labButton, () => OverlayRequested?.Invoke(HubOverlay.Lab));
        Listen(_encyclopediaButton, () => OverlayRequested?.Invoke(HubOverlay.Encyclopedia));
        Listen(_skillsCloseButton, () => OverlayCloseRequested?.Invoke());
        Listen(_labCloseButton, () => OverlayCloseRequested?.Invoke());
        Listen(_encyclopediaCloseButton, () => OverlayCloseRequested?.Invoke());
        Listen(_droneUpgradeButton, () => DroneUpgradeClicked?.Invoke());

        for (int i = 0; i < _skillNodeButtons.Length; i++)
        {
            int index = i;
            Listen(_skillNodeButtons[i], () => SkillNodeClicked?.Invoke(index));
        }

        for (int i = 0; i < _labButtons.Length; i++)
        {
            int index = i;
            Listen(_labButtons[i], () => LabUpgradeClicked?.Invoke(index));
        }
    }

    public void SetVisible(bool isVisible)
    {
        if (_root != null)
        {
            _root.SetActive(isVisible);
        }
    }

    public void SetGold(int gold) => SetText(_goldText, "골드 " + gold);
    public void SetSkillPoints(int skillPoints) => SetText(_skillPointsText, "스킬 포인트 " + skillPoints);
    public void SetPlayerLevel(int level) => SetText(_playerLevelText, "레벨 " + level);

    public void SetXp(int current, int required)
    {
        SetText(_xpText, "경험치 " + current + "/" + required);
        if (_xpBarFill != null)
        {
            float fill = required > 0 ? Mathf.Clamp01(current / (float)required) : 0f;
            if (!Mathf.Approximately(_xpBarFill.fillAmount, fill))
            {
                _xpBarFill.fillAmount = fill;
            }
        }
    }

    // 캐러셀에 보여 줄 광산 수만큼 슬라이드를 켜고 끈다.
    public void SetSlideCount(int count)
    {
        int clamped = Mathf.Clamp(count, 0, _slideBackgrounds.Length);
        if (_slideCount == clamped)
        {
            return;
        }

        _slideCount = clamped;
        _lastLaidOutPosition = float.NaN;
        ApplySlideLayout(GetVisualPosition());
    }

    public void SetSlide(int index, Color backgroundColor, Color iconColor, Sprite iconSprite)
    {
        if (index < 0 || index >= _slideBackgrounds.Length)
        {
            return;
        }

        Image background = _slideBackgrounds[index];
        if (background != null && background.color != backgroundColor)
        {
            background.color = backgroundColor;
        }

        if (index >= _slideIcons.Length || _slideIcons[index] == null)
        {
            return;
        }

        Image icon = _slideIcons[index];
        Sprite sprite = iconSprite != null ? iconSprite : _fallbackIconSprite;
        if (icon.sprite != sprite)
        {
            icon.sprite = sprite;
        }

        // 대표 그림이 있으면 원본 색, 없으면 테마를 밝힌 실루엣 색으로 표시한다.
        Color color = iconSprite != null ? Color.white : iconColor;
        if (icon.color != color)
        {
            icon.color = color;
        }
    }

    public void SetZoneName(string zoneName) => SetText(_zoneNameText, zoneName);

    public void SetZoneAction(string label, bool isInteractable)
    {
        SetText(_zoneActionText, label);
        if (_zoneActionButton != null && _zoneActionButton.interactable != isInteractable)
        {
            _zoneActionButton.interactable = isInteractable;
        }
    }

    // Presenter가 정한 논리 인덱스(0..count-1)로 가장 가까운 순환 방향을 골라 스냅한다.
    public void SetCarouselIndex(int index, bool snap)
    {
        if (_slideCount <= 0)
        {
            _targetPosition = 0f;
            _displayPosition = 0f;
            _smoothVelocity = 0f;
            return;
        }

        index = ((index % _slideCount) + _slideCount) % _slideCount;
        if (snap)
        {
            _targetPosition = index;
            _displayPosition = index;
            _smoothVelocity = 0f;
            _lastLaidOutPosition = float.NaN;
        }
        else
        {
            int current = WrapIndex(Mathf.RoundToInt(_targetPosition));
            int diff = ((index - current + _slideCount + _slideCount / 2) % _slideCount) - _slideCount / 2;
            _targetPosition = Mathf.Round(_targetPosition) + diff;
        }

        ApplySlideLayout(GetVisualPosition());
    }

    public void SetOverlay(HubOverlay overlay)
    {
        _openOverlay = overlay;
        _isDragging = false;
        _dragLocalDelta = 0f;

        SetActive(_skillsPanel, overlay == HubOverlay.Skills);
        SetActive(_labPanel, overlay == HubOverlay.Lab);
        SetActive(_encyclopediaPanel, overlay == HubOverlay.Encyclopedia);

        bool showMain = overlay == HubOverlay.None;
        SetActive(_statusBar, showMain);
        if (_carouselViewport != null)
        {
            SetActive(_carouselViewport.gameObject, showMain);
        }

        SetActive(_prevButton != null ? _prevButton.gameObject : null, showMain);
        SetActive(_nextButton != null ? _nextButton.gameObject : null, showMain);
        SetActive(_zoneActionButton != null ? _zoneActionButton.gameObject : null, showMain);
        SetActive(_zoneNameText != null ? _zoneNameText.gameObject : null, showMain);
        SetActive(_skillsButton != null ? _skillsButton.gameObject : null, showMain);
        SetActive(_labButton != null ? _labButton.gameObject : null, showMain);
        SetActive(_encyclopediaButton != null ? _encyclopediaButton.gameObject : null, showMain);

        if (showMain)
        {
            _lastLaidOutPosition = float.NaN;
            ApplySlideLayout(GetVisualPosition());
        }
    }

    public void SetSkillNode(int index, string text, bool canUpgrade)
    {
        SetRow(_skillNodeTexts, _skillNodeButtons, index, text, canUpgrade);
    }

    public void SetDrone(string levelText, string statsText, string buttonText, bool canUpgrade)
    {
        SetText(_droneLevelText, levelText);
        SetText(_droneStatsText, statsText);
        SetText(_droneButtonText, buttonText);
        if (_droneUpgradeButton != null && _droneUpgradeButton.interactable != canUpgrade)
        {
            _droneUpgradeButton.interactable = canUpgrade;
        }
    }

    public void SetLabFacility(int index, string text, bool canUpgrade)
    {
        SetRow(_labTexts, _labButtons, index, text, canUpgrade);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (_openOverlay != HubOverlay.None || _slideCount <= 0 || _carouselViewport == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(_carouselViewport, eventData.position,
                eventData.pressEventCamera, out Vector2 local))
        {
            _isDragging = false;
            return;
        }

        _isDragging = true;
        _dragStartLocalX = local.x;
        _dragLocalDelta = 0f;
        _smoothVelocity = 0f;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!_isDragging || _carouselViewport == null)
        {
            return;
        }

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_carouselViewport, eventData.position,
                eventData.pressEventCamera, out Vector2 local))
        {
            _dragLocalDelta = local.x - _dragStartLocalX;
            // 손가락을 따라 슬라이드가 바로 움직이도록 드래그 중에는 여기서 레이아웃을 갱신한다.
            ApplySlideLayout(GetVisualPosition());
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!_isDragging)
        {
            return;
        }

        _isDragging = false;
        float dragged = _dragLocalDelta / _slideSpacing;
        _dragLocalDelta = 0f;
        // 드래그한 만큼 표시 위치를 접어 넣어야 목표 인덱스가 바뀌어도 스냅 애니메이션이 끊기지 않는다.
        _displayPosition -= dragged;
        _lastLaidOutPosition = float.NaN;

        int direction = 0;
        if (dragged > _swipeThreshold)
        {
            direction = -1; // 오른쪽으로 끌면 이전 광산
        }
        else if (dragged < -_swipeThreshold)
        {
            direction = 1; // 왼쪽으로 끌면 다음 광산
        }

        if (direction != 0)
        {
            CarouselStepRequested?.Invoke(direction);
        }
        else
        {
            _targetPosition = Mathf.Round(_targetPosition);
        }

        ApplySlideLayout(GetVisualPosition());
    }

    private void Update()
    {
        if (_slideCount <= 0 || _openOverlay != HubOverlay.None || _isDragging)
        {
            return;
        }

        if (!Mathf.Approximately(_displayPosition, _targetPosition))
        {
            _displayPosition = Mathf.SmoothDamp(_displayPosition, _targetPosition, ref _smoothVelocity,
                _snapSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            if (Mathf.Abs(_displayPosition - _targetPosition) < 0.002f)
            {
                _displayPosition = _targetPosition;
                _smoothVelocity = 0f;
            }
        }

        ApplySlideLayout(_displayPosition);
    }

    private float GetVisualPosition()
    {
        return _displayPosition - (_isDragging ? _dragLocalDelta / _slideSpacing : 0f);
    }

    // 슬라이드를 원형 오프셋(-count/2 .. count/2)으로 배치해 양옆 peek와 끝→처음 순환이 끊기지 않게 한다.
    private void ApplySlideLayout(float visualPosition)
    {
        if (_slideCount <= 0)
        {
            return;
        }

        if (!float.IsNaN(_lastLaidOutPosition) && Mathf.Approximately(_lastLaidOutPosition, visualPosition))
        {
            return;
        }

        _lastLaidOutPosition = visualPosition;
        float half = _slideCount * 0.5f;
        for (int i = 0; i < _slideBackgrounds.Length; i++)
        {
            Image background = _slideBackgrounds[i];
            if (background == null)
            {
                continue;
            }

            RectTransform slide = background.rectTransform;
            bool show = i < _slideCount;
            float offset = show ? Mathf.Repeat(i - visualPosition + half, _slideCount) - half : 0f;
            if (show && Mathf.Abs(offset) >= HiddenSlideOffset)
            {
                show = false;
            }

            if (slide.gameObject.activeSelf != show)
            {
                slide.gameObject.SetActive(show);
            }

            if (!show)
            {
                continue;
            }

            slide.anchoredPosition = new Vector2(offset * _slideSpacing, 0f);
            float scale = Mathf.Lerp(1f, 0.86f, Mathf.Clamp01(Mathf.Abs(offset)));
            slide.localScale = new Vector3(scale, scale, 1f);
        }
    }

    private int WrapIndex(int index)
    {
        if (_slideCount <= 0)
        {
            return 0;
        }

        return ((index % _slideCount) + _slideCount) % _slideCount;
    }

    private static void SetRow(Text[] texts, Button[] buttons, int index, string text, bool canUpgrade)
    {
        if (index < 0 || index >= Mathf.Min(texts.Length, buttons.Length))
        {
            return;
        }

        SetText(texts[index], text);
        if (buttons[index] != null && buttons[index].interactable != canUpgrade)
        {
            buttons[index].interactable = canUpgrade;
        }
    }

    private static void SetText(Text target, string text)
    {
        if (target != null && target.text != text)
        {
            target.text = text;
        }
    }

    private static void SetActive(GameObject target, bool isActive)
    {
        if (target != null && target.activeSelf != isActive)
        {
            target.SetActive(isActive);
        }
    }

    private void Listen(Button button, UnityAction handler)
    {
        if (button != null)
        {
            button.onClick.AddListener(handler);
            _listeners.Add((button, handler));
        }
    }

    private void OnDestroy()
    {
        // 이 뷰에서 연결한 리스너만 제거해 다른 컴포넌트의 연결은 유지한다.
        foreach (var listener in _listeners)
        {
            if (listener.Button != null)
            {
                listener.Button.onClick.RemoveListener(listener.Handler);
            }
        }

        _listeners.Clear();
    }
}
