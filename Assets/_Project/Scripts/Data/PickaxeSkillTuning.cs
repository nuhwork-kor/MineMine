using UnityEngine;

[System.Serializable]
public sealed class PickaxeSkillTuning
{
    [SerializeField, Range(0f, 1f)] private float _strikeChance = 0.25f;
    [SerializeField, Range(0f, 1f)] private float _lightningChance = 0.3f;
    [SerializeField, Range(0f, 1f)] private float _shatterChance = 0.35f;
    [SerializeField, Range(0f, 1f)] private float _beamChance = 0.18f;
    [SerializeField, Range(0f, 1f)] private float _rockfallChance = 0.1f;
    [SerializeField, Range(0f, 1f)] private float _vortexChance = 0.06f;
    [SerializeField, Min(0.01f)] private float _strikeRadius = 1.4f;
    [SerializeField, Min(0.01f)] private float _jumpRadius = 2.5f;
    [SerializeField, Min(0.01f)] private float _shatterRadius = 2.2f;
    [SerializeField, Min(0.01f)] private float _beamHalfWidth = 0.35f;
    [SerializeField, Min(0.01f)] private float _rockfallRadius = 1.6f;
    [SerializeField, Min(0.01f)] private float _vortexRadius = 1.8f;
    [SerializeField, Min(0.01f)] private float _vortexDuration = 1.5f;
    [SerializeField, Min(0.01f)] private float _vortexInterval = 0.25f;
    [SerializeField] private Vector2 _rockfallPeriod = new(2.8f, 1.4f);
    [SerializeField] private Vector2 _vortexPeriod = new(5f, 3f);
    [SerializeField] private Vector2Int _lightningTargets = new(4, 12);
    [SerializeField] private Vector2Int _shatterTargets = new(5, 14);
    [SerializeField] private Vector2Int _rockfallCount = new(1, 3);

    public float StrikeChance => _strikeChance;
    public float LightningChance => _lightningChance;
    public float ShatterChance => _shatterChance;
    public float BeamChance => _beamChance;
    public float RockfallChance => _rockfallChance;
    public float VortexChance => _vortexChance;
    public float StrikeRadius => _strikeRadius;
    public float JumpRadius => _jumpRadius;
    public float ShatterRadius => _shatterRadius;
    public float BeamHalfWidth => _beamHalfWidth;
    public float RockfallRadius => _rockfallRadius;
    public float VortexRadius => _vortexRadius;
    public float VortexDuration => _vortexDuration;
    public float VortexInterval => _vortexInterval;
    public Vector2 RockfallPeriod => _rockfallPeriod;
    public Vector2 VortexPeriod => _vortexPeriod;
    public Vector2Int LightningTargets => _lightningTargets;
    public Vector2Int ShatterTargets => _shatterTargets;
    public Vector2Int RockfallCount => _rockfallCount;
}
