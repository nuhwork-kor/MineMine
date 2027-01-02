using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 연구소 카드 1장(아이콘 · 이름 · 현재 → 다음 수치 · 강화 버튼)의 표시와 클릭 전달만 담당한다.
/// 필터·비용·문구 계산은 HubPresenter가 하고, 이 컴포넌트는 받은 값을 그리기만 한다.
/// </summary>
public sealed class LabCardView : MonoBehaviour
{
    [SerializeField] private Image _background;
    [SerializeField] private Image _icon;
    [SerializeField] private Text _nameText;
    [SerializeField] private Text _statText;
    [SerializeField] private Button _buyButton;
    [SerializeField] private Text _buyLabel;

    public event Action Clicked;

    private void Awake()
    {
        if (_buyButton != null)
        {
            _buyButton.onClick.AddListener(HandleBuyClicked);
        }
    }

    private void OnDestroy()
    {
        if (_buyButton != null)
        {
            _buyButton.onClick.RemoveListener(HandleBuyClicked);
        }
    }

    public void SetVisible(bool isVisible)
    {
        if (gameObject.activeSelf != isVisible)
        {
            gameObject.SetActive(isVisible);
        }
    }

    public void Bind(Sprite icon, Color fallbackIconColor, string title, string statText, string buttonLabel, bool canBuy)
    {
        if (_icon != null)
        {
            if (_icon.sprite != icon)
            {
                _icon.sprite = icon;
            }

            // 전용 아이콘이 없으면 분류 색 타일로 자리를 지킨다(아이콘 슬롯은 항상 같은 크기).
            Color iconColor = icon != null ? Color.white : fallbackIconColor;
            if (_icon.color != iconColor)
            {
                _icon.color = iconColor;
            }
        }

        SetText(_nameText, title);
        SetText(_statText, statText);
        SetText(_buyLabel, buttonLabel);
        if (_buyButton != null && _buyButton.interactable != canBuy)
        {
            _buyButton.interactable = canBuy;
        }
    }

    private void HandleBuyClicked() => Clicked?.Invoke();

    private static void SetText(Text target, string text)
    {
        if (target != null && target.text != text)
        {
            target.text = text;
        }
    }
}
