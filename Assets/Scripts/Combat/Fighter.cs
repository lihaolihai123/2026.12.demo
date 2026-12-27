using System;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat
{
    internal sealed partial class Fighter
    {
        public double X, Y;
        // Keep health in hundredths so hit order cannot affect KO or a timeout tie.
        long hpUnits;
        public double Hp => hpUnits / 100.0;
        internal void KeepPracticeEnergy(double earned) => token = earned;
        public int Level => level;
        public bool Charging => state == Breakthrough;
        int facing, direction, frame, stun, recovery, level, charge;
        double defense, token, recoil, hitY;
        bool spent, linked;
        int holdUntil;
        double lift;
        ComboChain combo;
        readonly bool local;
        readonly MatchRules ruleset;
        int burstTicks, burstCooldown;
        bool Bursting => burstTicks > 0;
        LocalAttackTiming timing;
        LocalAttackQueue pending;
        DuelAttackBuffer bufferedAttacks;
        int recoveryTicks, linkIndex;
        FighterStateType state;
        Strike strike;

        public Fighter(MatchRules rules, double startX, int facing, int startingLevel, bool fish = false)
        {
            this.fish = fish;
            X = startX;
            local = rules.LocalAttackTiming;
            ruleset = rules;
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
            StrikeId = strike.Id, RecoveryTicks = recoveryTicks, Combo = combo, Pending = bufferedAttacks,
            Timing = timing, AttackIndex = (byte)linkIndex,
            BurstTicks = (ushort)burstTicks, BurstCooldownTicks = (ushort)burstCooldown,
            BufferedFinisher = (byte)bufferedFinisher, MotionStartX = motionStartX, CastOrigin = castOrigin,
            RawDirections = (byte)rawDirections, DirectionTicks = (byte)directionTicks,
            WalkDirection = (sbyte)walkDirection, TakeoffDirection = (sbyte)takeoffDirection,
            QueuedJump = (byte)queuedJump, QueuedJumpDirection = (sbyte)queuedJumpDirection,
            DashAttack = (byte)dashAttack, Reaction = reaction, FlightEnd = (byte)flightEnd,
            DescentStart = (ushort)descentStart, DescentHeight = descentHeight,
            BlockTicks = (byte)blockTicks, BlockDuration = (byte)blockDuration, BlockDistance = blockDistance,
            PreviousDirection = (sbyte)previousDirection, TapDirection = (sbyte)tapDirection,
            TapWindow = (byte)tapWindow, Flight = (byte)flight, JumpBuffer = (byte)jumpBuffer,
            ParryWindow = (byte)parryWindow, ParryCooldown = (byte)parryCooldown, CounterBuffer = (byte)counterBuffer,
            Flags = (ushort)((spent ? FighterCheckpoint.Spent : 0) | (linked ? FighterCheckpoint.Linked : 0) |
                (fish ? FighterCheckpoint.Fish : 0) | (guardHeld ? FighterCheckpoint.GuardHeld : 0) |
                (airUsed ? FighterCheckpoint.AirUsed : 0) | (chasing ? FighterCheckpoint.Chasing : 0) |
                (counterStep ? FighterCheckpoint.CounterStep : 0) | (stepIn ? FighterCheckpoint.StepIn : 0) |
                (wallBounced ? FighterCheckpoint.WallBounced : 0) | (chaseArc ? FighterCheckpoint.ChaseArc : 0) |
                (fellFromAir ? FighterCheckpoint.FellFromAir : 0))
        };

        internal void RestoreOnline(in FighterCheckpoint f)
        {
            fish = f.IsFish;
            previousDirection = f.PreviousDirection;
            tapDirection = f.TapDirection;
            tapWindow = f.TapWindow;
            flight = f.Flight;
            jumpBuffer = f.JumpBuffer;
            parryWindow = f.ParryWindow;
            parryCooldown = f.ParryCooldown;
            counterBuffer = f.CounterBuffer;
            guardHeld = (f.Flags & FighterCheckpoint.GuardHeld) != 0;
            airUsed = (f.Flags & FighterCheckpoint.AirUsed) != 0;
            chasing = (f.Flags & FighterCheckpoint.Chasing) != 0;
            counterStep = (f.Flags & FighterCheckpoint.CounterStep) != 0;
            stepIn = (f.Flags & FighterCheckpoint.StepIn) != 0;
            wallBounced = (f.Flags & FighterCheckpoint.WallBounced) != 0;
            chaseArc = (f.Flags & FighterCheckpoint.ChaseArc) != 0;
            fellFromAir = (f.Flags & FighterCheckpoint.FellFromAir) != 0;
            linkIndex = f.AttackIndex;
            burstTicks = f.BurstTicks;
            burstCooldown = f.BurstCooldownTicks;
            bufferedFinisher = f.BufferedFinisher;
            motionStartX = f.MotionStartX;
            castOrigin = f.CastOrigin;
            rawDirections = f.RawDirections;
            directionTicks = f.DirectionTicks;
            walkDirection = f.WalkDirection;
            takeoffDirection = f.TakeoffDirection;
            queuedJump = f.QueuedJump;
            queuedJumpDirection = f.QueuedJumpDirection;
            dashAttack = (MoveId)f.DashAttack;
            reaction = f.Reaction;
            flightEnd = f.FlightEnd;
            descentStart = f.DescentStart;
            descentHeight = f.DescentHeight;
            blockTicks = f.BlockTicks;
            blockDuration = f.BlockDuration;
            blockDistance = f.BlockDistance;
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
            timing = f.Timing;
            recoveryTicks = f.RecoveryTicks;
            combo = f.Combo;
            bufferedAttacks = f.Pending;
            pending = default;
        }

        void Enter(FighterStateType next, bool chase = false)
        {
            if (ruleset.Techniques)
            {
                if (next != Attack && next != Jump) flight = 0;
                if (next != Attack) counterStep = false;
                jumpBuffer = 0;
            }
            if (next != Attack)
            {
                if (!chase) combo = default;
                ClearPending();
            }
            if (next != Guard) blockTicks = 0;
            if (ruleset.LocalSkills && next is HitStun or Dead or Parry)
            {
                queuedJump = 0;
                dashAttack = MoveId.None;
            }
            reaction = HitReaction.None;
            state = next;
            frame = 1;
            direction = 0;
        }

        void AttackWith(MoveId move, bool followUp)
        {
            if (ruleset.LocalSkills) linkIndex = followUp ? combo.Hits : 0;
            if (!followUp) combo = default;
            else if (ruleset.LocalSkills) bufferedAttacks.BeginLink();
            stepIn = ruleset.LocalSkills && !followUp && state == Move && direction == facing &&
                walkDirection == facing && move is MoveId.Normal or MoveId.Kick;
            linked = followUp;
            counterStep = false;
            if (move == MoveId.Ultimate) token -= ruleset.PulseCost;
            strike = Strike.Get(move);
            if (local)
            {
                timing = LocalAttackTiming.For(move);
                if (ruleset.LocalSkills && followUp && move == MoveId.Normal && combo.Hits >= 2)
                    timing = timing.PunchLink(combo.Hits);
                if (Bursting) timing = timing.Accelerated();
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
            if (ruleset.Techniques && AdvanceSpacing(other)) return;
            if (state != Attack || !linked || frame > Startup || other.state != HitStun) return;
            // A late cancel can outlast the base stun. Hold only until this confirmed link lands.
            if (frame == 1) other.holdUntil = other.frame + Startup - 1;
            double gap = (other.X - X) * facing;
            X += facing * Math.Clamp(gap - .82, 0, local ? .14 : .11);
        }

        public void ClearBufferedAttacks()
        {
            ClearPending();
            bufferedFinisher = 0;
            if (ruleset.LocalSkills) ClearFootwork();
            jumpBuffer = tapWindow = tapDirection = counterBuffer = 0;
        }

        void ClearPending()
        {
            pending = default;
            bufferedAttacks = default;
        }

        const int RecoveryBuffer = 6;
        // A clash commits both players to a longer slide. Accept the next action
        // during its last ten ticks without changing its duration or online timing.
        int RecoveryInputTicks => ruleset.LocalSkills && spent && direction == -facing ? 10 : RecoveryBuffer;

        // Consume the oldest edge first, leaving room for an input on this very tick.
        MoveId NextAttack(MoveId move)
        {
            if (!ruleset.LocalSkills)
            {
                pending.Push(move, ComboChain.BufferFrames + 2);
                return pending.Take();
            }
            if (bufferedAttacks.First == MoveId.None) return move;
            var oldest = bufferedAttacks.Take();
            bufferedAttacks.Push(move, ComboChain.BufferFrames + 2);
            return oldest;
        }

        void AdvanceLocalAttack(MoveId move)
        {
            // A press eight ticks before contact must survive until the tick after contact.
            if (!spent && frame <= ActiveEnd)
            {
                if (ruleset.LocalSkills) bufferedAttacks.Push(move, ComboChain.BufferFrames + 2);
                else pending.Push(move, ComboChain.BufferFrames + 2);
            }
            else if (combo.Window(frame - 1) > 0)
            {
                var next = combo.Request(NextAttack(move), frame, token, ruleset.PulseCost, ruleset.LocalSkills);
                if (next != MoveId.None) AttackWith(next, true);
            }
            else
            {
                if (!spent && frame == ActiveEnd + 1) ClearPending();
                if (ActiveEnd + recoveryTicks - frame < RecoveryInputTicks)
                {
                    if (ruleset.LocalSkills) bufferedAttacks.Push(move, RecoveryInputTicks + 1);
                    else pending.Push(move, RecoveryBuffer + 1);
                }
            }
        }

        bool CanUseSkill => flight == 0 && blockTicks == 0 && (state is Idle or Move or Crouch or Guard or Breakthrough ||
            (state == Attack && (combo.Window(frame) > 0 || frame >= ActiveEnd + recoveryTicks)));

        public void Advance(InputFrame input, MatchRules rules)
        {
            if (burstTicks > 0) burstTicks--;
            if (burstCooldown > 0) burstCooldown--;
            if (rules.LocalSkills && input.BurstPressed && CanUseSkill &&
                burstCooldown == 0 && token >= MatchRules.BurstCost)
            {
                token -= MatchRules.BurstCost;
                burstTicks = MatchRules.BurstDuration;
                burstCooldown = MatchRules.BurstCooldown;
            }
            frame++;
            if (rules.LocalSkills && AdvanceKnockdown(input.Guard))
            {
                // Keep the defense regeneration clock, but never queue buttons on the floor.
                if (recovery > 0) recovery--;
                else defense = Math.Min(rules.InitialDefense, defense + .35);
                return;
            }
            if (rules.LocalSkills) TrackFootwork(ref input);
            if (local)
            {
                if (ruleset.LocalSkills) bufferedAttacks.Advance();
                else pending.Advance();
                if (input.Guard || input.ClearAttackBuffer) ClearPending();
            }
            if (recovery > 0) recovery--;
            else defense = Math.Min(rules.InitialDefense, defense + .35);
            if (rules.Techniques) ReadEdges(input);

            if (state == HitStun && frame <= Math.Max(stun, holdUntil))
            {
                if (ruleset.LocalSkills)
                {
                    AdvanceRecoil();
                    return;
                }
                if (frame <= stun) X += recoil;
                double t = Math.Min(1, (frame - 1.0) / (stun - 1));
                Y = hitY * (1 - t*t) + 4 * lift * t * (1-t);
                return;
            }
            var move = input.UltimatePressed && (token >= rules.PulseCost || state == Attack) ? MoveId.Ultimate :
                input.RoundhousePressed ? MoveId.Roundhouse : input.HeavyPressed ? MoveId.Heavy :
                input.KickPressed ? MoveId.Kick : input.NormalPressed ? MoveId.Normal : MoveId.None;
            if (rules.LocalSkills && blockTicks > 0)
            {
                AdvanceBlock(input, move);
                return;
            }
            if (rules.Techniques && AdvanceTechnique(input, ref move)) return;
            if (local && input.Guard) move = MoveId.None;
            if (local && state == Attack && frame <= ActiveEnd + recoveryTicks)
            {
                AdvanceLocalAttack(move);
                return;
            }
            if (!local && state == Attack && AttackFrame <= strike.Frames)
            {
                var next = combo.Request(move, frame, token, rules.PulseCost);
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
                if (state != Guard)
                {
                    Enter(Guard);
                    if (rules.Techniques && freshGuard && parryCooldown == 0)
                    {
                        parryWindow = 4;
                        parryCooldown = 22;
                    }
                }
                return;
            }
            if (input.JumpPressed)
            {
                Enter(Jump);
                AirMove(input, rules);
                return;
            }
            if (local) move = NextAttack(move);
            if (move != MoveId.None && (move != MoveId.Ultimate || token >= rules.PulseCost))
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
            double stride = rules.LocalSkills && input.Horizontal == facing ? 1.2 : 1;
            X += input.Horizontal * rules.MoveSpeed * stride * (Bursting ? 1.2 : 1) * MatchRules.StepSeconds;
        }

        void AirMove(InputFrame input, MatchRules rules)
        {
            double t = frame / 52.0;
            Y = 4 * 1.57 * t * (1 - t);
            X += input.Horizontal * rules.MoveSpeed * (Bursting ? 1.2 : 1) * MatchRules.StepSeconds;
        }

        public void Orient(int sign, double oldX)
        {
            // Choose the new attack's facing after resolving positions, then lock it.
            if ((state == Attack && frame > 1) || state is HitStun or Dash or Backstep or KnockedDown or GettingUp || (state == Jump && Y > 0)) return;
            facing = sign;
            if (state != Idle && state != Move) return;
            int d = Math.Abs(X - oldX) < 1e-9 ? 0 : Math.Sign(X - oldX);
            var next = d == 0 ? Idle : Move;
            if (next != state || d != direction) Enter(next);
            direction = d;
        }

        public Strike? Contact(Fighter other)
        {
            if (other.ProtectedFromHits) return null;
            if (spent || state != Attack || AttackFrame < strike.First || AttackFrame > strike.Last) return null;
            double dx = (other.X - X) * facing;
            double height = other.state == Crouch ? 1.13 : 1.57;
            double contactHeight = strike.Height + (ruleset.Techniques ? Y : 0);
            if (dx < 0 || dx > strike.Reach + .21 || contactHeight + .10 < other.Y ||
                contactHeight - .10 > other.Y + height) return null;
            spent = true;
            // Even a late contact must leave a guardable gap after a completed string.
            if (local) recoveryTicks = Math.Max(timing.Recovery, frame - ActiveEnd + strike.Stun - 3);
            return strike;
        }

        public int DamagePercent => combo.NextDamagePercent;
        internal int NextHit => combo.Hits + 1;

        public ComboChain Confirm(Strike move, CombatEventKind kind, int damageUnits)
        {
            if (kind == CombatEventKind.Parried) Rebound();
            if (ruleset.LocalSkills && kind == CombatEventKind.Hit && flight > 0)
            {
                if (move.Id == MoveId.AirKick) FinishAirAttack(14);
                else if (move.Id == MoveId.AirPunch && chaseArc) FinishAirAttack(23);
            }
            if (!ruleset.LocalSkills && move.Id != MoveId.Ultimate && kind != CombatEventKind.Parried) token = Math.Min(100, token + 13);
            if (kind != CombatEventKind.Hit) { combo = default; ClearPending(); return default; }
            if (ruleset.LocalSkills && damageUnits > 0)
            {
                int gain = move.Id switch
                {
                    MoveId.Normal => 5, MoveId.Kick => 7,
                    MoveId.Heavy or MoveId.Roundhouse => 10,
                    MoveId.BodyRush or MoveId.Lunge or MoveId.Hammer or MoveId.Sweep => 9,
                    MoveId.Elbow or MoveId.ShinTap or MoveId.AirPunch or MoveId.AirKick => 7,
                    _ => 0
                };
                token = Math.Min(MatchRules.MaxEnergy, token + gain * (Bursting ? 1.5 : 1));
            }
            combo.Confirm(move.Id, frame, damageUnits);
            if (local && combo.Window(frame, ruleset.LocalSkills) == 0) ClearPending();
            var result = combo;
            // A simultaneous trade still scores, but cannot open a cancel from hit stun.
            if (state != Attack) combo = default;
            return result;
        }

        public CombatEventKind Receive(Strike incoming, int sign, int strength, int percent, int hitNumber)
        {
            bool finisher = incoming.Id == MoveId.Finisher;
            if (!finisher && ruleset.Techniques && state == Guard && parryWindow > 0)
            {
                parryWindow = counterBuffer = 0;
                Enter(Parry);
                return CombatEventKind.Parried;
            }
            bool block = state == Guard;
            if (block)
            {
                recovery = 100;
                defense = Math.Max(0, defense - (incoming.Id == MoveId.Ultimate ? 60 : 25));
            }
            // Percent multipliers are applied together and rounded once to 0.01 HP.
            int guardScale = !block ? 100 : ruleset.LocalSkills ? 3 : 6;
            long damage = finisher ? (long)Math.Round(ruleset.InitialHp * 100 / (block ? 15 : 3)) :
                ((long)incoming.DamageFor(ruleset) * strength * guardScale * percent + 5000) / 10000;
            hpUnits = Math.Max(0L, hpUnits - damage);
            if (hpUnits == 0) { Enter(Dead); Y = 0; }
            else if (!block || defense == 0)
            {
                if (state == Breakthrough) charge = charge * 9 / 10;
                Enter(HitStun);
                stun = block ? 72 : incoming.Stun;
                holdUntil = 0;
                lift = !block && incoming.Id == MoveId.Heavy && Y < .1 ? .64 : 0;
                if (!block && incoming.Id == MoveId.AirPunch && Y > .05) lift = .32;
                hitY = Y;
                if (ruleset.LocalSkills)
                {
                    if (block) reaction = HitReaction.GuardBreak;
                    else SetReaction(incoming.Id, hitNumber);
                }
                double push = incoming.Push;
                if (!block && percent < 100 && (incoming.Id == MoveId.Roundhouse || incoming.Id == MoveId.Ultimate))
                    push += .22;
                if (ruleset.LocalSkills && incoming.Id == MoveId.Normal && hitNumber >= ComboChain.MaxHits)
                    push = .38;
                recoil = sign * push / (stun - 1);
            }
            else if (ruleset.LocalSkills) BeginBlock(incoming, sign);
            return !block ? CombatEventKind.Hit :
                defense == 0 ? CombatEventKind.GuardBroken : CombatEventKind.Blocked;
        }

        // The contact result can clear the chain. Keep the pose selected at startup
        // through block, clash and recovery instead of switching arms mid-swing.
        int AttackIndex => state != Attack || !linked ? 0 : ruleset.LocalSkills
            ? linkIndex : Math.Max(1, combo.Hits - (spent ? 1 : 0));

        int CancelFrames
        {
            get
            {
                int remaining = combo.Window(frame, ruleset.LocalSkills);
                if (!ruleset.LocalSkills || flight == 0 || strike.Id != MoveId.AirPunch) return remaining;
                return Math.Clamp(AirLinkTime, 0, remaining);
            }
        }

        public int Strength => Bursting ? (level != 0 ? 150 : 125) : (level != 0 ? 120 : 100);
        public FighterSnapshot Snapshot() => new FighterSnapshot(X, Y, facing, state, Hp, defense,
            token, state == Attack ? strike.Id : MoveId.None, state == Attack ? AttackFrame : frame,
            level, charge / 60.0, direction: direction, comboHits: combo.Hits, cancelFrames: CancelFrames,
            attackIndex: AttackIndex,
            stunTicks: state == HitStun ? stun : 0,
            guardImpactFrame: state == Guard && recovery > 0 && frame >= 101 - recovery ? 101 - recovery : 0,
            burstTicks: burstTicks, burstCooldownTicks: burstCooldown, reaction: reaction);
    }
}
