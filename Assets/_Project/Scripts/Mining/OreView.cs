using UnityEngine;

public sealed class OreView : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SpriteRenderer _spriteRenderer;

    private OreInstance _instance;
    private Color? _colorBeforeHit;

    private void Awake()
    {
        if (_spriteRenderer == null)
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (_spriteRenderer == null)
        {
            Debug.LogError("OreView에 SpriteRenderer 참조가 필요합니다.", this);
        }
    }

    public void SetWorldScale(float scale)
    {
        // v4: 카메라 orthographic size에 맞춘 광석 월드 크기를 적용해 수량이 늘어도 "점"처럼 보이지 않게 한다.
        if (scale > 0f)
        {
            transform.localScale = Vector3.one * scale;
        }
    }

    public void Bind(OreInstance instance)
    {
        _instance = instance;
        // 풀에서 다시 꺼낸 뷰에 이전 광석의 피격 색이 남지 않게 초기화한다.
        _colorBeforeHit = null;
        if (_instance != null)
        {
            transform.position = _instance.Position;
        }

        Refresh();
    }

    public void Refresh()
    {
        if (_spriteRenderer == null)
        {
            return;
        }

        bool hasData = _instance != null && _instance.Data != null;
        bool isVisible = hasData && _instance.IsAlive;
        _spriteRenderer.sprite = hasData ? _instance.Data.Sprite : null;
        // 표시와 풀의 활성 개수를 분리하기 위해 비활성화는 Release에서만 처리한다.
        _spriteRenderer.enabled = isVisible;

        // 광석의 기본색은 데이터의 틴트이고, 피격 중에만 잠시 빨간색으로 덮는다.
        // 연속 피격 때도 최초 틴트를 보존하고, 타이머 만료나 풀 반환 시 기본색으로 복원한다.
        Color baseColor = hasData ? _instance.Data.TintColor : Color.white;
        if (isVisible && _instance.IsHitHighlighted)
        {
            _colorBeforeHit ??= baseColor;
            _spriteRenderer.color = Color.red;
        }
        else
        {
            _spriteRenderer.color = baseColor;
            _colorBeforeHit = null;
        }
    }
}
