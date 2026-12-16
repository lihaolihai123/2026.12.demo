using System;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat
{
    internal sealed class Fighter
    {
        public double X, Y;
        public double Hp { get; private set; }
        int facing, direction, frame, stun, recovery, level, charge;
        double defense, token, recoil, hitY;
        bool spent;
        FighterStateType state;
        Strike strike;

        public Fighter(MatchRules rules, double startX, int facing)
        {
            X = startX;
            this.facing = facing;
            Hp = rules.InitialHp;
            defense = rules.InitialDefense;
            token = rules.InitialToken;
        }

        void Enter(FighterStateType next)
        {
            state = next;
            frame = 1;
            direction = 0;
        }

        public void Advance(InputFrame input, MatchRules rules)
        {
            frame++;
            if (recovery > 0) recovery--;
            else defense = Math.Min(rules.InitialDefense, defense + .35);

            if (state == HitStun && frame <= stun)
            {
                X += recoil;
                Y = hitY * (1 - Math.Pow((frame - 1.0) / (stun - 1), 2));
                return;
            }
            if (state == Attack && frame <= strike.Frames) return;
            if (state == Jump && frame <= 52)
            {
                AirMove(input, rules);
                return;
            }

            if (input.Guard)
            {
                if (state != Guard) Enter(Guard);
                return;
            }
            if (input.JumpPressed)
            {
                Enter(Jump);
                AirMove(input, rules);
                return;
            }
            var move = input.UltimatePressed && token >= 50 ? MoveId.Ultimate :
                input.RoundhousePressed ? MoveId.Roundhouse : input.HeavyPressed ? MoveId.Heavy :
                input.KickPressed ? MoveId.Kick : input.NormalPressed ? MoveId.Normal : MoveId.None;
            if (move != MoveId.None)
            {
                if (move == MoveId.Ultimate) token -= 50;
                strike = Strike.Get(move);
                spent = false;
                Enter(Attack);
                return;
            }
            if (input.BreakthroughHeld && token >= 100 && level == 0)
            {
                if (state != Breakthrough) Enter(Breakthrough);
                if (++charge >= 180)
                {
                    level = 1;
                    token -= 50;
                    charge = 0;
                    Enter(Idle);
                }
                return;
            }
            if (input.Crouch)
            {
                if (state != Crouch) Enter(Crouch);
                return;
            }
            if (state != Move && state != Idle) Enter(Idle);
            X += input.Horizontal * rules.MoveSpeed * MatchRules.StepSeconds;
        }

        void AirMove(InputFrame input, MatchRules rules)
        {
            double t = frame / 52.0;
            Y = 4 * 1.57 * t * (1 - t);
            X += input.Horizontal * rules.MoveSpeed * MatchRules.StepSeconds;
        }

        public void Orient(int sign, double oldX)
        {
            if (state == Attack || state == HitStun || (state == Jump && Y > 0)) return;
            facing = sign;
            if (state != Idle && state != Move) return;
            int d = Math.Abs(X - oldX) < 1e-9 ? 0 : Math.Sign(X - oldX);
            var next = d == 0 ? Idle : Move;
            if (next != state || d != direction) Enter(next);
            direction = d;
        }

        public Strike? Contact(Fighter other)
        {
            if (spent || state != Attack || frame < strike.First || frame > strike.Last) return null;
            double dx = (other.X - X) * facing;
            double height = other.state == Crouch ? 1.13 : 1.57;
            if (dx < 0 || dx > strike.Reach + .21 || strike.Height + .10 < other.Y ||
                strike.Height - .10 > other.Y + height) return null;
            spent = true;
            return strike;
        }

        public void Reward(Strike move)
        {
            if (move.Id != MoveId.Ultimate) token = Math.Min(100, token + 13);
        }

        public CombatEventKind Receive(Strike incoming, int sign, bool powered)
        {
            bool block = state == Guard;
            if (block)
            {
                recovery = 100;
                defense = Math.Max(0, defense - (incoming.Id == MoveId.Ultimate ? 60 : 25));
            }
            double damage = incoming.Damage * (powered ? 1.2 : 1);
            Hp = Math.Max(0, Hp - Math.Round(block ? damage * .06 : damage, 2));
            if (Hp == 0) { Enter(Dead); Y = 0; }
            else if (!block || defense == 0)
            {
                if (state == Breakthrough) charge = charge * 9 / 10;
                Enter(HitStun);
                stun = block ? 72 : incoming.Stun;
                hitY = Y;
                recoil = sign * incoming.Push / (stun - 1);
            }
            return !block ? CombatEventKind.Hit :
                defense == 0 ? CombatEventKind.GuardBroken : CombatEventKind.Blocked;
        }

        public bool Powered => level != 0;
        public FighterSnapshot Snapshot() => new FighterSnapshot(X, Y, facing, state, Hp, defense,
            token, state == Attack ? strike.Id : MoveId.None, frame, level, charge / 60.0, direction: direction);
    }
}
