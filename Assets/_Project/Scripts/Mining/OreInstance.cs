using System;
using UnityEngine;

public sealed class OreInstance
{
    private const float HitHighlightDuration = 0.08f;

    public OreDataSO Data { get; private set; }
    public Vector2 Position { get; private set; }
    public int MaxHp { get; private set; }
    public int CurrentHp { get; private set; }
    public bool IsAlive => CurrentHp > 0;
    public bool IsRareEvent => Data.IsRareEvent;
    public float HitHighlightRemaining { get; private set; }
    public bool IsHitHighlighted => HitHighlightRemaining > 0f;

    public OreInstance(OreDataSO data, Vector2 position)
    {
        Reset(data, position);
    }

    public void Reset(OreDataSO data, Vector2 position)
    {
        if (data == null)
        {
            throw new ArgumentNullException(nameof(data));
        }

        Data = data;
        Position = position;
        MaxHp = data.MaxHp;
        CurrentHp = MaxHp;
        HitHighlightRemaining = 0f;
    }

    public int ApplyDamage(int damage)
    {
        if (!IsAlive || damage <= 0)
        {
            return 0;
        }

        // 초과 피해를 제한해야 실제로 깎인 체력만 후속 로직에 전달할 수 있다.
        int appliedDamage = Math.Min(damage, CurrentHp);
        CurrentHp -= appliedDamage;
        HitHighlightRemaining = HitHighlightDuration;
        return appliedDamage;
    }

    public void Tick(float deltaTime)
    {
        if (deltaTime > 0f)
        {
            HitHighlightRemaining = Math.Max(0f, HitHighlightRemaining - deltaTime);
        }
    }
}
