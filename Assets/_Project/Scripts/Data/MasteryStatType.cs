public enum MasteryStatType
{
    None = 0,
    MiningRadius,
    TickDamage,
    AttackSpeed,
    CritChance,
    MagnetRange,
    ValueMultiplier,
    Luck,
    // 폭탄 스킬 노드 전용 표시 값. 발동은 Week 3에 구현하고 마스터리 패시브 합산에서는 제외한다.
    Bomb,
}
