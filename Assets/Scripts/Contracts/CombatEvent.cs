namespace Cd.Combat
{
    public enum FighterId { None, Player, Rival }
    public enum CombatEventKind
    {
        RoundStarted, RoundEnded, Hit, Blocked, GuardBroken,
        BreakthroughCompleted, BreakthroughInterrupted, MatchEnded
    }

    /// <summary>一次性通知。Frame 为整场逻辑帧号，回调时可读取本步最新快照。</summary>
    public readonly struct CombatEvent
    {
        public readonly CombatEventKind Kind;
        public readonly int Frame, RoundNumber;
        public readonly FighterId Source, Target;
        public readonly double Amount;

        public CombatEvent(CombatEventKind kind, int frame, int roundNumber,
            FighterId source = FighterId.None, FighterId target = FighterId.None, double amount = 0)
        {
            Kind = kind;
            Frame = frame;
            RoundNumber = roundNumber;
            Source = source;
            Target = target;
            Amount = amount;
        }
    }
}
