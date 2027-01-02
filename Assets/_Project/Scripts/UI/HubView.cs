using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

public enum HubOverlay { None, Pickaxe, Skills, Lab, Encyclopedia }

// 스킬 노드의 표시 상태(MM-18). 색은 View가 이 값으로 칠하고, 판정은 Presenter가 한다.
public enum SkillNodeVisual { Locked, Unlocked, Available, Maxed }

/// <summary>
/// v4 허브 UI(광산 캐러셀 + 하단 4버튼 + 오버레이 4종: 곡괭이·스킬·연구소·도감)의 표시와 입력 전달만 담당한다.
/// - 메인: 6개 광산 정면 입구(entrance)·바닥(floor) 슬라이드 캐러셀, 하단 곡괭이·스킬·연구소·도감 버튼, 우상단 ⚙ 설정.
/// - 연구소: 좌측 드론 카드 / 우측 일반 연구 + 다음 잠긴 광산 해금 카드 / 고정 상세 패널(원석 최대 5줄 + [강화]/[해금]).
/// - 스킬: 연결선·상태 색·남은 스킬 포인트 배지(MM-18 유지).
/// 현재 인덱스·해금 상태·문구·비용 계산은 HubPresenter가 하고, 이 View는 받은 값을 그리기만 한다.
/// </summary>
public sealed class HubView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const float HiddenSlideOffset = 1.51f;
    private const float BlockedSwipeMaxViewportFraction = 1f / 3f;
    private const float SkillNodeBorderThickness = 3f;
    private const float ZoneRevealDuration = 0.7f;
    private static readonly Color LockedTint = new Color(0.55f, 0.55f, 0.6f, 1f);
    private static readonly Color LockedFloorTint = new Color(0.35f, 0.35f, 0.42f, 1f);

    [Header("Root")]
    [SerializeField] private GameObject _root;
    [SerializeField] private Image _entranceBackground;

    [Header("Top-Left Status")]
    [SerializeField] private GameObject _statusBar;
    [SerializeField] private Text _oreTotalText;
    [SerializeField] private Text _playerLevelText;
    [SerializeField] private Text _xpText;
    [SerializeField] private Image _xpBarFill;
    [SerializeField] private Text _skillPointsText;

    [Header("Carousel")]
    [SerializeField] private RectTransform _carouselViewport;
    [SerializeField] private RectTransform _carouselTrack;
    [SerializeField] private Image[] _slideBackgrounds = Array.Empty<Image>();
    [SerializeField] private Image[] _slideFloors = Array.Empty<Image>();
    [SerializeField] private Image[] _slideIcons = Array.Empty<Image>();
    [SerializeField] private Image[] _slideLockIcons = Array.Empty<Image>();
    [Tooltip("입구 스프라이트가 비어 있을 때 쓰는 실루엣 아이콘 스프라이트.")]
    [SerializeField] private Sprite _fallbackIconSprite;
    [Tooltip("잠긴 광산 슬라이드 위에 겹쳐 보여 주는 자물쇠 아이콘(icon_lock).")]
    [SerializeField] private Sprite _lockIconSprite;
    [SerializeField] private Button _prevButton;
    [SerializeField] private Button _nextButton;
    [SerializeField] private Button _zoneActionButton;
    [SerializeField] private Text _zoneActionText;
    [SerializeField] private Text _zoneNameText;
    [SerializeField, Min(1f)] private float _slideSpacing = 720f;
    [SerializeField, Min(0.01f)] private float _snapSmoothTime = 0.14f;
    [Tooltip("드래그 거리가 슬라이드 간격의 이 비율을 넘으면 다음/이전 광산으로 넘긴다.")]
    [SerializeField, Range(0.01f, 0.5f)] private float _swipeThreshold = 0.18f;

    [Header("Bottom Buttons")]
    [SerializeField] private Button _pickaxeButton;
    [SerializeField] private Button _skillsButton;
    [SerializeField] private Button _labButton;
    [SerializeField] private Button _encyclopediaButton;

    [Header("Overlays")]
    [Tooltip("메인 화면 전용 ⚙ 설정 버튼. 오버레이가 열리면 숨기고 닫으면 되돌린다(닫기 버튼과 겹침 방지).")]
    [SerializeField] private Button _settingsButton;
    [SerializeField] private GameObject _pickaxePanel;
    [SerializeField] private GameObject _skillsPanel;
    [SerializeField] private GameObject _labPanel;
    [SerializeField] private GameObject _encyclopediaPanel;
    [SerializeField] private Button _pickaxeCloseButton;
    [SerializeField] private Button _skillsCloseButton;
    [SerializeField] private Button _labCloseButton;
    [SerializeField] private Button _encyclopediaCloseButton;

    [Header("Skills Overlay")]
    [SerializeField] private SkillNodeSO[] _skillNodes = Array.Empty<SkillNodeSO>();
    [SerializeField] private Button[] _skillNodeButtons = Array.Empty<Button>();
    [SerializeField] private Text[] _skillNodeTexts = Array.Empty<Text>();
    [Tooltip("스킬 오버레이 상단의 남은 스킬 포인트 배지(남은 스킬 포인트: N SP).")]
    [SerializeField] private Text _skillPointsBadgeText;
    [Tooltip("선행 연결선을 생성할 컨테이너. SkillsPanel의 첫 자식이어야 노드 카드 뒤에 그려진다.")]
    [SerializeField] private RectTransform _skillLinesRoot;
    [Tooltip("노드 상태 색. 잠금 = 어두운 배경 + 흐린 글씨, 구매 가능 = 밝은 강조 테두리, 마스터 = 완료 색.")]
    [SerializeField] private Color _skillLineLockedColor = new Color32(84, 94, 112, 200);
    [SerializeField] private Color _skillLineUnlockedColor = new Color32(47, 205, 150, 255);
    [SerializeField] private float _skillLineThickness = 6f;
    [SerializeField] private Color _skillNodeLockedBackground = new Color32(13, 17, 25, 255);
    [SerializeField] private Color _skillNodeLockedBorder = new Color32(44, 52, 66, 255);
    [SerializeField] private Color _skillNodeUnlockedBackground = new Color32(27, 41, 59, 255);
    [SerializeField] private Color _skillNodeUnlockedBorder = new Color32(58, 86, 114, 255);
    [SerializeField] private Color _skillNodeAvailableBorder = new Color32(47, 205, 150, 255);
    [SerializeField] private Color _skillNodeMaxedBackground = new Color32(16, 64, 56, 255);
    [SerializeField] private Color _skillNodeMaxedBorder = new Color32(47, 205, 150, 255);
    [SerializeField, Range(0f, 1f)] private float _skillNodeLockedTextAlpha = 0.45f;

    [Header("Lab Overlay (v4: Drones + General Research + Fixed Detail)")]
    [SerializeField] private LabCardView[] _droneCards = Array.Empty<LabCardView>();
    [SerializeField] private LabCardView[] _generalCards = Array.Empty<LabCardView>();
    [SerializeField] private LabCardView _unlockCard;
    [SerializeField] private Text _labDetailTitleText;
    [SerializeField] private Text _labDetailEffectText;
    [SerializeField] private GameObject[] _labDetailCostRows = Array.Empty<GameObject>();
    [SerializeField] private Image[] _labDetailCostIcons = Array.Empty<Image>();
    [SerializeField] private Text[] _labDetailCostTexts = Array.Empty<Text>();
    [SerializeField] private Button _labDetailActionButton;
    [SerializeField] private Text _labDetailActionText;

    private readonly List<(Button Button, UnityAction Handler)> _listeners = new();
    private readonly List<(LabCardView Card, Action Handler)> _cardListeners = new();
    private readonly List<SkillLine> _skillLines = new();
    private Image[] _skillNodeBorders = Array.Empty<Image>();
    private Image[] _skillNodeBodies = Array.Empty<Image>();
    private bool _skillVisualsReady;
    private bool _skillLinesBuilt;
    private bool _skillLinesDirty;
    private int _slideCount;
    private float _displayPosition;
    private float _targetPosition;
    private float _smoothVelocity;
    private float _lastLaidOutPosition = float.NaN;
    private int _revealIndex = -1;
    private float _revealRemaining;
    private bool _isDragging;
    private float _dragStartLocalX;
    private float _dragLocalDelta;
    private bool _canStepPrev = true;
    private bool _canStepNext = true;
    private HubOverlay _openOverlay = HubOverlay.None;

    public event Action<int> CarouselStepRequested;
    public event Action ZoneActionClicked;
    public event Action<HubOverlay> OverlayRequested;
    public event Action<HubOverlay> OverlayChanged;
    public event Action OverlayCloseRequested;
    public event Action<int> SkillNodeClicked;
    public event Action<int> DroneCardClicked;
    public event Action<int> GeneralCardClicked;
    public event Action UnlockCardClicked;
    public event Action LabDetailActionClicked;
    // v4: 광산 해금 연출이 시작될 때(캐러셀이 그 광산으로 이동하며 펄스). 아트/사운드 훅은 이 이벤트에 붙인다.
    public event Action<int> ZoneUnlockRevealStarted;

    public IReadOnlyList<SkillNodeSO> SkillNodes => _skillNodes ?? Array.Empty<SkillNodeSO>();
    public int DroneCardCapacity => _droneCards?.Length ?? 0;
    public int GeneralCardCapacity => _generalCards?.Length ?? 0;
    public int LabCostRowCapacity =>
        Mathf.Min(_labDetailCostRows.Length, Mathf.Min(_labDetailCostIcons.Length, _labDetailCostTexts.Length));

    private struct SkillLine
    {
        public RectTransform Rect;
        public Image Image;
        public int ParentIndex;
        public int ChildIndex;
    }

    private void Awake()
    {
        Listen(_prevButton, () => CarouselStepRequested?.Invoke(-1));
        Listen(_nextButton, () => CarouselStepRequested?.Invoke(1));
        Listen(_zoneActionButton, () => ZoneActionClicked?.Invoke());
        Listen(_pickaxeButton, () => OverlayRequested?.Invoke(HubOverlay.Pickaxe));
        Listen(_skillsButton, () => OverlayRequested?.Invoke(HubOverlay.Skills));
        Listen(_labButton, () => OverlayRequested?.Invoke(HubOverlay.Lab));
        Listen(_encyclopediaButton, () => OverlayRequested?.Invoke(HubOverlay.Encyclopedia));
        Listen(_pickaxeCloseButton, () => OverlayCloseRequested?.Invoke());
        Listen(_skillsCloseButton, () => OverlayCloseRequested?.Invoke());
        Listen(_labCloseButton, () => OverlayCloseRequested?.Invoke());
        Listen(_encyclopediaCloseButton, () => OverlayCloseRequested?.Invoke());
        Listen(_labDetailActionButton, () => LabDetailActionClicked?.Invoke());

        for (int i = 0; i < _skillNodeButtons.Length; i++)
        {
            int index = i;
            Listen(_skillNodeButtons[i], () => SkillNodeClicked?.Invoke(index));
        }

        for (int i = 0; i < _droneCards.Length; i++)
        {
            LabCardView card = _droneCards[i];
            if (card == null)
            {
                continue;
            }

            int index = i;
            Action handler = () => DroneCardClicked?.Invoke(index);
            card.Clicked += handler;
            _cardListeners.Add((card, handler));
        }

        for (int i = 0; i < _generalCards.Length; i++)
        {
            LabCardView card = _generalCards[i];
            if (card == null)
            {
                continue;
            }

            int index = i;
            Action handler = () => GeneralCardClicked?.Invoke(index);
            card.Clicked += handler;
            _cardListeners.Add((card, handler));
        }

        if (_unlockCard != null)
        {
            Action handler = () => UnlockCardClicked?.Invoke();
            _unlockCard.Clicked += handler;
            _cardListeners.Add((_unlockCard, handler));
        }
    }

    public void SetVisible(bool isVisible)
    {
        if (_root != null)
        {
            _root.SetActive(isVisible);
        }
    }

    // v4 원석 직결 경제: 골드 대신 보유 원석 총량을 보여 준다.
    public void SetOreTotal(int total)
    {
        SetText(_oreTotalText, "원석 " + total);
    }

    public void SetSkillPoints(int skillPoints)
    {
        SetText(_skillPointsText, "스킬 포인트 " + skillPoints);
        SetText(_skillPointsBadgeText, "남은 스킬 포인트: " + skillPoints + " SP");
    }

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

    public void SetZoneBackground(Sprite entrance, Color theme)
    {
        // 입구의 색은 유지하되 앞쪽 광산 이름과 버튼이 묻히지 않도록 어둡게 깐다.
        SetCoverImage(_entranceBackground, entrance, Color.Lerp(theme, Color.white, 0.5f));
    }

    private static void SetCoverImage(Image image, Sprite sprite, Color tint)
    {
        if (image == null)
        {
            return;
        }

        if (image.sprite != sprite)
        {
            image.sprite = sprite;
            if (sprite != null && image.TryGetComponent(out AspectRatioFitter fitter))
            {
                fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
            }
        }

        image.enabled = sprite != null;
        SetImageColor(image, tint);
    }

    // 슬라이드 1장: 테마 배경색 + 바닥(floor) 이미지 + 정면 입구(entrance) 이미지 + 잠금 자물쇠(icon_lock).
    public void SetSlide(int index, Color backgroundColor, Sprite floorSprite, Sprite entranceSprite, bool isLocked,
                         Color fallbackIconColor)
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

        if (index < _slideFloors.Length)
        {
            SetCoverImage(_slideFloors[index], floorSprite, isLocked ? LockedFloorTint : Color.white);
        }

        if (index < _slideIcons.Length && _slideIcons[index] != null)
        {
            Image icon = _slideIcons[index];
            Sprite sprite = entranceSprite != null ? entranceSprite : _fallbackIconSprite;
            if (icon.sprite != sprite)
            {
                icon.sprite = sprite;
            }

            // 입구 아트가 있으면 잠긴 광산은 어둡게, 열린 광산은 원본 색으로 표시한다.
            Color color = entranceSprite != null ? (isLocked ? LockedTint : Color.white) : fallbackIconColor;
            if (icon.color != color)
            {
                icon.color = color;
            }
        }

        if (index < _slideLockIcons.Length && _slideLockIcons[index] != null)
        {
            Image lockIcon = _slideLockIcons[index];
            bool showLock = isLocked && _lockIconSprite != null;
            if (lockIcon.sprite != _lockIconSprite)
            {
                lockIcon.sprite = _lockIconSprite;
            }

            if (lockIcon.gameObject.activeSelf != showLock)
            {
                lockIcon.gameObject.SetActive(showLock);
            }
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

    // v4: 연구소에서 해금한 광산으로 캐러셀이 스르륵 이동한 뒤 그 슬라이드를 잠깐 펼치는 해금 연출.
    public void PlayZoneUnlockReveal(int index)
    {
        if (index < 0 || index >= _slideCount)
        {
            return;
        }

        _revealIndex = index;
        _revealRemaining = ZoneRevealDuration;
        _lastLaidOutPosition = float.NaN;
        ZoneUnlockRevealStarted?.Invoke(index);
    }

    public void SetOverlay(HubOverlay overlay)
    {
        bool changed = _openOverlay != overlay;
        _openOverlay = overlay;
        _isDragging = false;
        _dragLocalDelta = 0f;

        SetActive(_pickaxePanel, overlay == HubOverlay.Pickaxe);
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
        SetActive(_pickaxeButton != null ? _pickaxeButton.gameObject : null, showMain);
        SetActive(_skillsButton != null ? _skillsButton.gameObject : null, showMain);
        SetActive(_labButton != null ? _labButton.gameObject : null, showMain);
        SetActive(_encyclopediaButton != null ? _encyclopediaButton.gameObject : null, showMain);
        // ⚙ 설정은 메인 화면 전용이라 오버레이가 열리면 숨겨 닫기 버튼과 겹치지 않게 한다.
        SetActive(_settingsButton != null ? _settingsButton.gameObject : null, showMain);

        if (showMain)
        {
            _lastLaidOutPosition = float.NaN;
            ApplySlideLayout(GetVisualPosition());
        }

        if (overlay == HubOverlay.Skills)
        {
            // 스킬 패널이 실제로 활성화된 뒤 노드 중심 기준으로 연결선을 다시 배치한다.
            EnsureSkillVisuals();
            _skillLinesDirty = true;
            LayoutSkillLines();
        }

        if (changed)
        {
            OverlayChanged?.Invoke(overlay);
        }
    }

    // ---- 연구소 카드 3종 + 고정 상세 패널 ----
    public void SetDroneCardCount(int count)
    {
        SetCardCount(_droneCards, count);
    }

    public void SetDroneCard(int index, Sprite icon, Color fallbackIconColor, string title, string statText, bool selected)
    {
        if (index >= 0 && index < _droneCards.Length && _droneCards[index] != null)
        {
            _droneCards[index].Bind(icon, fallbackIconColor, title, statText, selected);
        }
    }

    public void SetGeneralCardCount(int count)
    {
        SetCardCount(_generalCards, count);
    }

    public void SetGeneralCard(int index, Sprite icon, Color fallbackIconColor, string title, string statText, bool selected)
    {
        if (index >= 0 && index < _generalCards.Length && _generalCards[index] != null)
        {
            _generalCards[index].Bind(icon, fallbackIconColor, title, statText, selected);
        }
    }

    public void SetUnlockCard(bool visible, Sprite icon, Color fallbackIconColor, string title, string statText, bool selected)
    {
        if (_unlockCard == null)
        {
            return;
        }

        _unlockCard.SetVisible(visible);
        if (visible)
        {
            _unlockCard.Bind(icon, fallbackIconColor, title, statText, selected);
        }
    }

    public void SetLabDetail(string title, string effectText)
    {
        SetText(_labDetailTitleText, title);
        SetText(_labDetailEffectText, effectText);
    }

    public void SetLabDetailCostCount(int count)
    {
        int clamped = Mathf.Clamp(count, 0, LabCostRowCapacity);
        for (int i = 0; i < LabCostRowCapacity; i++)
        {
            SetActive(_labDetailCostRows[i], i < clamped);
        }
    }

    public void SetLabDetailCost(int index, Sprite icon, string text)
    {
        if (index < 0 || index >= LabCostRowCapacity)
        {
            return;
        }

        Image iconImage = _labDetailCostIcons[index];
        if (iconImage != null)
        {
            if (iconImage.sprite != icon)
            {
                iconImage.sprite = icon;
            }

            bool visible = icon != null;
            if (iconImage.enabled != visible)
            {
                iconImage.enabled = visible;
            }

            if (iconImage.color != Color.white)
            {
                iconImage.color = Color.white;
            }
        }

        SetText(_labDetailCostTexts[index], text);
    }

    public void SetLabDetailAction(string label, bool interactable)
    {
        SetText(_labDetailActionText, label);
        if (_labDetailActionButton != null && _labDetailActionButton.interactable != interactable)
        {
            _labDetailActionButton.interactable = interactable;
        }
    }

    // 스킬 노드 1개: 문구·상태 색을 칠하고, 이 노드를 선행으로 둔 연결선 색도 함께 바꾼다.
    // isLearned는 "이 노드를 1레벨 이상 습득했는지"로, 연결선 점등 조건(선행 레벨 >= 1)이다.
    public void SetSkillNode(int index, string text, SkillNodeVisual visual, bool isLearned)
    {
        EnsureSkillVisuals();
        int count = Mathf.Min(_skillNodeTexts.Length, _skillNodeButtons.Length);
        if (index < 0 || index >= count)
        {
            return;
        }

        SetText(_skillNodeTexts[index], text);

        Button button = _skillNodeButtons[index];
        bool canBuy = visual == SkillNodeVisual.Available;
        if (button != null && button.interactable != canBuy)
        {
            button.interactable = canBuy;
        }

        ApplySkillNodeStyle(index, visual);
        ApplySkillLineColors(index, isLearned);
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
            float rawDelta = local.x - _dragStartLocalX;
            _dragLocalDelta = ApplyBlockedSwipeResistance(rawDelta);
            // 손가락을 따라 슬라이드가 바로 움직이도록 드래그 중에는 여기서 레이아웃을 갱신한다.
            ApplySlideLayout(GetVisualPosition());
        }
    }

    // 미해금 광산 방향으로는 캐러셀 폭의 최대 1/3까지만 밀리고 점점 저항이 세진다(tanh). 넘어가지는 않는다.
    private float ApplyBlockedSwipeResistance(float rawDelta)
    {
        if (_carouselViewport == null || Mathf.Approximately(rawDelta, 0f))
        {
            return rawDelta;
        }

        // 왼쪽으로 끌면(음수) 다음 광산, 오른쪽으로 끌면(양수) 이전 광산 방향이다.
        bool blocked = rawDelta < 0f ? !_canStepNext : !_canStepPrev;
        if (!blocked)
        {
            return rawDelta;
        }

        float maxOffset = Mathf.Max(0f, _carouselViewport.rect.width * BlockedSwipeMaxViewportFraction);
        if (maxOffset <= 0.01f)
        {
            return 0f;
        }

        float magnitude = Mathf.Abs(rawDelta);
        float resisted = maxOffset * (float)System.Math.Tanh(magnitude / maxOffset);
        return Mathf.Sign(rawDelta) * resisted;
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
        if (dragged > _swipeThreshold && _canStepPrev)
        {
            direction = -1; // 오른쪽으로 끌면 이전 광산
        }
        else if (dragged < -_swipeThreshold && _canStepNext)
        {
            direction = 1; // 왼쪽으로 끌면 다음 광산
        }

        if (direction != 0)
        {
            CarouselStepRequested?.Invoke(direction);
        }
        else
        {
            // 막힌 방향이거나 임계값 미만이면 현재 광산으로 튕겨 돌아간다.
            _targetPosition = Mathf.Round(_targetPosition);
        }

        ApplySlideLayout(GetVisualPosition());
    }

    // 현재 광산 기준 이전/다음 슬라이드가 해금되어 있는지 Presenter가 알려 준다.
    // 막힌 쪽은 화살표 버튼 비활성 + 스와이프를 캐러셀 폭 1/3 지점까지로 제한한다.
    public void SetCarouselStepAvailability(bool canStepPrev, bool canStepNext)
    {
        _canStepPrev = canStepPrev;
        _canStepNext = canStepNext;
        if (_prevButton != null && _prevButton.interactable != canStepPrev)
        {
            _prevButton.interactable = canStepPrev;
        }

        if (_nextButton != null && _nextButton.interactable != canStepNext)
        {
            _nextButton.interactable = canStepNext;
        }
    }

    private void Update()
    {
        // 해상도·캔버스 크기가 바뀌면 스킬 연결선을 노드 중심에 맞춰 다시 그린다.
        if (_skillLinesDirty && _skillsPanel != null && _skillsPanel.activeInHierarchy)
        {
            LayoutSkillLines();
        }

        if (_revealRemaining > 0f)
        {
            _revealRemaining = Mathf.Max(0f, _revealRemaining - Time.unscaledDeltaTime);
            _lastLaidOutPosition = float.NaN;
            if (_revealRemaining <= 0f)
            {
                _revealIndex = -1;
            }
        }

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

    private void OnRectTransformDimensionsChange()
    {
        // 캔버스 리사이즈(16:9 ↔ 4:3, 방향 전환) 시 스킬선을 최신 노드 위치로 다시 맞춘다.
        if (_skillLinesBuilt)
        {
            _skillLinesDirty = true;
        }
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
            if (i == _revealIndex && _revealRemaining > 0f)
            {
                float progress = 1f - _revealRemaining / ZoneRevealDuration;
                scale *= 1f + 0.14f * Mathf.Sin(progress * Mathf.PI);
            }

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

    private void SetCardCount(LabCardView[] cards, int count)
    {
        int clamped = Mathf.Clamp(count, 0, cards.Length);
        for (int i = 0; i < cards.Length; i++)
        {
            if (cards[i] != null)
            {
                cards[i].SetVisible(i < clamped);
            }
        }
    }

    // ---- 스킬 트리 표시: 상태별 테두리/배경/글씨와 선행 연결선 ----
    private void EnsureSkillVisuals()
    {
        if (_skillVisualsReady)
        {
            return;
        }

        _skillVisualsReady = true;
        int count = Mathf.Min(_skillNodeTexts.Length, _skillNodeButtons.Length);
        _skillNodeBorders = new Image[count];
        _skillNodeBodies = new Image[count];
        for (int i = 0; i < count; i++)
        {
            Button button = _skillNodeButtons[i];
            if (button == null)
            {
                continue;
            }

            Image border = button.targetGraphic as Image;
            if (border == null)
            {
                border = button.GetComponent<Image>();
            }

            _skillNodeBorders[i] = border;
            _skillNodeBodies[i] = EnsureSkillNodeBody(button);

            // 상태 색을 직접 칠하므로 비활성(구매 불가) 틴트로 색이 한 번 더 어두워지지 않게 한다.
            ColorBlock colors = button.colors;
            colors.disabledColor = Color.white;
            button.colors = colors;
        }

        BuildSkillLines();
    }

    // 버튼 Image를 테두리로 쓰고, 그 안쪽에 3px 인셋한 배경 Image("Inner")를 한 겹 깐다.
    private static Image EnsureSkillNodeBody(Button button)
    {
        Transform existing = button.transform.Find("Inner");
        if (existing != null)
        {
            if (!existing.TryGetComponent(out Image existingImage))
            {
                existingImage = existing.gameObject.AddComponent<Image>();
            }

            existingImage.raycastTarget = false;
            return existingImage;
        }

        var go = new GameObject("Inner", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(button.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(SkillNodeBorderThickness, SkillNodeBorderThickness);
        rect.offsetMax = new Vector2(-SkillNodeBorderThickness, -SkillNodeBorderThickness);
        rect.SetSiblingIndex(0); // 글씨(Label) 뒤에 깔리도록 첫 자식으로 둔다.
        Image image = go.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private void ApplySkillNodeStyle(int index, SkillNodeVisual visual)
    {
        Color border;
        Color background;
        float textAlpha;
        switch (visual)
        {
            case SkillNodeVisual.Locked:
                border = _skillNodeLockedBorder;
                background = _skillNodeLockedBackground;
                textAlpha = _skillNodeLockedTextAlpha;
                break;
            case SkillNodeVisual.Maxed:
                border = _skillNodeMaxedBorder;
                background = _skillNodeMaxedBackground;
                textAlpha = 1f;
                break;
            case SkillNodeVisual.Available:
                border = _skillNodeAvailableBorder;
                background = _skillNodeUnlockedBackground;
                textAlpha = 1f;
                break;
            default:
                border = _skillNodeUnlockedBorder;
                background = _skillNodeUnlockedBackground;
                textAlpha = 1f;
                break;
        }

        SetImageColor(_skillNodeBorders[index], border);
        SetImageColor(_skillNodeBodies[index], background);

        Text label = _skillNodeTexts[index];
        if (label != null)
        {
            Color textColor = Color.white;
            textColor.a = textAlpha;
            if (label.color != textColor)
            {
                label.color = textColor;
            }
        }
    }

    // 선행 관계(PrerequisiteIds)만으로 선을 만든다.
    // 노드를 추가하거나 선행 관계를 바꿔도 이 코드는 수정할 필요가 없다.
    private void BuildSkillLines()
    {
        if (_skillLinesBuilt)
        {
            return;
        }

        _skillLinesBuilt = true;
        _skillLines.Clear();
        int count = Mathf.Min(Mathf.Min(_skillNodes.Length, _skillNodeButtons.Length), _skillNodeTexts.Length);
        if (count <= 0 || _skillsPanel == null)
        {
            return;
        }

        RectTransform linesRoot = ResolveSkillLinesRoot();
        if (linesRoot == null)
        {
            return;
        }

        // 씬에 남아 있던 자동 생성 선을 정리해 다시 실행해도 중복되지 않게 한다.
        for (int i = linesRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(linesRoot.GetChild(i).gameObject);
        }

        var indexById = new Dictionary<string, int>(count);
        for (int i = 0; i < count; i++)
        {
            SkillNodeSO node = _skillNodes[i];
            if (node != null && !string.IsNullOrEmpty(node.Id) && !indexById.ContainsKey(node.Id))
            {
                indexById.Add(node.Id, i);
            }
        }

        for (int i = 0; i < count; i++)
        {
            SkillNodeSO node = _skillNodes[i];
            if (node == null)
            {
                continue;
            }

            IReadOnlyList<string> prerequisites = node.PrerequisiteIds;
            for (int p = 0; p < prerequisites.Count; p++)
            {
                string prerequisiteId = prerequisites[p];
                if (string.IsNullOrEmpty(prerequisiteId) || !indexById.TryGetValue(prerequisiteId, out int parentIndex))
                {
                    continue;
                }

                CreateSkillLine(linesRoot, parentIndex, i, prerequisiteId, node.Id);
            }
        }

        LayoutSkillLines();
    }

    // 선 컨테이너는 패널 전체에 스트레치하고 피벗을 (0.5, 0.5)로 둔다.
    // 그러면 컨테이너 로컬 원점 = 패널 중심이고, 노드 중심을 InverseTransformPoint로 바꾼 값이 그대로 자식 anchoredPosition이 된다.
    private RectTransform ResolveSkillLinesRoot()
    {
        if (_skillLinesRoot == null)
        {
            _skillLinesRoot = _skillsPanel.transform.Find("SkillLines") as RectTransform;
        }

        if (_skillLinesRoot == null)
        {
            var go = new GameObject("SkillLines", typeof(RectTransform));
            _skillLinesRoot = (RectTransform)go.transform;
            _skillLinesRoot.SetParent(_skillsPanel.transform, false);
        }

        _skillLinesRoot.anchorMin = Vector2.zero;
        _skillLinesRoot.anchorMax = Vector2.one;
        _skillLinesRoot.pivot = new Vector2(0.5f, 0.5f);
        _skillLinesRoot.offsetMin = Vector2.zero;
        _skillLinesRoot.offsetMax = Vector2.zero;
        _skillLinesRoot.localRotation = Quaternion.identity;
        _skillLinesRoot.localScale = Vector3.one;
        // 패널의 첫 자식이어야 노드 카드(뒤 형제) 아래에 그려진다.
        _skillLinesRoot.SetAsFirstSibling();
        return _skillLinesRoot;
    }

    private void CreateSkillLine(RectTransform linesRoot, int parentIndex, int childIndex, string parentId, string childId)
    {
        Button parentButton = _skillNodeButtons[parentIndex];
        Button childButton = _skillNodeButtons[childIndex];
        if (parentButton == null || childButton == null)
        {
            return;
        }

        var go = new GameObject($"Line_{parentId}_{childId}", typeof(RectTransform), typeof(Image));
        var lineRect = (RectTransform)go.transform;
        lineRect.SetParent(linesRoot, false);
        lineRect.anchorMin = new Vector2(0.5f, 0.5f);
        lineRect.anchorMax = new Vector2(0.5f, 0.5f);
        lineRect.pivot = new Vector2(0.5f, 0.5f);
        lineRect.localRotation = Quaternion.identity;

        Image image = go.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = _skillLineLockedColor;
        var line = new SkillLine { Rect = lineRect, Image = image, ParentIndex = parentIndex, ChildIndex = childIndex };
        ApplySkillLineGeometry(line);
        _skillLines.Add(line);
    }

    // 노드가 움직이거나 패널 크기가 바뀌어도 항상 두 노드의 실제 RectTransform 중심점을 선 컨테이너 로컬 좌표로 변환해 다시 잇는다.
    private void LayoutSkillLines()
    {
        _skillLinesDirty = false;
        for (int i = 0; i < _skillLines.Count; i++)
        {
            ApplySkillLineGeometry(_skillLines[i]);
        }
    }

    private void ApplySkillLineGeometry(SkillLine line)
    {
        if (line.Rect == null || line.Image == null || _skillLinesRoot == null || _skillNodeButtons == null ||
            line.ParentIndex < 0 || line.ParentIndex >= _skillNodeButtons.Length ||
            line.ChildIndex < 0 || line.ChildIndex >= _skillNodeButtons.Length)
        {
            return;
        }

        Button parentButton = _skillNodeButtons[line.ParentIndex];
        Button childButton = _skillNodeButtons[line.ChildIndex];
        if (parentButton == null || childButton == null)
        {
            line.Image.enabled = false;
            return;
        }

        var parentRect = (RectTransform)parentButton.transform;
        var childRect = (RectTransform)childButton.transform;
        if (!TryGetSkillLineGeometry(_skillLinesRoot, parentRect, childRect, out Vector2 midpoint, out float angle, out float length))
        {
            line.Image.enabled = false;
            return;
        }

        line.Image.enabled = true;
        line.Rect.sizeDelta = new Vector2(length, _skillLineThickness);
        line.Rect.anchoredPosition = midpoint;
        line.Rect.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    // 두 노드의 실제 RectTransform 중심(rect.center)을 월드로 올린 뒤 선 컨테이너 로컬 좌표로 변환한다.
    // 앵커·피벗·부모 계층·캔버스 스케일과 무관하게 중심과 중심을 정확히 잇는다.
    private static bool TryGetSkillLineGeometry(RectTransform linesRoot, RectTransform parentRect, RectTransform childRect,
        out Vector2 midpoint, out float angle, out float length)
    {
        midpoint = Vector2.zero;
        angle = 0f;
        length = 0f;
        if (linesRoot == null || parentRect == null || childRect == null)
        {
            return false;
        }

        Vector3 fromLocal = linesRoot.InverseTransformPoint(parentRect.TransformPoint(parentRect.rect.center));
        Vector3 toLocal = linesRoot.InverseTransformPoint(childRect.TransformPoint(childRect.rect.center));
        float dx = toLocal.x - fromLocal.x;
        float dy = toLocal.y - fromLocal.y;
        length = Mathf.Sqrt(dx * dx + dy * dy);
        if (length < 0.01f)
        {
            return false;
        }

        midpoint = new Vector2((fromLocal.x + toLocal.x) * 0.5f, (fromLocal.y + toLocal.y) * 0.5f);
        angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
        return true;
    }

    private void ApplySkillLineColors(int parentIndex, bool isLearned)
    {
        Color color = isLearned ? _skillLineUnlockedColor : _skillLineLockedColor;
        for (int i = 0; i < _skillLines.Count; i++)
        {
            if (_skillLines[i].ParentIndex == parentIndex)
            {
                SetImageColor(_skillLines[i].Image, color);
            }
        }
    }

    private static void SetImageColor(Image image, Color color)
    {
        if (image != null && image.color != color)
        {
            image.color = color;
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

        foreach (var listener in _cardListeners)
        {
            if (listener.Card != null)
            {
                listener.Card.Clicked -= listener.Handler;
            }
        }

        _cardListeners.Clear();
    }
}
