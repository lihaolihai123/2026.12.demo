using System;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat
{
    internal sealed class Fighter
    {
        public double X, Y;
        // Keep health in hundredths so hit order cannot affect KO or a timeout tie.
        long hpUnits;
        public double Hp => hpUnits / 100.0;
        public int Level => level;
        public bool Charging => state == Breakthrough;
        int facing, direction, frame, stun, recovery, level, charge;
        double defense, token, recoil, hitY;
        bool spent, linked;
        int holdUntil;
        double lift;
        ComboChain combo;
        readonly bool local;
        LocalAttackTiming timing;
        LocalAttackQueue pending;
        int recoveryTicks;
        FighterStateType state;
        Strike strike;

        public Fighter(MatchRules rules, double startX, int facing, int startingLevel)
        {
            X = startX;
            local = rules.LocalAttackTiming;
            this.facing = facing;
            level = startingLevel;
            hpUnits = checked((long)Math.Round(rules.InitialHp * 100, MidpointRounding.AwayFromZero));
            defense = rules.InitialDefense;
            token = rules.InitialToken;
        }

        internal FighterCheckpoint CaptureOnline() => new FighterCheckpoint
        {
            X = X, Y = Y, Facing = facing, Direction = direction, Frame = frame, State = state,
            HpUnits = checked((int)hpUnits), Defense = defense, Token = token, Level = level, Charge = charge,
            Stun = stun, Recovery = recovery, Recoil = recoil, HitY = hitY, Lift = lift, HoldUntil = holdUntil,
            StrikeId = strike.Id, RecoveryTicks = recoveryTicks, Combo = combo, Pending = pending,
            Flags = (spent ? FighterCheckpoint.Spent : 0) | (linked ? FighterCheckpoint.Linked : 0)
        };

        internal void RestoreOnline(in FighterCheckpoint f)
        {
            X = f.X;
            Y = f.Y;
            facing = f.Facing;
            direction = f.Direction;
            frame = f.Frame;
            state = f.State;
            hpUnits = f.HpUnits;
            defense = f.Defense;
            token = f.Token;
            level = f.Level;
            charge = f.Charge;
            stun = f.Stun;
            recovery = f.Recovery;
            recoil = f.Recoil;
            hitY = f.HitY;
            lift = f.Lift;
            holdUntil = f.HoldUntil;
            spent = (f.Flags & FighterCheckpoint.Spent) != 0;
            linked = (f.Flags & FighterCheckpoint.Linked) != 0;
            strike = f.StrikeId == MoveId.None ? default : Strike.Get(f.StrikeId);
            timing = f.StrikeId == MoveId.None ? default : LocalAttackTiming.For(f.StrikeId);
            recoveryTicks = f.RecoveryTicks;
            combo = f.Combo;
            pending = f.Pending;
        }

        void Enter(FighterStateType next)
        {
            if (next != Attack)
            {
                combo = default;
                pending = default;
            }
            state = next;
            frame = 1;
            direction = 0;
        }

        void AttackWith(MoveId move, bool followUp)
        {
            if (!followUp) combo = default;
            linked = followUp;
            if (move == MoveId.Ultimate) token -= 50;
            strike = Strike.Get(move);
            if (local)
            {
                timing = LocalAttackTiming.For(move);
                recoveryTicks = timing.MissRecovery;
            }
            spent = false;
            Enter(Attack);
        }

        // Map the shorter wind-up to the full authored clip and active frames.
        int Startup => local ? (linked ? timing.LinkStart : timing.Start) : strike.LinkStartup;
        int ActiveEnd => Startup + strike.Last - strike.First;
        int AttackFrame => local ? timing.Sample(strike, frame, Startup, recoveryTicks)
            : !linked ? frame : frame >= strike.LinkStartup
            ? strike.First + frame - strike.LinkStartup
            : 1 + (frame - 1) * (strike.First - 1) / (strike.LinkStartup - 1);

        // Called after both fighters advance, before wall and body collision resolution.
        public void FollowThrough(Fighter other)
        {
            if (state != Attack || !linked || frame > Startup || other.state != HitStun) return;
            // A late cancel can outlast the base stun. Hold only until this confirmed link lands.
            if (frame == 1) other.holdUntil = other.frame + Startup - 1;
            double gap = (other.X - X) * facing;
            X += facing * Math.Clamp(gap - .82, 0, local ? .14 : .11);
        }

        public void ClearBufferedAttacks()
        {
            if (local) pending = default;
        }

        const int RecoveryBuffer = 6;

        void AdvanceLocalAttack(MoveId move)
        {
            // A press eight ticks before contact must survive until the tick after contact.
            if (!spent && frame <= ActiveEnd)
                pending.Push(move, ComboChain.BufferFrames + 2);
            else if (combo.Window(frame - 1) > 0)
            {
                pending.Push(move, ComboChain.BufferFrames + 2);
                var next = combo.Request(pending.Take(), frame, token);
                if (next != MoveId.None) AttackWith(next, true);
            }
            else
            {
                if (!spent && frame == ActiveEnd + 1) pending = default;
                if (ActiveEnd + recoveryTicks - frame < RecoveryBuffer)
                    pending.Push(move, RecoveryBuffer + 1);
            }
        }

        public void Advance(InputFrame input, MatchRules rules)
        {
            frame++;
            if (local)
            {
                pending.Advance();
                if (input.Guard || input.ClearAttackBuffer) pending = default;
            }
            if (recovery > 0) recovery--;
            else defense = Math.Min(rules.InitialDefense, defense + .35);

            if (state == HitStun && frame <= Math.Max(stun, holdUntil))
            {
                if (frame <= stun) X += recoil;
                double t = Math.Min(1, (frame - 1.0) / (stun - 1));
                Y = hitY * (1 - t*t) + 4 * lift * t * (1-t);
                return;
            }
            var move = input.UltimatePressed && (token >= 50 || state == Attack) ? MoveId.Ultimate :
                input.RoundhousePressed ? MoveId.Roundhouse : input.HeavyPressed ? MoveId.Heavy :
                input.KickPressed ? MoveId.Kick : input.NormalPressed ? MoveId.Normal : MoveId.None;
            if (local && input.Guard) move = MoveId.None;
            if (local && state == Attack && frame <= ActiveEnd + recoveryTicks)
            {
                AdvanceLocalAttack(move);
                return;
            }
            if (!local && state == Attack && AttackFrame <= strike.Frames)
            {
                var next = combo.Request(move, frame, token);
                if (next != MoveId.None) AttackWith(next, true);
                return;
            }
            if (state == Jump && frame <= 52)
            {
                AirMove(input, rules);
                return;
            }

            if (input.Guard && defense > 0)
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
            if (local)
            {
                pending.Push(move, ComboChain.BufferFrames + 2);
                move = pending.Take();
            }
            if (move != MoveId.None && (move != MoveId.Ultimate || token >= 50))
            {
                AttackWith(move, false);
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
            // Choose the new attack's facing after resolving positions, then lock it.
            if ((state == Attack && frame > 1) || state == HitStun || (state == Jump && Y > 0)) return;
            facing = sign;
            if (state != Idle && state != Move) return;
            int d = Math.Abs(X - oldX) < 1e-9 ? 0 : Math.Sign(X - oldX);
            var next = d == 0 ? Idle : Move;
            if (next != state || d != direction) Enter(next);
            direction = d;
        }

        public Strike? Contact(Fighter other)
        {
            if (spent || state != Attack || AttackFrame < strike.First || AttackFrame > strike.Last) return null;
            double dx = (other.X - X) * facing;
            double height = other.state == Crouch ? 1.13 : 1.57;
            if (dx < 0 || dx > strike.Reach + .21 || strike.Height + .10 < other.Y ||
                strike.Height - .10 > other.Y + height) return null;
            spent = true;
            // Even a late contact must leave a guardable gap after a completed string.
            if (local) recoveryTicks = Math.Max(timing.Recovery, frame - ActiveEnd + strike.Stun - 3);
            return strike;
        }

        public int DamagePercent => combo.NextDamagePercent;

        public ComboChain Confirm(Strike move, CombatEventKind kind, int damageUnits)
        {
            if (move.Id != MoveId.Ultimate) token = Math.Min(100, token + 13);
            if (kind != CombatEventKind.Hit) { combo = default; pending = default; return default; }
            combo.Confirm(move.Id, frame, damageUnits);
            if (local && combo.Window(frame) == 0) pending = default;
            var result = combo;
            // A simultaneous trade still scores, but cannot open a cancel from hit stun.
            if (state != Attack) combo = default;
            return result;
        }

        public CombatEventKind Receive(Strike incoming, int sign, bool powered, int percent)
        {
            bool block = state == Guard;
            if (block)
            {
                recovery = 100;
                defense = Math.Max(0, defense - (incoming.Id == MoveId.Ultimate ? 60 : 25));
            }
            // Percent multipliers are applied together and rounded once to 0.01 HP.
            int damage = incoming.Damage * (powered ? 120 : 100) * (block ? 6 : 100) * percent;
            hpUnits = Math.Max(0L, hpUnits - (damage + 5000) / 10000);
            if (hpUnits == 0) { Enter(Dead); Y = 0; }
            else if (!block || defense == 0)
            {
                if (state == Breakthrough) charge = charge * 9 / 10;
                Enter(HitStun);
                stun = block ? 72 : incoming.Stun;
                holdUntil = 0;
                lift = !block && incoming.Id == MoveId.Heavy && Y < .1 ? .64 : 0;
                hitY = Y;
                double push = incoming.Push;
                if (!block && percent < 100 && (incoming.Id == MoveId.Roundhouse || incoming.Id == MoveId.Ultimate))
                    push += .22;
                recoil = sign * push / (stun - 1);
            }
            return !block ? CombatEventKind.Hit :
                defense == 0 ? CombatEventKind.GuardBroken : CombatEventKind.Blocked;
        }

        public bool Powered => level != 0;
        public FighterSnapshot Snapshot() => new FighterSnapshot(X, Y, facing, state, Hp, defense,
            token, state == Attack ? strike.Id : MoveId.None, state == Attack ? AttackFrame : frame,
            level, charge / 60.0, direction: direction, comboHits: combo.Hits, cancelFrames: combo.Window(frame));
    }
}
