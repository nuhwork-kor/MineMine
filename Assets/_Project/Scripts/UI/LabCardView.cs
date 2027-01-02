using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// v4 연구소 카드 1장(아이콘 · 이름 · 현재 → 다음 수치)의 표시와 클릭 전달만 담당한다.
/// 카드 전체가 선택 버튼이며, 선택되면 배경색과 왼쪽 강조 바가 바뀐다.
/// 실제 강화·해금은 카드 선택 후 고정 상세 패널의 [강화]/[해금] 버튼으로만 실행한다(확인 팝업 없음).
/// </summary>
public sealed class LabCardView : MonoBehaviour
{
    [SerializeField] private Image _background;
    [SerializeField] private GameObject _selectionBar;
    [SerializeField] private Image _icon;
    [SerializeField] private Text _nameText;
    [SerializeField] private Text _statText;
    [SerializeField] private Color _normalColor = new Color32(33, 50, 72, 255);
    [SerializeField] private Color _selectedColor = new Color32(15, 117, 105, 255);

    public event Action Clicked;

    private Button _button;

    private void Awake()
    {
        _button = GetComponent<Button>();
        if (_button != null)
        {
            _button.onClick.AddListener(HandleClicked);
        }
    }

    private void OnDestroy()
    {
        if (_button != null)
        {
            _button.onClick.RemoveListener(HandleClicked);
        }

        Clicked = null;
    }

    public void SetVisible(bool isVisible)
    {
        if (gameObject.activeSelf != isVisible)
        {
            gameObject.SetActive(isVisible);
        }
    }

    public void Bind(Sprite icon, Color fallbackIconColor, string title, string statText, bool selected)
    {
        if (_background != null)
        {
            Color color = selected ? _selectedColor : _normalColor;
            if (_background.color != color)
            {
                _background.color = color;
            }
        }

        if (_selectionBar != null)
        {
            bool show = _selectionBar.activeSelf != selected;
            if (show)
            {
                _selectionBar.SetActive(selected);
            }
        }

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

            if (!_icon.enabled)
            {
                _icon.enabled = true;
            }
        }

        SetText(_nameText, title);
        SetText(_statText, statText);
    }

    private void HandleClicked() => Clicked?.Invoke();

    private static void SetText(Text target, string text)
    {
        if (target != null && target.text != text)
        {
            target.text = text;
        }
    }
}
