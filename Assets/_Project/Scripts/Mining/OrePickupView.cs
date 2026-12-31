using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class OrePickupView : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SpriteRenderer _spriteRenderer;

    private void Awake()
    {
        if (_spriteRenderer == null)
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
        }
    }

    public void Bind(OreDataSO data, Vector2 position)
    {
        SetWorldPosition(position);
        // 비활성 프리팹도 첫 활성화 때 Awake에서 렌더러를 확보한다.
        gameObject.SetActive(true);
        _spriteRenderer.sprite = data.Sprite;
    }

    public void SetWorldPosition(Vector2 position)
    {
        transform.position = position;
    }

    public void OnRelease()
    {
        gameObject.SetActive(false);
        if (_spriteRenderer != null)
        {
            _spriteRenderer.sprite = null;
        }

        transform.localPosition = Vector3.zero;
    }
}
