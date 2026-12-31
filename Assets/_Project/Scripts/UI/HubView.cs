using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public enum HubTab { Skills, Drone, Lab, Encyclopedia, Zones }

/// <summary>
/// 허브 UI의 표시와 버튼 클릭 전달만 담당한다. 상태 구독·문자열 포맷은 HubPresenter가 한다.
/// 표시 문구는 한글(MM-16)이며, 코드·저장 식별자(Id)는 바꾸지 않는다.
/// </summary>
public sealed class HubView : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] private GameObject _root;

    [Header("Header")]
    [SerializeField] private Text _goldText;
    [SerializeField] private Text _skillPointsText;
    [SerializeField] private Text _playerLevelText;
    [SerializeField] private Text _xpText;
    [SerializeField] private Image _xpBarFill;
    [SerializeField] private Button _enterMineButton;

    [Header("Header Settings")]
    [SerializeField] private Button _soundButton;
    [SerializeField] private Text _soundLabel;
    [SerializeField] private Button _touchOffsetButton;
    [SerializeField] private Text _touchOffsetLabel;

    [Header("Zone Selector")]
    [SerializeField] private Button _zoneButton;
    [SerializeField] private Text _zoneText;

    [Header("Tabs")]
    [SerializeField] private Button _skillsTabButton;
    [SerializeField] private Button _crewTabButton;
    [SerializeField] private Button _labTabButton;
    [SerializeField] private Button _encyclopediaTabButton;
    [SerializeField] private Button _zonesTabButton;
    [SerializeField] private GameObject _skillsPanel;
    [SerializeField] private GameObject _crewPanel;
    [SerializeField] private GameObject _labPanel;
    [SerializeField] private GameObject _encyclopediaPanel;
    [SerializeField] private GameObject _zonesPanel;

    [Header("Tab 1: Skills")]
    [SerializeField] private SkillNodeSO[] _skillNodes = Array.Empty<SkillNodeSO>();
    [SerializeField] private Button[] _skillNodeButtons = Array.Empty<Button>();
    [SerializeField] private Text[] _skillNodeTexts = Array.Empty<Text>();

    [Header("Tab 2: Drone")]
    [SerializeField] private FacilityUpgradeSO _droneFacility;
    [SerializeField] private Text _droneLevelText;
    [SerializeField] private Text _droneStatsText;
    [SerializeField] private Text _droneButtonText;
    [SerializeField] private Button _droneUpgradeButton;

    [Header("Tab 3: Lab")]
    [SerializeField] private FacilityUpgradeSO[] _labFacilities = Array.Empty<FacilityUpgradeSO>();
    [SerializeField] private Button[] _labButtons = Array.Empty<Button>();
    [SerializeField] private Text[] _labTexts = Array.Empty<Text>();

    [Header("Tab 5: Zones (3x2 Cards)")]
    [SerializeField] private Image[] _zoneCardImages = Array.Empty<Image>();
    [SerializeField] private Text[] _zoneNameTexts = Array.Empty<Text>();
    [SerializeField] private Text[] _zoneStateTexts = Array.Empty<Text>();
    [SerializeField] private Text[] _zoneDetailTexts = Array.Empty<Text>();
    [SerializeField] private Button[] _zoneActionButtons = Array.Empty<Button>();
    [SerializeField] private Text[] _zoneActionTexts = Array.Empty<Text>();

    private readonly List<(Button Button, UnityAction Handler)> _listeners = new();

    public event Action EnterMineClicked;
    public event Action ZoneSelectorClicked;
    public event Action<HubTab> TabSelected;
    public event Action<int> SkillNodeClicked;
    public event Action DroneUpgradeClicked;
    public event Action<int> LabUpgradeClicked;
    public event Action<int> ZoneCardClicked;
    public event Action SoundToggleClicked;
    public event Action TouchOffsetToggleClicked;

    public IReadOnlyList<SkillNodeSO> SkillNodes => _skillNodes ?? Array.Empty<SkillNodeSO>();
    public FacilityUpgradeSO DroneFacility => _droneFacility;
    public IReadOnlyList<FacilityUpgradeSO> LabFacilities => _labFacilities ?? Array.Empty<FacilityUpgradeSO>();

    private void Awake()
    {
        Listen(_enterMineButton, () => EnterMineClicked?.Invoke());
        Listen(_zoneButton, () => ZoneSelectorClicked?.Invoke());
        Listen(_skillsTabButton, () => TabSelected?.Invoke(HubTab.Skills));
        Listen(_crewTabButton, () => TabSelected?.Invoke(HubTab.Drone));
        Listen(_labTabButton, () => TabSelected?.Invoke(HubTab.Lab));
        Listen(_encyclopediaTabButton, () => TabSelected?.Invoke(HubTab.Encyclopedia));
        Listen(_zonesTabButton, () => TabSelected?.Invoke(HubTab.Zones));
        Listen(_droneUpgradeButton, () => DroneUpgradeClicked?.Invoke());
        Listen(_soundButton, () => SoundToggleClicked?.Invoke());
        Listen(_touchOffsetButton, () => TouchOffsetToggleClicked?.Invoke());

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

        for (int i = 0; i < _zoneActionButtons.Length; i++)
        {
            int index = i;
            Listen(_zoneActionButtons[i], () => ZoneCardClicked?.Invoke(index));
        }
    }

    public void SetVisible(bool isVisible)
    {
        if (_root != null)
        {
            _root.SetActive(isVisible);
        }
    }

    public void SetZone(string zoneText, bool isInteractable)
    {
        SetText(_zoneText, zoneText);
        if (_zoneButton != null)
        {
            _zoneButton.interactable = isInteractable;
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
            _xpBarFill.fillAmount = required > 0 ? Mathf.Clamp01(current / (float)required) : 0f;
        }
    }

    public void SetSound(bool isEnabled) => SetText(_soundLabel, isEnabled ? "사운드 ON" : "사운드 OFF");
    public void SetTouchOffset(bool isEnabled) => SetText(_touchOffsetLabel, isEnabled ? "터치 오프셋 ON" : "터치 오프셋 OFF");

    public void SetSelectedTab(HubTab tab)
    {
        SetTab(_skillsPanel, _skillsTabButton, tab == HubTab.Skills);
        SetTab(_crewPanel, _crewTabButton, tab == HubTab.Drone);
        SetTab(_labPanel, _labTabButton, tab == HubTab.Lab);
        SetTab(_encyclopediaPanel, _encyclopediaTabButton, tab == HubTab.Encyclopedia);
        SetTab(_zonesPanel, _zonesTabButton, tab == HubTab.Zones);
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
        if (_droneUpgradeButton != null)
        {
            _droneUpgradeButton.interactable = canUpgrade;
        }
    }

    public void SetLabFacility(int index, string text, bool canUpgrade)
    {
        SetRow(_labTexts, _labButtons, index, text, canUpgrade);
    }

    public void SetZoneCardCount(int count)
    {
        for (int i = 0; i < _zoneCardImages.Length; i++)
        {
            if (_zoneCardImages[i] == null)
            {
                continue;
            }

            bool shouldShow = i < count;
            if (_zoneCardImages[i].gameObject.activeSelf != shouldShow)
            {
                _zoneCardImages[i].gameObject.SetActive(shouldShow);
            }
        }
    }

    public void SetZoneCard(int index, Color themeColor, string zoneName, string stateText, string detailText,
                            string actionLabel, bool canUseAction)
    {
        int count = Mathf.Min(Mathf.Min(_zoneCardImages.Length, _zoneNameTexts.Length),
                              Mathf.Min(_zoneStateTexts.Length, _zoneDetailTexts.Length));
        count = Mathf.Min(count, Mathf.Min(_zoneActionButtons.Length, _zoneActionTexts.Length));
        if (index < 0 || index >= count)
        {
            return;
        }

        if (_zoneCardImages[index] != null && _zoneCardImages[index].color != themeColor)
        {
            _zoneCardImages[index].color = themeColor;
        }

        SetText(_zoneNameTexts[index], zoneName);
        SetText(_zoneStateTexts[index], stateText);
        SetText(_zoneDetailTexts[index], detailText);
        SetText(_zoneActionTexts[index], actionLabel);
        if (_zoneActionButtons[index] != null)
        {
            _zoneActionButtons[index].interactable = canUseAction;
        }
    }

    private static void SetRow(Text[] texts, Button[] buttons, int index, string text, bool canUpgrade)
    {
        if (index < 0 || index >= Mathf.Min(texts.Length, buttons.Length))
        {
            return;
        }

        SetText(texts[index], text);
        if (buttons[index] != null)
        {
            buttons[index].interactable = canUpgrade;
        }
    }

    private static void SetTab(GameObject panel, Button button, bool isSelected)
    {
        if (panel != null)
        {
            panel.SetActive(isSelected);
        }

        if (button != null)
        {
            button.interactable = !isSelected;
        }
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
