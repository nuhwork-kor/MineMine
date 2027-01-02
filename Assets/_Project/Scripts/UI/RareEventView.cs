using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class RareEventView : MonoBehaviour
{
    private const float DimAlpha = 0.72f;
    private const float MaxScaleIncrease = 0.12f;
    private const float MaxTiltDegrees = 6f;
    private static readonly Color CrackedColor = new Color(1f, 0.4f, 0.32f);

    [Header("Root / Overlay")]
    [SerializeField] private GameObject _root;
    [SerializeField] private Image _dimImage;
    [SerializeField] private Image _oreImage;
    [SerializeField] private Text _titleText;
    [SerializeField] private Text _promptText;
    [SerializeField] private Text _progressText;
    [SerializeField] private Button _tapButton;
    [SerializeField] private GameObject _jackpotPanel;
    [SerializeField] private Text _jackpotText;

    public event Action TapAreaClicked;

    private Color _oreBaseColor = Color.white;

    private void Awake()
    {
        if (_tapButton != null)
        {
            _tapButton.onClick.AddListener(HandleTap);
        }
    }

    private void HandleTap() => TapAreaClicked?.Invoke();

    public void Show(OreDataSO data, int totalTaps)
    {
        if (_dimImage != null)
        {
            Color color = _dimImage.color;
            color.a = DimAlpha;
            _dimImage.color = color;
            _dimImage.raycastTarget = true;
        }

        if (_oreImage != null)
        {
            _oreImage.sprite = data != null ? data.CloseUpSprite : null;
            _oreImage.preserveAspect = true;
            // 전용 클로즈업이 없는 희귀 광석은 맵 스프라이트로 대체되므로 맵과 같은 틴트를 입힌다.
            _oreBaseColor = data != null ? data.TintColor : Color.white;
        }

        SetText(_titleText, "RARE ORE!");
        SetText(_promptText, "Tap to crack!");
        SetText(_jackpotText, "");
        SetCrackStage(0, totalTaps);
        if (_jackpotPanel != null)
        {
            _jackpotPanel.SetActive(false);
        }

        if (_root != null)
        {
            _root.SetActive(true);
        }
    }

    public void SetCrackStage(int stage, int totalTaps)
    {
        SetText(_progressText, $"{stage} / {totalTaps}");
        if (_oreImage == null)
        {
            return;
        }

        // 마지막 균열 단계까지 색과 기울기를 키우되 탭마다 절대값으로 적용해 누적을 피한다.
        float ratio = Mathf.Clamp01(stage / (float)Mathf.Max(1, totalTaps - 1));
        float direction = stage % 2 == 0 ? 1f : -1f;
        _oreImage.color = Color.Lerp(_oreBaseColor, CrackedColor, ratio);
        _oreImage.rectTransform.localScale = Vector3.one * (1f + MaxScaleIncrease * ratio);
        _oreImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, direction * MaxTiltDegrees * ratio);
    }

    public void ShowJackpot(int oreAmount, int bonusXp)
    {
        SetText(_promptText, "");
        SetText(_progressText, "");
        SetText(_jackpotText, $"+{oreAmount} Ore\n+{bonusXp} XP");
        if (_jackpotPanel != null)
        {
            _jackpotPanel.SetActive(true);
        }
    }

    public void Hide()
    {
        if (_root != null)
        {
            _root.SetActive(false);
        }

        if (_jackpotPanel != null)
        {
            _jackpotPanel.SetActive(false);
        }

        if (_oreImage != null)
        {
            _oreImage.sprite = null;
            _oreImage.color = Color.white;
            _oreBaseColor = Color.white;
            _oreImage.rectTransform.localScale = Vector3.one;
            _oreImage.rectTransform.localRotation = Quaternion.identity;
        }

        SetText(_titleText, "");
        SetText(_promptText, "");
        SetText(_progressText, "");
        SetText(_jackpotText, "");
    }

    private static void SetText(Text text, string value)
    {
        if (text != null)
        {
            text.text = value;
            text.gameObject.SetActive(value.Length > 0);
        }
    }

    private void OnDestroy()
    {
        if (_tapButton != null)
        {
            _tapButton.onClick.RemoveListener(HandleTap);
        }
    }
}
