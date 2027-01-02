using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// v4.1 광물 도감의 표시와 버튼 클릭 전달만 담당한다.
/// 6열 × 6행 카드 그리드(36칸): 각 칸에 원석(*_gem) 이미지 + 이름 + 레벨 + 진행 게이지(현재/필요),
/// 원석 능력치(예: 공격력 +0.3%/Lv)와 현재 누적 수치(예: 현재 +0.9%)를 함께 보여 준다.
/// 상단 헤더에는 발견률 %와 게이지 바를 둔다(‘레벨업 가능’ 문구 제거).
/// 가득 차면 [레벨업!] 버튼이 나타난다. 하단 [모두 레벨업] 버튼은 오버홀로 밀린 레벨을 한 번에 올린다.
/// 상태 구독·문자열 포맷은 EncyclopediaPresenter가 한다.
/// </summary>
public sealed class EncyclopediaView : MonoBehaviour
{
    [Header("Grid Cells (6 x 6 = 36)")]
    [SerializeField] private GameObject[] _cellRoots = Array.Empty<GameObject>();
    [SerializeField] private Image[] _oreImages = Array.Empty<Image>();
    [SerializeField] private Text[] _nameTexts = Array.Empty<Text>();
    [SerializeField] private Text[] _levelTexts = Array.Empty<Text>();
    [SerializeField] private Text[] _progressTexts = Array.Empty<Text>();
    [SerializeField] private Text[] _statTexts = Array.Empty<Text>();
    [SerializeField] private Text[] _statCurrentTexts = Array.Empty<Text>();
    [SerializeField] private Image[] _gaugeFills = Array.Empty<Image>();
    [SerializeField] private Button[] _levelUpButtons = Array.Empty<Button>();
    [SerializeField] private Text[] _levelUpLabels = Array.Empty<Text>();

    [Header("Header")]
    [SerializeField] private Text _summaryText;
    [SerializeField] private Image _discoveryGaugeFill;

    [Header("Footer")]
    [SerializeField] private Button _levelUpAllButton;
    [SerializeField] private Text _levelUpAllText;

    private UnityAction[] _cellHandlers = Array.Empty<UnityAction>();

    public event Action<int> OreLevelUpClicked;
    public event Action LevelUpAllClicked;

    public int CellCapacity
    {
        get
        {
            int count = _cellRoots.Length;
            count = Mathf.Min(count, _oreImages.Length);
            count = Mathf.Min(count, _nameTexts.Length);
            count = Mathf.Min(count, _levelTexts.Length);
            count = Mathf.Min(count, _progressTexts.Length);
            count = Mathf.Min(count, _statTexts.Length);
            count = Mathf.Min(count, _statCurrentTexts.Length);
            count = Mathf.Min(count, _gaugeFills.Length);
            count = Mathf.Min(count, _levelUpButtons.Length);
            count = Mathf.Min(count, _levelUpLabels.Length);
            return count;
        }
    }

    private void Awake()
    {
        int count = CellCapacity;
        _cellHandlers = new UnityAction[count];
        for (int i = 0; i < count; i++)
        {
            int index = i;
            if (_levelUpButtons[i] != null)
            {
                _cellHandlers[i] = () => OreLevelUpClicked?.Invoke(index);
                _levelUpButtons[i].onClick.AddListener(_cellHandlers[i]);
            }
        }

        if (_levelUpAllButton != null)
        {
            _levelUpAllButton.onClick.AddListener(HandleLevelUpAll);
        }
    }

    // 그리드에 실제로 쓸 칸 수만큼만 켠다(나머지 칸은 숨김).
    public void SetCellCount(int count)
    {
        int clamped = Mathf.Clamp(count, 0, CellCapacity);
        for (int i = 0; i < CellCapacity; i++)
        {
            GameObject cell = _cellRoots[i];
            if (cell != null && cell.activeSelf != i < clamped)
            {
                cell.SetActive(i < clamped);
            }
        }
    }

    public void SetCell(int index, Sprite gemSprite, string name, string levelText, string progressText, float gauge,
                        string statEffectText, string statCurrentText, bool canLevelUp, string levelUpLabel)
    {
        if (index < 0 || index >= CellCapacity)
        {
            return;
        }

        Image oreImage = _oreImages[index];
        if (oreImage != null)
        {
            if (oreImage.sprite != gemSprite)
            {
                oreImage.sprite = gemSprite;
            }

            bool visible = gemSprite != null;
            if (oreImage.enabled != visible)
            {
                oreImage.enabled = visible;
            }

            if (oreImage.color != Color.white)
            {
                oreImage.color = Color.white;
            }
        }

        SetText(_nameTexts[index], name);
        SetText(_levelTexts[index], levelText);
        SetText(_progressTexts[index], progressText);
        SetText(_statTexts[index], statEffectText);
        SetText(_statCurrentTexts[index], statCurrentText);

        Image gaugeFill = _gaugeFills[index];
        if (gaugeFill != null)
        {
            float fill = Mathf.Clamp01(gauge);
            if (!Mathf.Approximately(gaugeFill.fillAmount, fill))
            {
                gaugeFill.fillAmount = fill;
            }
        }

        Button button = _levelUpButtons[index];
        if (button != null)
        {
            if (button.gameObject.activeSelf != canLevelUp)
            {
                button.gameObject.SetActive(canLevelUp);
            }

            if (button.interactable != canLevelUp)
            {
                button.interactable = canLevelUp;
            }

            if (canLevelUp)
            {
                SetText(_levelUpLabels[index], levelUpLabel);
            }
        }
    }

    public void SetSummary(string text)
    {
        SetText(_summaryText, text);
    }

    // 상단 발견률 게이지 바(0~1).
    public void SetDiscoveryGauge(float fill01)
    {
        if (_discoveryGaugeFill != null)
        {
            float fill = Mathf.Clamp01(fill01);
            if (!Mathf.Approximately(_discoveryGaugeFill.fillAmount, fill))
            {
                _discoveryGaugeFill.fillAmount = fill;
            }
        }
    }

    public void SetLevelUpAll(bool hasAnyLevelUp)
    {
        if (_levelUpAllButton != null && _levelUpAllButton.interactable != hasAnyLevelUp)
        {
            _levelUpAllButton.interactable = hasAnyLevelUp;
        }

        SetText(_levelUpAllText, "모두 레벨업");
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

        int count = Mathf.Min(_cellHandlers.Length, _levelUpButtons.Length);
        for (int i = 0; i < count; i++)
        {
            if (_levelUpButtons[i] != null && _cellHandlers[i] != null)
            {
                _levelUpButtons[i].onClick.RemoveListener(_cellHandlers[i]);
            }
        }

        OreLevelUpClicked = null;
        LevelUpAllClicked = null;
    }
}
