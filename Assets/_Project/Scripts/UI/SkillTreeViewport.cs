using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 노드와 선이 같은 콘텐츠 아래 있으므로 확대·이동 시 연결선을 다시 계산할 필요가 없다.
public sealed class SkillTreeViewport : MonoBehaviour, IScrollHandler, IDragHandler
{
    private const float MinZoom = 0.6f;
    private const float MaxZoom = 1.6f;
    private const float ZoomStep = 0.1f;

    [Header("스킬 트리")]
    [SerializeField] private RectTransform _content;
    [SerializeField] private Button _zoomIn;
    [SerializeField] private Button _zoomOut;

    private RectTransform _viewport;
    private float _zoom = 1f;
    private float _pinchDistance;
    private Vector2 _pinchCenter;
    private bool _ignoreUntilReleased;
    private int _releaseFrame = -1;

    public bool IsPinching => _ignoreUntilReleased || _releaseFrame == Time.frameCount;

    private void Awake()
    {
        _viewport = (RectTransform)transform;
        _zoomIn.onClick.AddListener(ZoomIn);
        _zoomOut.onClick.AddListener(ZoomOut);
    }

    private void OnEnable()
    {
        _ignoreUntilReleased = false;
        _pinchDistance = 0f;
        Vector2 size = _viewport.rect.size;
        Vector2 tree = _content.rect.size;
        float fit = Mathf.Min(size.x / tree.x, size.y / tree.y);
        SetTransform(Mathf.Min(1f, fit), Vector2.zero);
    }

    private void OnDestroy()
    {
        if (_zoomIn != null)
        {
            _zoomIn.onClick.RemoveListener(ZoomIn);
        }

        if (_zoomOut != null)
        {
            _zoomOut.onClick.RemoveListener(ZoomOut);
        }
    }

    private void OnRectTransformDimensionsChange()
    {
        if (_viewport != null && _content != null)
        {
            SetTransform(_zoom, _content.anchoredPosition);
        }
    }

    private void ZoomIn() => Zoom(_zoom + ZoomStep, Vector2.zero, Vector2.zero);
    private void ZoomOut() => Zoom(_zoom - ZoomStep, Vector2.zero, Vector2.zero);

    public void OnScroll(PointerEventData eventData)
    {
        if (eventData.scrollDelta.y != 0f && TryLocalPoint(eventData.position, out Vector2 focus))
        {
            Zoom(_zoom + Mathf.Sign(eventData.scrollDelta.y) * ZoomStep, focus, focus);
            eventData.Use();
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        eventData.eligibleForClick = false;
        if (IsPinching || !TryLocalPoint(eventData.position, out Vector2 current) ||
            !TryLocalPoint(eventData.position - eventData.delta, out Vector2 previous))
        {
            return;
        }

        SetTransform(_zoom, _content.anchoredPosition + current - previous);
    }

    // 허브의 기존 갱신 루프에서 스킬 창이 열린 동안에만 두 손가락을 추적한다.
    public void TickPinch()
    {
        if (!(Pointer.current is Touchscreen screen))
        {
            _pinchDistance = 0f;
            _ignoreUntilReleased = false;
            return;
        }

        int count = 0;
        Vector2 first = Vector2.zero;
        Vector2 second = Vector2.zero;
        foreach (var touch in screen.touches)
        {
            if (!touch.press.isPressed)
            {
                continue;
            }

            count++;
            if (count == 1)
            {
                first = touch.position.ReadValue();
            }
            else
            {
                second = touch.position.ReadValue();
                break;
            }
        }

        if (count < 2)
        {
            _pinchDistance = 0f;
            // 마지막 손가락이 떨어질 때 버튼 클릭으로도 전달되는 것을 막는다.
            if (count == 0 && _ignoreUntilReleased)
            {
                _ignoreUntilReleased = false;
                _releaseFrame = Time.frameCount;
            }

            return;
        }

        if (!TryLocalPoint(first, out Vector2 a) || !TryLocalPoint(second, out Vector2 b) ||
            !_viewport.rect.Contains(a) || !_viewport.rect.Contains(b))
        {
            _pinchDistance = 0f;
            return;
        }

        _ignoreUntilReleased = true;
        float distance = Vector2.Distance(a, b);
        Vector2 center = (a + b) * 0.5f;
        if (_pinchDistance > 1f)
        {
            Zoom(_zoom * distance / _pinchDistance, _pinchCenter, center);
        }

        _pinchDistance = distance;
        _pinchCenter = center;
    }

    private bool TryLocalPoint(Vector2 screenPosition, out Vector2 local)
    {
        // 화면 오버레이 캔버스의 로컬 좌표로 환산해 해상도에 따른 이동량 차이를 없앤다.
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(_viewport, screenPosition, null, out local);
    }

    private void Zoom(float scale, Vector2 from, Vector2 to)
    {
        float target = Mathf.Clamp(scale, MinZoom, MaxZoom);
        SetTransform(target, to + (_content.anchoredPosition - from) * (target / _zoom));
    }

    private void SetTransform(float scale, Vector2 offset)
    {
        _zoom = Mathf.Clamp(scale, MinZoom, MaxZoom);
        Vector2 limit = Vector2.Max(Vector2.zero, (_content.rect.size * _zoom - _viewport.rect.size) * 0.5f);
        _content.localScale = new Vector3(_zoom, _zoom, 1f);
        _content.anchoredPosition = Vector2.Min(limit, Vector2.Max(-limit, offset));
        _zoomIn.interactable = _zoom < MaxZoom;
        _zoomOut.interactable = _zoom > MinZoom;
    }
}
