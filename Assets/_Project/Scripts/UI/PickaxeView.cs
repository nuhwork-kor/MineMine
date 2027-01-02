using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// v4.1 곡괭이 업그레이드 창(PickaxePanel)의 표시와 입력 전달만 담당한다.
/// 좌측: 현재 장착 곡괭이 큰 이미지 + 능력치(공격력·공속·범위) + 특성(단계·서브레벨·진화 안내).
/// 우측: 필요 원석 세로 1열(최대 5줄, [원석 이미지] 이름 · 보유 / 필요).
/// 하단: [레벨업] 버튼 — 서브레벨이 최대이면 ui_button_evolve 스킨 + [진화!], 최종 최대 레벨이면 MAX.
/// 문구·비용 계산은 PickaxePresenter가 하고 이 View는 받은 값을 그리기만 한다.
/// </summary>
public sealed class PickaxeView : MonoBehaviour
{
    // 에디터 툴의 액션 버튼 높이(420×96)와 같은 값. 스킨 9-slice 테두리 두께 계산에 쓴다.
    public const float ActionButtonArtHeight = 96f;

    [Header("Left (Current Pickaxe)")]
    [SerializeField] private Image _pickaxeImage;
    [SerializeField] private Text _levelTitleText;
    [SerializeField] private Text _statsText;
    [SerializeField] private Text _traitsText;

    [Header("Right (Required Ores, max 5 rows)")]
    [SerializeField] private GameObject[] _costRowRoots = Array.Empty<GameObject>();
    [SerializeField] private Image[] _costIcons = Array.Empty<Image>();
    [SerializeField] private Text[] _costTexts = Array.Empty<Text>();

    [Header("Action Button")]
    [SerializeField] private Button _actionButton;
    [SerializeField] private Image _actionButtonImage;
    [SerializeField] private Text _actionLabel;
    [SerializeField] private Sprite _buttonPrimarySprite;
    [SerializeField] private Sprite _buttonEvolveSprite;

    public event Action LevelUpClicked;

    public int CostRowCapacity =>
        Mathf.Min(_costRowRoots.Length, Mathf.Min(_costIcons.Length, _costTexts.Length));

    private void Awake()
    {
        if (_actionButton != null)
        {
            _actionButton.onClick.AddListener(HandleActionClicked);
        }
    }

    private void OnDestroy()
    {
        if (_actionButton != null)
        {
            _actionButton.onClick.RemoveListener(HandleActionClicked);
        }

        LevelUpClicked = null;
    }

    public void SetPickaxe(Sprite sprite, string levelTitle, string statsText, string traitsText)
    {
        if (_pickaxeImage != null)
        {
            if (_pickaxeImage.sprite != sprite)
            {
                _pickaxeImage.sprite = sprite;
            }

            bool visible = sprite != null;
            if (_pickaxeImage.enabled != visible)
            {
                _pickaxeImage.enabled = visible;
            }

            if (_pickaxeImage.color != Color.white)
            {
                _pickaxeImage.color = Color.white;
            }
        }

        SetText(_levelTitleText, levelTitle);
        SetText(_statsText, statsText);
        SetText(_traitsText, traitsText);
    }

    public void SetCostRowCount(int count)
    {
        int clamped = Mathf.Clamp(count, 0, CostRowCapacity);
        for (int i = 0; i < CostRowCapacity; i++)
        {
            SetActive(_costRowRoots[i], i < clamped);
        }
    }

    public void SetCostRow(int index, Sprite icon, string text)
    {
        if (index < 0 || index >= CostRowCapacity)
        {
            return;
        }

        Image iconImage = _costIcons[index];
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

        SetText(_costTexts[index], text);
    }

    // isEvolve가 켜지면(진화 직전 레벨) ui_button_evolve 스킨으로 바꾼다.
    public void SetAction(string label, bool interactable, bool isEvolve)
    {
        SetText(_actionLabel, label);
        if (_actionButton != null && _actionButton.interactable != interactable)
        {
            _actionButton.interactable = interactable;
        }

        if (_actionButtonImage != null)
        {
            Sprite target = isEvolve && _buttonEvolveSprite != null ? _buttonEvolveSprite : _buttonPrimarySprite;
            if (target != null && _actionButtonImage.sprite != target)
            {
                UiSkin.ApplyButton(_actionButtonImage, target, ActionButtonArtHeight);
            }
        }
    }

    private void HandleActionClicked() => LevelUpClicked?.Invoke();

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
}
