using System;
using System.Collections.Generic;
using UnityEngine;

public enum PickaxeSkill
{
    Strike, Lightning, Shatter, Beam, Rockfall, Vortex
}

// 발동 규칙은 씬과 뷰를 몰라도 되며, 공간 조회와 파쇄 정산만 기존 시뮬레이션에 맡긴다.
public interface IPickaxeSkillBoard
{
    bool CanAttack { get; }
    OreInstance FindNextTarget(Vector2 center, float radius, List<OreInstance> visited);
    Vector2 RandomOrePosition();
    Vector2 FindDenseCenter(float radius);
    int ApplyDamageInCircle(Vector2 center, float radius, int damage, int maxTargets = int.MaxValue,
        float beamHalfWidth = 0f, OreInstance only = null);
}

// 피해 순회 중에는 발동만 예약하고, 광석 정리까지 끝난 뒤 같은 프레임에 너비 우선으로 처리한다.
public sealed class PickaxeSkillService
{
    private const int FrameLimit = 12;

    private struct Cast
    {
        public PickaxeSkill Skill;
        public int Depth;
        public int Used;
        public Vector2 Center;
        public OreInstance Source;
    }

    private struct Vortex
    {
        public Cast Origin;
        public float Remaining;
        public float NextPulse;
    }

    private readonly PickaxeSkillTuning _tuning;
    private readonly IPickaxeSkillBoard _board;
    private readonly Func<float> _roll;
    private readonly Cast[] _queue = new Cast[FrameLimit];
    private readonly List<OreInstance> _visited = new(13);
    private Vortex[] _vortices = new Vortex[FrameLimit];
    private int _vortexCount;
    private int _pending;
    private int _lastFrame = -1;
    private int _spent;
    private Cast _parent;
    private EffectiveStats _stats;
    private Rect _area;
    private float _rockfallTimer;
    private float _vortexTimer;
    private float _radius;
    private int _damage;

    public event Action<PickaxeSkill, Vector2, Vector2, float> Effect;
    public bool IsAutoCollecting => _parent.Depth > 0 && _parent.Skill == PickaxeSkill.Vortex;
    private bool CanAttack => _board.CanAttack;

    public PickaxeSkillService(PickaxeSkillTuning tuning, IPickaxeSkillBoard board, Func<float> roll)
    {
        _tuning = tuning;
        _board = board;
        _roll = roll;
    }

    public void BeginRun(EffectiveStats stats, Rect area)
    {
        Clear();
        _stats = stats;
        _area = area;
        // 중심은 항상 판 위 광석의 위치다. 희귀 광석 한 칸까지 미리 확보해 타격 중 확장하지 않는다.
        if (stats.PickaxeStage >= UnlockStage(PickaxeSkill.Vortex) && stats.SpawnCount + 1 > _vortices.Length)
        {
            _vortices = new Vortex[stats.SpawnCount + 1];
        }
        _radius = stats.MiningRadius * stats.SkillRangeMultiplier;
        _damage = Mathf.Max(1, Mathf.RoundToInt(stats.TickDamage * stats.FinalDamageMultiplier * stats.SkillDamageMultiplier));
        _rockfallTimer = Period(PickaxeSkill.Rockfall, _tuning.RockfallPeriod);
        _vortexTimer = Period(PickaxeSkill.Vortex, _tuning.VortexPeriod);
    }

    public void Clear()
    {
        _parent = default;
        _pending = 0;
        _vortexCount = 0;
        _visited.Clear();
        Array.Clear(_queue, 0, _queue.Length);
    }

    // 커서와 자동 발동의 호출 순서, 한 프레임 내 재시작 여부와 관계없이 예산을 공유한다.
    public void BeginFrame(int frame)
    {
        if (_lastFrame != frame)
        {
            _lastFrame = frame;
            _spent = 0;
        }
    }

    private static int UnlockStage(PickaxeSkill skill) => 1 + (int)skill * PickaxeDataSO.StagesPerTier;

    private float Growth(PickaxeSkill skill) =>
        Mathf.InverseLerp(UnlockStage(skill), PickaxeDataSO.StageCount, _stats.PickaxeStage);

    private int Count(PickaxeSkill skill, Vector2Int range) =>
        Mathf.RoundToInt(Mathf.Lerp(range.x, range.y, Growth(skill)));

    private float Period(PickaxeSkill skill, Vector2 range) =>
        Mathf.Lerp(range.x, range.y, Growth(skill)) * _stats.SkillCooldownMultiplier;

    public void OnHit(OreInstance ore)
    {
        if (_spent >= FrameLimit || _parent.Depth >= _stats.MaxChainDepth)
        {
            return;
        }

        float attenuation = Mathf.Pow(0.5f, _parent.Depth);
        Roll(PickaxeSkill.Strike, _tuning.StrikeChance, ore, attenuation);
        Roll(PickaxeSkill.Lightning, _tuning.LightningChance, ore, attenuation);
        if (!ore.IsAlive)
        {
            Roll(PickaxeSkill.Shatter, _tuning.ShatterChance, ore, attenuation);
        }
        Roll(PickaxeSkill.Beam, _tuning.BeamChance, ore, attenuation);
        Roll(PickaxeSkill.Rockfall, _tuning.RockfallChance, ore, attenuation);
        Roll(PickaxeSkill.Vortex, _tuning.VortexChance, ore, attenuation);
    }

    private void Roll(PickaxeSkill skill, float chance, OreInstance ore, float attenuation)
    {
        if (_spent >= FrameLimit || _stats.PickaxeStage < UnlockStage(skill) || (_parent.Used & (1 << (int)skill)) != 0)
        {
            return;
        }

        float probability = Mathf.Clamp01(chance + _stats.SkillChanceBonus) * attenuation;
        if (probability >= 1f || _roll() < probability)
        {
            Enqueue(skill, ore);
        }
    }

    private void Enqueue(PickaxeSkill skill, OreInstance source)
    {
        if (_spent >= FrameLimit)
        {
            return;
        }

        _spent++;
        _queue[_pending++] = new Cast
        {
            Skill = skill,
            Depth = _parent.Depth + 1,
            Used = _parent.Used | (1 << (int)skill),
            Center = source != null ? source.Position : default,
            Source = source
        };
    }

    public void Tick(float deltaTime)
    {
        if (!CanAttack)
        {
            return;
        }

        TickPeriodic(PickaxeSkill.Rockfall, _tuning.RockfallPeriod, ref _rockfallTimer, deltaTime);
        TickPeriodic(PickaxeSkill.Vortex, _tuning.VortexPeriod, ref _vortexTimer, deltaTime);
        for (int i = _vortexCount - 1; i >= 0 && CanAttack; i--)
        {
            ref Vortex vortex = ref _vortices[i];
            vortex.Remaining -= deltaTime;
            vortex.NextPulse -= deltaTime;
            if (vortex.Remaining <= 0f)
            {
                _vortices[i] = _vortices[--_vortexCount];
                continue;
            }

            if (vortex.NextPulse <= 0f)
            {
                vortex.NextPulse += _tuning.VortexInterval;
                // 지속 피해도 최초 발동의 깊이와 사용 이력을 이어받는다.
                _parent = vortex.Origin;
                Pulse();
                _parent = default;
            }
        }
        Resolve();
    }

    private void TickPeriodic(PickaxeSkill skill, Vector2 period, ref float timer, float deltaTime)
    {
        if (_stats.PickaxeStage >= UnlockStage(skill))
        {
            timer -= deltaTime;
            if (timer <= 0f)
            {
                timer = Period(skill, period);
                Enqueue(skill, null);
            }
        }
    }

    public void Resolve()
    {
        // 자식 발동도 배열 끝에 추가된다. 희귀 이벤트로 멈춘 순간 나머지 예약은 폐기한다.
        for (int i = 0; i < _pending && CanAttack; i++)
        {
            _parent = _queue[i];
            Vector2 center = _parent.Center;
            switch (_parent.Skill)
            {
                case PickaxeSkill.Strike:
                    Burst(center, _radius * _tuning.StrikeRadius);
                    break;
                case PickaxeSkill.Lightning:
                    Jump(center);
                    break;
                case PickaxeSkill.Shatter:
                    Burst(center, _radius * _tuning.ShatterRadius, Count(_parent.Skill, _tuning.ShatterTargets));
                    break;
                case PickaxeSkill.Beam:
                    float halfWidth = _radius * _tuning.BeamHalfWidth;
                    Vector2 origin = new Vector2(_area.center.x, center.y);
                    Vector2 edge = Vector2.right * (_area.width * 0.5f);
                    Effect?.Invoke(_parent.Skill, origin - edge, origin + edge, halfWidth);
                    _board.ApplyDamageInCircle(origin, edge.x + halfWidth, _damage, beamHalfWidth: halfWidth);
                    break;
                case PickaxeSkill.Rockfall:
                    int drops = Count(_parent.Skill, _tuning.RockfallCount);
                    for (int j = 0; j < drops && CanAttack; j++)
                    {
                        Burst(_board.RandomOrePosition(), _radius * _tuning.RockfallRadius);
                    }
                    break;
                case PickaxeSkill.Vortex:
                    _parent.Center = _board.FindDenseCenter(_radius * _tuning.VortexRadius);
                    _parent.Source = null;
                    StartVortex();
                    Pulse();
                    break;
            }
        }
        _parent = default;
        _pending = 0;
    }

    private void Jump(Vector2 center)
    {
        _visited.Clear();
        _visited.Add(_parent.Source);
        int jumps = Count(PickaxeSkill.Lightning, _tuning.LightningTargets);
        for (int i = 0; i < jumps && CanAttack; i++)
        {
            OreInstance target = _board.FindNextTarget(center, _radius * _tuning.JumpRadius, _visited);
            if (target == null)
            {
                if (i == 0)
                {
                    Effect?.Invoke(_parent.Skill, center, center + Vector2.up * _radius, _radius);
                }
                break;
            }

            _visited.Add(target);
            Effect?.Invoke(_parent.Skill, center, target.Position, _radius);
            center = target.Position;
            _board.ApplyDamageInCircle(center, 0.01f, _damage, only: target);
        }
    }

    private void StartVortex()
    {
        // 같은 밀집 지점에 다시 발동하면 지속 시간을 갱신한다.
        int index = 0;
        while (index < _vortexCount && _vortices[index].Origin.Center != _parent.Center)
        {
            index++;
        }
        if (index == _vortexCount)
        {
            if (_vortexCount == _vortices.Length)
            {
                return;
            }
            _vortexCount++;
        }

        _vortices[index] = new Vortex
        {
            Origin = _parent,
            Remaining = _tuning.VortexDuration,
            NextPulse = _tuning.VortexInterval
        };
    }

    private void Pulse() => Burst(_parent.Center, _radius * _tuning.VortexRadius);

    private void Burst(Vector2 center, float radius, int maxTargets = int.MaxValue)
    {
        Effect?.Invoke(_parent.Skill, center, center, radius);
        _board.ApplyDamageInCircle(center, radius, _damage, maxTargets);
    }
}
