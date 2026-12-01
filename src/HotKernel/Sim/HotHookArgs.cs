namespace CombatSolver.HotKernel;

/// <summary>
/// Zero-allocation mutable hook payload passed across core engine, power, relic, dominion,
/// enchantment, and affliction hook dispatchers.
/// </summary>
internal ref struct HotHookArgs
{
    public int IntValue;
    public decimal DecimalValue;
    public decimal DecimalMultiplier;
    /// <summary>
    /// Watcher fork：伤害乘法这一轮里「乘到这个监听者之前的伤害」的基数。派发前设成加法之后的伤害，派发后伤害 = RunningDamage × DecimalMultiplier。
    /// 原版监听者只乘 DecimalMultiplier，不动它，所以结果和以前一样；观者的休闲要按当时的伤害算系数，
    /// 它把已经乘过的部分折进 RunningDamage、把 DecimalMultiplier 重置成 1，后面的监听者照常乘。
    /// </summary>
    public decimal RunningDamage;
    public bool BoolFlag;
    public byte ActorSlot;
    public byte TargetSlot;
    public int CardIdx;
    public ushort CardUid;
    public ushort CardDefId;
    public ushort PowerDefId;
    public int Amount;
    public bool IsPoweredAttack;
    public bool IsCardBlock;
    public bool IsUnblockable;
    public bool FromHandDraw;
    public bool CausedByEthereal;
    public bool WasBlockBroken;
    public bool WasFullyBlocked;
    public bool WasTargetKilled;
    public int BlockedDamage;
    public int UnblockedDamage;
    public int BlockGained;
    public byte ResultPile;
    public int PlayCount;
    public int EnergySpent;
    public int StarsSpent;
    public int HandDrawCount;
    public int MaxEnergy;
    public int PlayIndex;
    public bool IsAutoPlay;
    public byte OrbTypeId;
    public int OrbValue;
    public int HealAmount;
    public int EtherealExhaustCount;
    public uint EnemyParticipantMask;
    public HotCombatSide Side;
}
