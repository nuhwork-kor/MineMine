using UnityEngine;
using UnityEngine.InputSystem;

public sealed class MiningCursorController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera _camera;
    [SerializeField] private Transform _cursorVisual;

    [Header("Touch Offset")]
    [SerializeField] private LineRenderer _offsetLine;
    [SerializeField] private bool _showOffsetLine = true;

    private MineConfigSO _config;
    private OreSimulationManager _simulation;
    private Vector2 _screenPosition;
    private float _tickTimer;

    public Vector2 CursorWorldPosition { get; private set; }
    public float CurrentRadius { get; private set; }
    public bool IsTouchOffsetEnabled { get; private set; } = true;
    public bool IsPointerHeld { get; private set; }

    public void Initialize(MineConfigSO config, OreSimulationManager simulation, bool isTouchOffsetEnabled = true)
    {
        StopMining();
        if (_camera == null)
        {
            _camera = Camera.main;
        }

        if (config == null || simulation == null || _camera == null || !_camera.orthographic || _cursorVisual == null)
        {
            _config = null;
            Debug.LogError("채굴 설정, 시뮬레이션, 직교 카메라와 커서 링을 연결하세요.", this);
            return;
        }

        _config = config;
        _simulation = simulation;
        IsTouchOffsetEnabled = isTouchOffsetEnabled;
        CurrentRadius = Mathf.Max(config.MinMiningRadius, config.BaseMiningRadius);
        _cursorVisual.localScale = Vector3.one * (CurrentRadius * 2f);
        if (_offsetLine != null)
        {
            _offsetLine.useWorldSpace = true;
            _offsetLine.positionCount = 2;
        }
    }

    public void SetTouchOffsetEnabled(bool isEnabled)
    {
        IsTouchOffsetEnabled = isEnabled;
        if (IsPointerHeld)
        {
            UpdateCursorPosition();
        }
    }

    private void Update()
    {
        Pointer pointer = Pointer.current;
        if (pointer == null || !pointer.press.isPressed || _config == null || _simulation == null || _camera == null)
        {
            if (IsPointerHeld)
            {
                StopMining();
            }

            return;
        }

        _screenPosition = pointer.position.ReadValue();
        UpdateCursorPosition();

        float interval = _config.TickInterval;
        if (!IsPointerHeld || pointer.press.wasPressedThisFrame)
        {
            IsPointerHeld = true;
            _cursorVisual.gameObject.SetActive(true);
            // 누르기 전 프레임의 경과 시간은 빼고 첫 타격만 즉시 처리한다.
            _tickTimer = interval;
        }
        else
        {
            _tickTimer += Time.deltaTime;
        }

        while (interval > 0f && _tickTimer >= interval)
        {
            _tickTimer -= interval;
            _simulation.ApplyDamageInCircle(CursorWorldPosition, CurrentRadius, _config.BaseTickDamage);
        }
    }

    private void UpdateCursorPosition()
    {
        Vector3 cameraPosition = _camera.transform.position;
        Vector2 pointerWorld = _camera.ScreenToWorldPoint(new Vector3(_screenPosition.x, _screenPosition.y, -cameraPosition.z));
        Vector2 center = pointerWorld;
        if (IsTouchOffsetEnabled)
        {
            center.y += _config.TouchOffsetY;
        }

        // 화면 가장자리에서도 판정 범위를 볼 수 있도록 링의 반경만큼 여백을 둔다.
        float halfHeight = _camera.orthographicSize;
        float limitX = Mathf.Max(0f, halfHeight * _camera.aspect - CurrentRadius);
        float limitY = Mathf.Max(0f, halfHeight - CurrentRadius);
        center.x = Mathf.Clamp(center.x, cameraPosition.x - limitX, cameraPosition.x + limitX);
        center.y = Mathf.Clamp(center.y, cameraPosition.y - limitY, cameraPosition.y + limitY);
        CursorWorldPosition = center;
        _cursorVisual.position = center;

        if (_offsetLine != null)
        {
            _offsetLine.enabled = _showOffsetLine && IsTouchOffsetEnabled;
            if (_offsetLine.enabled)
            {
                _offsetLine.SetPosition(0, pointerWorld);
                _offsetLine.SetPosition(1, center);
            }
        }
    }

    private void OnDisable()
    {
        StopMining();
    }

    private void StopMining()
    {
        // 이미 나온 픽업이 계속 흡입되도록 마지막 수집 위치는 유지한다.
        IsPointerHeld = false;
        _tickTimer = 0f;
        if (_cursorVisual != null)
        {
            _cursorVisual.gameObject.SetActive(false);
        }

        if (_offsetLine != null)
        {
            _offsetLine.enabled = false;
        }
    }
}
