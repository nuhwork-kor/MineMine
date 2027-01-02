using UnityEngine;

// 런을 시작할 때 한 번 계산한 값으로, 런 도중 레벨이 바뀌어도 현재 판에는 영향을 주지 않는다.
public struct EffectiveStats
{
    public float MiningRadius;
    public int TickDamage;
    public float TickInterval;
    public float RunDurationSeconds;
    public int SpawnCount;
    public float SpawnAreaWidth;
    public float SpawnAreaHeight;
    public float Luck;
    public float ValueMultiplier;
    public float CritChance;
    public int BombLevel;

    // v4: 기본 공격력·공속·범위의 중심인 곡괭이. PickaxeSprite는 레벨마다 바뀌는 커서 외형이다.
    public int PickaxeLevel;
    public Sprite PickaxeSprite;

    // v4: 드론 8종 업그레이드(기본 4 + 특수 4).
    public int DroneCount;
    public int DroneDamage;
    public float DroneSpeed;
    public float DroneRadius;
    public float DroneTickInterval;
    public float DroneCritChance;
    public float DroneBonusDropChance;
    public bool DroneSmartTargeting;
    public float OverclockBonusPerStack;
    public int OverclockMaxStacks;
    public float OverclockDurationSeconds;
}
