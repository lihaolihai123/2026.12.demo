namespace Cd.Combat
{
    public enum MatchPhase { NotStarted, Playing, Paused, RoundEnded, MatchEnded }
    public enum FighterStateType { Idle, Move, Crouch, Jump, Guard, Attack, HitStun, Breakthrough, Dead }
    public enum MoveId { None, Normal, SkillA, SkillB, SkillC, SkillD, Ultimate, Heavy, Kick, Roundhouse }

    /// <summary>脚底世界坐标，Z 固定为 0。Facing 为 +1 朝右、-1 朝左。</summary>
    public readonly struct FighterSnapshot
    {
        public readonly double X, Y;
        public readonly int Facing, Direction;
        public readonly FighterStateType State;
        public readonly double Hp, Defense, Token;
        public readonly MoveId Move;
        public readonly int ActionFrame, Level;
        public readonly int ComboHits, CancelFrames;
        public readonly double BreakthroughSeconds, SkillDCooldownSeconds, UltimateCooldownSeconds;

        public FighterSnapshot(double x, double y, int facing, FighterStateType state,
            double hp, double defense, double token, MoveId move = MoveId.None,
            int actionFrame = 0, int level = 0, double breakthroughSeconds = 0,
            double skillDCooldownSeconds = 0, double ultimateCooldownSeconds = 0, int direction = 0,
            int comboHits = 0, int cancelFrames = 0)
        {
            X = x;
            Y = y;
            Facing = facing; Direction = direction;
            State = state;
            Hp = hp;
            Defense = defense;
            Token = token;
            Move = move;
            ActionFrame = actionFrame;
            Level = level;
            ComboHits = comboHits;
            CancelFrames = cancelFrames;
            BreakthroughSeconds = breakthroughSeconds;
            SkillDCooldownSeconds = skillDCooldownSeconds;
            UltimateCooldownSeconds = ultimateCooldownSeconds;
        }
    }

    public readonly struct MatchSnapshot
    {
        public readonly MatchPhase Phase;
        public readonly int Frame, RoundNumber, RemainingFrames;
        public readonly int PlayerWins, RivalWins;
        public readonly FighterSnapshot Player, Rival;
        public bool IsRoundOver => Phase == MatchPhase.RoundEnded || Phase == MatchPhase.MatchEnded;
        public FighterId RoundWinner => !IsRoundOver || Player.Hp == Rival.Hp ? FighterId.None :
            Player.Hp > Rival.Hp ? FighterId.Player : FighterId.Rival;
        public double RemainingSeconds => RemainingFrames * MatchRules.StepSeconds;

        public MatchSnapshot(MatchPhase phase, int frame, int roundNumber, int remainingFrames,
            FighterSnapshot player, FighterSnapshot rival, int playerWins = 0, int rivalWins = 0)
        {
            Phase = phase;
            Frame = frame;
            RoundNumber = roundNumber;
            RemainingFrames = remainingFrames;
            Player = player;
            Rival = rival;
            PlayerWins = playerWins;
            RivalWins = rivalWins;
        }
    }
}
