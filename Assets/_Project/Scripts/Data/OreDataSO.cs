using UnityEngine;

[CreateAssetMenu(fileName = "OreData", menuName = "MineMine/Data/OreData")]
public sealed class OreDataSO : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string _id;
    [SerializeField] private string _displayName;
    [SerializeField] private Sprite _sprite;

    [Header("Mining")]
    [SerializeField, Min(1)] private int _maxHp = 3;
    [SerializeField, Min(0)] private int _value = 1;
    [SerializeField, Min(0f)] private float _spawnWeight = 1f;
    [SerializeField] private bool _isRareEvent;

    [Header("Mastery")]
    [SerializeField, Min(1)] private int _masteryXpPerLevel = 3;
    [SerializeField] private MasteryStatType _masteryStatType = MasteryStatType.None;
    [SerializeField, Min(0f)] private float _masteryBonusPerLevel;

    public string Id => _id;
    public string DisplayName => _displayName;
    public Sprite Sprite => _sprite;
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
