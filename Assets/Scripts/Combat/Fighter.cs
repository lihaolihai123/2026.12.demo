using System;

namespace Cd.Combat
{
    /// <summary>一名角色的小局数据。外部通过 FighterSnapshot 读取。</summary>
    internal sealed class Fighter
    {
        public double X { get; private set; }
        public int Facing { get; }
        public double Hp { get; }
        public double Defense { get; }
        public double Token { get; }
        public FighterStateType State { get; private set; }
        public int ActionFrame { get; private set; }

        public Fighter(MatchRules rules, double startX, int facing)
        {
            X = startX;
            Facing = facing;
            Hp = rules.InitialHp;
            Defense = rules.InitialDefense;
            Token = rules.InitialToken;
            State = FighterStateType.Idle;
        }

        public void ApplyPosition(double nextX)
        {
            var nextState = Math.Abs(nextX - X) > 1e-9 ? FighterStateType.Move : FighterStateType.Idle;
            ActionFrame = nextState == State ? ActionFrame + 1 : 1;
            State = nextState;
            X = nextX;
        }

        public FighterSnapshot Snapshot() =>
            new FighterSnapshot(X, 0, Facing, State, Hp, Defense, Token, actionFrame: ActionFrame);
    }
}
