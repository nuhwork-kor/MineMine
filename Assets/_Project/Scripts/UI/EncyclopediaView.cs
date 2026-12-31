using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 광물 도감의 표시와 버튼 클릭 전달만 담당한다. 광산 필터(1~6)로 고른 광산의 광석만 행에 표시하며,
/// 상태 구독·문자열 포맷은 EncyclopediaPresenter가 한다.
/// </summary>
public sealed class EncyclopediaView : MonoBehaviour
{
    [Header("Ore Rows")]
    [SerializeField] private OreDataSO[] _ores = Array.Empty<OreDataSO>();
    [SerializeField] private Text[] _oreTexts = Array.Empty<Text>();
    [SerializeField] private Button[] _levelUpButtons = Array.Empty<Button>();
    [SerializeField] private GameObject[] _levelUpBadges = Array.Empty<GameObject>();

    [Header("Zone Filter")]
    [SerializeField] private Button[] _zoneFilterButtons = Array.Empty<Button>();
    [SerializeField] private Text _zoneProgressText;

    [Header("Level Up All")]
    [SerializeField] private Button _levelUpAllButton;
    [SerializeField] private Text _levelUpAllText;

    private UnityAction[] _rowHandlers = Array.Empty<UnityAction>();
    private UnityAction[] _zoneHandlers = Array.Empty<UnityAction>();

    public event Action<int> OreLevelUpClicked;
    public event Action LevelUpAllClicked;
    public event Action<int> ZoneFilterClicked;
    public IReadOnlyList<OreDataSO> Ores => _ores ?? Array.Empty<OreDataSO>();

    // 비활성 패널은 Awake 전에도 Presenter에서 초기 표시를 받을 수 있다.
    public int RowCount => Mathf.Min(Mathf.Min(Ores.Count, _oreTexts.Length),
                                     Mathf.Min(_levelUpButtons.Length, _levelUpBadges.Length));

    private void Awake()
    {
        _rowHandlers = new UnityAction[RowCount];
        for (int i = 0; i < _rowHandlers.Length; i++)
        {
            int index = i;
            if (_levelUpButtons[i] != null)
            {
                _rowHandlers[i] = () => OreLevelUpClicked?.Invoke(index);
                _levelUpButtons[i].onClick.AddListener(_rowHandlers[i]);
            }
        }

        Button[] zoneButtons = _zoneFilterButtons ?? Array.Empty<Button>();
        _zoneHandlers = new UnityAction[zoneButtons.Length];
        for (int i = 0; i < _zoneHandlers.Length; i++)
        {
            int index = i;
            if (zoneButtons[i] != null)
            {
                _zoneHandlers[i] = () => ZoneFilterClicked?.Invoke(index);
                zoneButtons[i].onClick.AddListener(_zoneHandlers[i]);
            }
        }

        if (_levelUpAllButton != null)
        {
            _levelUpAllButton.onClick.AddListener(HandleLevelUpAll);
        }
    }

    public void SetRow(int index, string text, bool canLevelUp)
    {
        if (index < 0 || index >= RowCount)
        {
            return;
        }

        SetText(_oreTexts[index], text);
        if (_levelUpButtons[index] != null)
        {
            _levelUpButtons[index].interactable = canLevelUp;
        }

        if (_levelUpBadges[index] != null && _levelUpBadges[index].activeSelf != canLevelUp)
        {
            _levelUpBadges[index].SetActive(canLevelUp);
        }
    }

    public void SetLevelUpAll(bool hasAnyLevelUp)
    {
        if (_levelUpAllButton != null)
        {
            _levelUpAllButton.interactable = hasAnyLevelUp;
        }

        SetText(_levelUpAllText, "모두 레벨업");
    }

    public void SetZoneFilter(int zoneCount, int selectedIndex)
    {
        Button[] zoneButtons = _zoneFilterButtons ?? Array.Empty<Button>();
        for (int i = 0; i < zoneButtons.Length; i++)
        {
            Button button = zoneButtons[i];
            if (button == null)
            {
                continue;
            }

            bool shouldShow = i < zoneCount;
            if (button.gameObject.activeSelf != shouldShow)
            {
                button.gameObject.SetActive(shouldShow);
            }

            button.interactable = shouldShow && i != selectedIndex;
        }
    }

    public void SetZoneProgress(string text)
    {
        SetText(_zoneProgressText, text);
    }

    private static void SetText(Text target, string text)
    {
        if (target != null && target.text != text)
        {
            target.text = text;
        }
    }

    private void HandleLevelUpAll() => LevelUpAllClicked?.Invoke();

    private void OnDestroy()
    {
        if (_levelUpAllButton != null)
        {
            _levelUpAllButton.onClick.RemoveListener(HandleLevelUpAll);
        }

        for (int i = 0; i < Mathf.Min(_rowHandlers.Length, _levelUpButtons.Length); i++)
        {
            if (_levelUpButtons[i] != null && _rowHandlers[i] != null)
            {
                _levelUpButtons[i].onClick.RemoveListener(_rowHandlers[i]);
            }
        }

        Button[] zoneButtons = _zoneFilterButtons ?? Array.Empty<Button>();
        for (int i = 0; i < Mathf.Min(_zoneHandlers.Length, zoneButtons.Length); i++)
        {
            if (zoneButtons[i] != null && _zoneHandlers[i] != null)
            {
                zoneButtons[i].onClick.RemoveListener(_zoneHandlers[i]);
            }
        }
    }
}
