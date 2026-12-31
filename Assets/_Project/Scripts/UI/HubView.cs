using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public enum HubTab { Skills, Crew, Lab, Encyclopedia }

public sealed class HubView : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] private GameObject _root;

    [Header("Header")]
    [SerializeField] private Text _goldText;
    [SerializeField] private Text _skillPointsText;
    [SerializeField] private Text _playerLevelText;
    [SerializeField] private Button _enterMineButton;

    [Header("Zone Selector")]
    [SerializeField] private Button _zoneButton;
    [SerializeField] private Text _zoneText;

    [Header("Tabs")]
    [SerializeField] private Button _skillsTabButton;
    [SerializeField] private Button _crewTabButton;
    [SerializeField] private Button _labTabButton;
    [SerializeField] private Button _encyclopediaTabButton;
    [SerializeField] private GameObject _skillsPanel;
    [SerializeField] private GameObject _crewPanel;
    [SerializeField] private GameObject _labPanel;
    [SerializeField] private GameObject _encyclopediaPanel;

    [Header("Tab 1: Skills")]
    [SerializeField] private SkillNodeSO[] _skillNodes = Array.Empty<SkillNodeSO>();
    [SerializeField] private Button[] _skillNodeButtons = Array.Empty<Button>();
    [SerializeField] private Text[] _skillNodeTexts = Array.Empty<Text>();

    [Header("Tab 2: Crew")]
    [SerializeField] private FacilityUpgradeSO _droneFacility;
    [SerializeField] private Text _droneLevelText;
    [SerializeField] private Text _droneStatsText;
    [SerializeField] private Text _droneButtonText;
    [SerializeField] private Button _droneUpgradeButton;

    [Header("Tab 3: Lab")]
    [SerializeField] private FacilityUpgradeSO[] _labFacilities = Array.Empty<FacilityUpgradeSO>();
    [SerializeField] private Button[] _labButtons = Array.Empty<Button>();
    [SerializeField] private Text[] _labTexts = Array.Empty<Text>();

    private readonly List<(Button Button, UnityAction Handler)> _listeners = new();

    public event Action EnterMineClicked;
    public event Action ZoneSelectorClicked;
    public event Action<HubTab> TabSelected;
    public event Action<int> SkillNodeClicked;
    public event Action DroneUpgradeClicked;
    public event Action<int> LabUpgradeClicked;

    public IReadOnlyList<SkillNodeSO> SkillNodes => _skillNodes ?? Array.Empty<SkillNodeSO>();
    public FacilityUpgradeSO DroneFacility => _droneFacility;
    public IReadOnlyList<FacilityUpgradeSO> LabFacilities => _labFacilities ?? Array.Empty<FacilityUpgradeSO>();

    private void Awake()
    {
        Listen(_enterMineButton, () => EnterMineClicked?.Invoke());
        Listen(_zoneButton, () => ZoneSelectorClicked?.Invoke());
        Listen(_skillsTabButton, () => TabSelected?.Invoke(HubTab.Skills));
        Listen(_crewTabButton, () => TabSelected?.Invoke(HubTab.Crew));
        Listen(_labTabButton, () => TabSelected?.Invoke(HubTab.Lab));
        Listen(_encyclopediaTabButton, () => TabSelected?.Invoke(HubTab.Encyclopedia));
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

    public void SetZone(string zoneText, bool isInteractable)
    {
        SetText(_zoneText, zoneText);
        if (_zoneButton != null)
        {
            _zoneButton.interactable = isInteractable;
        }
    }

    public void SetGold(int gold) => SetText(_goldText, "Gold " + gold);
    public void SetSkillPoints(int skillPoints) => SetText(_skillPointsText, "Skill Points " + skillPoints);
    public void SetPlayerLevel(int level) => SetText(_playerLevelText, "Player Lv " + level);

    public void SetSelectedTab(HubTab tab)
    {
        SetTab(_skillsPanel, _skillsTabButton, tab == HubTab.Skills);
        SetTab(_crewPanel, _crewTabButton, tab == HubTab.Crew);
        SetTab(_labPanel, _labTabButton, tab == HubTab.Lab);
        SetTab(_encyclopediaPanel, _encyclopediaTabButton, tab == HubTab.Encyclopedia);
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
