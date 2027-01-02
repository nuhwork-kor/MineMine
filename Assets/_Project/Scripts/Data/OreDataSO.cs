using UnityEngine;

[CreateAssetMenu(fileName = "OreData", menuName = "MineMine/Data/OreData")]
public sealed class OreDataSO : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string _id;
    [SerializeField] private string _displayName;
    [SerializeField] private Sprite _sprite;
    // v4 아트: 도감 카드에 보여 주는 원석(보석) 이미지. 비어 있으면 _sprite로 대체한다.
    [SerializeField] private Sprite _gemSprite;
    // 기존 스프라이트를 여러 광물로 재사용할 때 곱해지는 색조다. 기존 에셋은 흰색 기본값으로 변화 없다.
    [SerializeField] private Color _tintColor = Color.white;

    [Header("Mining")]
    [SerializeField, Min(1)] private int _maxHp = 3;
    [SerializeField, Min(0)] private int _value = 1;
    [SerializeField, Min(0f)] private float _spawnWeight = 1f;
    [SerializeField] private bool _isRareEvent;

    [Header("Mastery")]
    [SerializeField, Min(1)] private int _masteryXpPerLevel = 3;
    [SerializeField] private MasteryStatType _masteryStatType = MasteryStatType.None;
    [SerializeField, Min(0f)] private float _masteryBonusPerLevel;

    [Header("Close-Up (Rare Event)")]
    // 맵 위 광석(_sprite, 32×32)과 화면 가득 클로즈업(1024×1024)의 PPU가 달라 전용 슬롯을 분리한다.
    [SerializeField] private Sprite _closeUpSprite;

    public string Id => _id;
    public string DisplayName => _displayName;
    public Sprite Sprite => _sprite;
    public Sprite GemSprite => _gemSprite != null ? _gemSprite : _sprite;
    public Color TintColor => _tintColor;
    public Sprite CloseUpSprite => _closeUpSprite != null ? _closeUpSprite : _sprite;
    public int MaxHp => _maxHp;
    public int Value => _value;
    public float SpawnWeight => _spawnWeight;
    public bool IsRareEvent => _isRareEvent;
    public int MasteryXpPerLevel => _masteryXpPerLevel;
    public MasteryStatType MasteryStatType => _masteryStatType;
    public float MasteryBonusPerLevel => _masteryBonusPerLevel;

    private void OnValidate()
    {
        _maxHp = Mathf.Max(1, _maxHp);
        _value = Mathf.Max(0, _value);
        _spawnWeight = Mathf.Max(0f, _spawnWeight);
        _masteryXpPerLevel = Mathf.Max(1, _masteryXpPerLevel);
        _masteryBonusPerLevel = Mathf.Max(0f, _masteryBonusPerLevel);
    }
}
