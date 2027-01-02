using UnityEngine;

/// <summary>
/// 인게임 곡괭이 커서(v4). 터치/드래그 위치에 현재 레벨 곡괭이를 보여 주고,
/// MiningCursorController가 현재 공속(APS) 틱에 맞춰 휘두름 각도를 넘겨준다.
/// 맵이 넓어져 카메라가 줌아웃(orthographicSize 증가)되어도 화면상 크기는 화면 높이 대비 고정 비율을 유지한다.
/// </summary>
public sealed class PickaxeCursorView : MonoBehaviour
{
    [SerializeField] private SpriteRenderer _renderer;
    [Tooltip("화면 높이 대비 곡괭이 크기 비율. orthoSize가 변해도 이 비율을 유지해 절대 작아지지 않는다.")]
    [SerializeField, Range(0.04f, 0.35f)] private float _screenHeightFraction = 0.12f;
    [SerializeField] private int _sortingOrder = 10;

    private Sprite _sprite;

    public void Initialize()
    {
        if (_renderer == null)
        {
            _renderer = GetComponent<SpriteRenderer>();
            if (_renderer == null)
            {
                _renderer = gameObject.AddComponent<SpriteRenderer>();
            }
        }

        _renderer.sortingOrder = _sortingOrder;
        _renderer.enabled = false;
    }

    public void SetSprite(Sprite sprite)
    {
        _sprite = sprite;
        if (_renderer != null && _renderer.sprite != sprite)
        {
            _renderer.sprite = sprite;
        }
    }

    // orthographicSize에 정비례하는 월드 스케일 → 화면 높이 대비 크기는 항상 _screenHeightFraction으로 고정된다.
    public float ComputeWorldScale(float orthographicSize)
    {
        float viewHeight = Mathf.Max(0.01f, orthographicSize) * 2f;
        float targetWorldHeight = viewHeight * _screenHeightFraction;
        float spriteHeight = _sprite != null ? _sprite.bounds.size.y : 1f;
        if (spriteHeight <= 0.0001f)
        {
            spriteHeight = 1f;
        }

        return targetWorldHeight / spriteHeight;
    }

    public void Show(Vector2 worldPosition, float orthographicSize, float swingAngleDegrees)
    {
        if (_renderer == null)
        {
            return;
        }

        transform.position = worldPosition;
        transform.localScale = Vector3.one * ComputeWorldScale(orthographicSize);
        transform.localRotation = Quaternion.Euler(0f, 0f, swingAngleDegrees);
        bool visible = _sprite != null;
        if (_renderer.enabled != visible)
        {
            _renderer.enabled = visible;
        }
    }

    public void Hide()
    {
        if (_renderer != null && _renderer.enabled)
        {
            _renderer.enabled = false;
        }
    }
}
