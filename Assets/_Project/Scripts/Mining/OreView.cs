using UnityEngine;

public sealed class OreView : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SpriteRenderer _spriteRenderer;

    private OreInstance _instance;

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

    public void Bind(OreInstance instance)
    {
        _instance = instance;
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
        _spriteRenderer.sprite = hasData ? _instance.Data.Sprite : null;
        // 표시와 풀의 활성 개수를 분리하기 위해 비활성화는 Release에서만 처리한다.
        _spriteRenderer.enabled = hasData && _instance.IsAlive;
    }
}
