using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class EncyclopediaView : MonoBehaviour
{
    [Header("Ore Rows")]
    [SerializeField] private OreDataSO[] _ores = Array.Empty<OreDataSO>();
    [SerializeField] private Text[] _oreTexts = Array.Empty<Text>();
    [SerializeField] private Button[] _levelUpButtons = Array.Empty<Button>();
    [SerializeField] private GameObject[] _levelUpBadges = Array.Empty<GameObject>();

    [Header("Level Up All")]
    [SerializeField] private Button _levelUpAllButton;
    [SerializeField] private Text _levelUpAllText;

    private UnityAction[] _rowHandlers = Array.Empty<UnityAction>();

    public event Action<string> OreLevelUpClicked;
    public event Action LevelUpAllClicked;
    public IReadOnlyList<OreDataSO> Ores => _ores ?? Array.Empty<OreDataSO>();

    // 비활성 패널은 Awake 전에도 Presenter에서 초기 표시를 받을 수 있다.
    private int RowCount => Mathf.Min(Mathf.Min(Ores.Count, _oreTexts.Length),
                                      Mathf.Min(_levelUpButtons.Length, _levelUpBadges.Length));

    private void Awake()
    {
        _rowHandlers = new UnityAction[RowCount];
        for (int i = 0; i < _rowHandlers.Length; i++)
        {
            OreDataSO ore = _ores[i];
            if (ore != null && _levelUpButtons[i] != null)
            {
                _rowHandlers[i] = () => OreLevelUpClicked?.Invoke(ore.Id);
                _levelUpButtons[i].onClick.AddListener(_rowHandlers[i]);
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

        if (_oreTexts[index] != null)
        {
            _oreTexts[index].text = text;
        }

        if (_levelUpButtons[index] != null)
        {
            _levelUpButtons[index].interactable = canLevelUp;
        }

        if (_levelUpBadges[index] != null)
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

        if (_levelUpAllText != null)
        {
            _levelUpAllText.text = "Level Up All";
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
    }
}
