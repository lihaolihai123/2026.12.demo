using System;
using System.Collections.Generic;

namespace Cd.Combat.PlanV1
{
    public enum DuelPhase { Playing, RoundEnded, MatchEnded }
    public enum FighterAction { Idle, Walk, Crouch, Jump, Guard, Breakthrough, Attack, Hit, Falling, Prone, Rising, Dead }
    public enum DuelEventKind { Hit, Blocked, GuardBroken, Clash, RoundEnded, MatchEnded }

    /// <summary>One player's sampled controls for one deterministic 60 Hz logic frame.</summary>
    public readonly struct DuelInput
    {
        public readonly int Horizontal;
        public readonly bool Crouch, Guard, JumpPressed, ChargeHeld, BreakthroughHeld;
        public readonly bool HasMove;
        public readonly MoveId Move;

        public DuelInput(int horizontal = 0, bool crouch = false, bool guard = false,
            bool jumpPressed = false, bool chargeHeld = false, bool breakthroughHeld = false,
            MoveId? move = null)
        {
            Horizontal = Math.Sign(horizontal); Crouch = crouch; Guard = guard;
            JumpPressed = jumpPressed; ChargeHeld = chargeHeld; BreakthroughHeld = breakthroughHeld;
            HasMove = move.HasValue; Move = move.GetValueOrDefault();
        }
    }

    /// <summary>Read-only fighter state published after each simulation step.</summary>
    public readonly struct DuelFighterFrame
    {
        public readonly double X, Y, Health, Defense, Token, Heat, ChargeProgress;
        public readonly int Facing, Direction, Level, ActionFrame, ComboHits;
        public readonly FighterAction Action;
        public readonly MoveId Move;

        internal DuelFighterFrame(RuntimeFighter fighter)
        {
            X = fighter.X; Y = fighter.Y; Health = fighter.Health;
            Defense = fighter.Resources.Defense; Token = fighter.Resources.Token;
            Heat = fighter.Resources.Heat; ChargeProgress = fighter.Resources.ChargeProgress;
            Facing = fighter.Facing; Direction = fighter.Direction; Level = fighter.Resources.Level;
            ActionFrame = fighter.ActionFrame; ComboHits = fighter.ComboHits;
            Action = fighter.Action; Move = fighter.Move;
        }
    }

    /// <summary>Immutable published state. View code must never write back into this value.</summary>
    public readonly struct DuelFrame
    {
        public readonly int Frame, RoundNumber, RemainingFrames, PlayerWins, RivalWins, HitStopFrames;
        public readonly DuelPhase Phase;
        public readonly DuelFighterFrame Player, Rival;

        internal DuelFrame(int frame, int roundNumber, int remaining, int playerWins, int rivalWins,
            int hitStop, DuelPhase phase, RuntimeFighter player, RuntimeFighter rival)
        {
            Frame = frame; RoundNumber = roundNumber; RemainingFrames = remaining; PlayerWins = playerWins;
            RivalWins = rivalWins; HitStopFrames = hitStop; Phase = phase;
            Player = new DuelFighterFrame(player); Rival = new DuelFighterFrame(rival);
        }
    }

    /// <summary>One deterministic fact emitted by the rules; presentation consumes it once.</summary>
    public readonly struct DuelEvent
    {
        public readonly DuelEventKind Kind;
        public readonly int Frame;
        public readonly bool PlayerSource;
        public readonly MoveId Move;
        public readonly int Damage;

        internal DuelEvent(DuelEventKind kind, int frame, bool playerSource,
            MoveId move = default, int damage = 0)
        { Kind = kind; Frame = frame; PlayerSource = playerSource; Move = move; Damage = damage; }
    }

    /// <summary>Mutable state is private to the simulation assembly; outside consumers read snapshots.</summary>
    internal sealed class RuntimeFighter
    {
        public double X, Y, Health = GamePlanV1.StartingHealth;
        public int Facing, Direction, ActionFrame, JumpFrame, FallFrame, ProneFrame, ComboHits;
        public int LastHitFrame = int.MinValue;
        public FighterAction HitReturnAction = FighterAction.Idle;
        public FighterAction Action = FighterAction.Idle;
        public MoveId Move;
        public MoveSpec Timing;
        public bool AttackConsumed, AirAttackSpent, GuardHeld;
        public FighterResources Resources = new FighterResources();

        public RuntimeFighter(double x, int facing) { X = x; Facing = facing; }
    }

    /// <summary>
    /// Rules-only two-seat simulator for the offline prototype. It uses no Unity physics,
    /// animation callbacks, wall clock, or random values; same initial state and inputs replay identically.
    /// </summary>
    public sealed class DuelV1Simulator
    {
        const double LeftWall = 101, RightWall = 1499, MinGap = 166;
        const double StandingHeight = 386, CrouchHeight = 195, AirHeight = 252, ProneHeight = 104;
        const int WinTarget = GamePlanV1.WinsToTakeMatch;

        readonly RuntimeFighter player, rival;
        readonly List<DuelEvent> events = new List<DuelEvent>(4);
        MoveId? bufferedPlayerMove, bufferedRivalMove;
        int frame, remaining = GamePlanV1.RoundFrames, playerWins, rivalWins, hitStop;
        int round = 1;
        DuelPhase phase = DuelPhase.Playing;

        public DuelFrame State => new DuelFrame(frame, round, remaining, playerWins, rivalWins,
            hitStop, phase, player, rival);
        public IReadOnlyList<DuelEvent> Events => events;

        public DuelV1Simulator(double playerX = 430, double rivalX = 1170)
        {
            if (playerX < LeftWall || rivalX > RightWall || rivalX - playerX < MinGap)
                throw new ArgumentOutOfRangeException(nameof(playerX), "Initial fighters must be in arena and separated.");
            player = new RuntimeFighter(playerX, 1);
            rival = new RuntimeFighter(rivalX, -1);
        }

        /// <summary>Advance exactly one sampled simulation frame.</summary>
        public DuelFrame Step(DuelInput playerInput, DuelInput rivalInput)
        {
            events.Clear();
            if (phase != DuelPhase.Playing) return State;
            frame++;
            if (hitStop > 0)
            {
                if (playerInput.HasMove) bufferedPlayerMove = playerInput.Move;
                if (rivalInput.HasMove) bufferedRivalMove = rivalInput.Move;
                hitStop--;
                return State; // Clock, fighters, heat, guard and resource timers all freeze.
            }

            playerInput = ApplyBufferedMove(playerInput, ref bufferedPlayerMove);
            rivalInput = ApplyBufferedMove(rivalInput, ref bufferedRivalMove);

            player.Resources.TickGuard();
            rival.Resources.TickGuard();
            AdvanceFighter(player, rival, playerInput);
            AdvanceFighter(rival, player, rivalInput);
            ResolveBodySpacing();

            // Build both contacts before applying either outcome, so seat order cannot win trades.
            bool contactPlayer = HasBodyContact(player, rival);
            bool contactRival = HasBodyContact(rival, player);
            if (IsActiveAttack(player) && IsActiveAttack(rival) && player.Move == rival.Move &&
                AttacksOverlap(player, rival))
            {
                player.AttackConsumed = rival.AttackConsumed = true;
                EndAttack(player); EndAttack(rival);
                player.X -= player.Facing * 24;
                rival.X -= rival.Facing * 24;
                hitStop = Math.Max(hitStop, 7);
                events.Add(new DuelEvent(DuelEventKind.Clash, frame, true, player.Move));
            }
            else
            {
                var pHit = contactPlayer ? BuildHit(player, rival, true) : (PendingHit?)null;
                var rHit = contactRival ? BuildHit(rival, player, false) : (PendingHit?)null;
                if (pHit.HasValue) player.AttackConsumed = true;
                if (rHit.HasValue) rival.AttackConsumed = true;
                if (pHit.HasValue) ApplyHit(pHit.Value);
                if (rHit.HasValue) ApplyHit(rHit.Value);
            }

            ResolveBodySpacing();
            player.Resources.TickHeat();
            rival.Resources.TickHeat();
            remaining--;
            if (player.Health <= 0 || rival.Health <= 0 || remaining <= 0) EndRound();
            return State;
        }

        static DuelInput ApplyBufferedMove(DuelInput input, ref MoveId? buffered)
        {
            if (input.HasMove) { buffered = null; return input; }
            if (!buffered.HasValue) return input;
            var move = buffered.Value;
            buffered = null;
            return new DuelInput(input.Horizontal, input.Crouch, input.Guard,
                input.JumpPressed, input.ChargeHeld, input.BreakthroughHeld, move);
        }

        void AdvanceFighter(RuntimeFighter fighter, RuntimeFighter opponent, DuelInput input)
        {
            fighter.GuardHeld = false;
            if (fighter.Action == FighterAction.Dead) return;
            if (fighter.LastHitFrame != int.MinValue &&
                frame - fighter.LastHitFrame >= ResourceRules.ComboResetFrames) fighter.ComboHits = 0;
            if (fighter.Action == FighterAction.Hit)
            {
                fighter.ActionFrame++;
                if (fighter.ActionFrame >= 12)
                    SetAction(fighter, fighter.Y > 0 ? FighterAction.Jump : fighter.HitReturnAction);
                AdvanceResources(fighter, input, false, false);
                return;
            }
            if (fighter.Action == FighterAction.Falling || fighter.Action == FighterAction.Prone ||
                fighter.Action == FighterAction.Rising)
            {
                AdvanceKnockdown(fighter, opponent, input);
                return;
            }
            if (fighter.Action == FighterAction.Attack)
            {
                if (fighter.JumpFrame > 0 && fighter.Y > 0)
                {
                    fighter.JumpFrame++;
                    double airSeconds = fighter.JumpFrame / 60.0;
                    fighter.Y = Math.Max(0, 1125 * airSeconds - 1060 * airSeconds * airSeconds);
                    fighter.X += input.Horizontal * 406 / 60.0;
                    if (fighter.Y <= 0) fighter.Y = 0;
                }
                fighter.ActionFrame++;
                if (fighter.ActionFrame > fighter.Timing.TotalFrames)
                    SetAction(fighter, fighter.Y > 0 ? FighterAction.Jump : FighterAction.Idle);
                AdvanceResources(fighter, input, false, false);
                return;
            }
            if (fighter.Action == FighterAction.Jump)
            {
                fighter.JumpFrame++;
                double seconds = fighter.JumpFrame / 60.0;
                fighter.Y = Math.Max(0, 1125 * seconds - 1060 * seconds * seconds);
                fighter.X += input.Horizontal * 406 / 60.0;
                if (fighter.Y <= 0 && fighter.JumpFrame > 1)
                {
                    fighter.Y = 0;
                    SetAction(fighter, FighterAction.Idle);
                    fighter.AirAttackSpent = false;
                }
                if (input.HasMove && !fighter.AirAttackSpent && IsAirMove(input.Move)) TryStartAttack(fighter, input.Move);
                AdvanceResources(fighter, input, false, false);
                return;
            }

            // Turning is explicit: a player pressing toward the opponent while back-facing
            // spends this frame turning before guarding or attacking.
            int toward = Math.Sign(opponent.X - fighter.X);
            if (input.Horizontal == toward && fighter.Facing != toward)
            {
                fighter.Facing = toward;
                AdvanceResources(fighter, input, false, false);
                SetAction(fighter, FighterAction.Idle);
                return;
            }

            if (input.JumpPressed && !input.Crouch && !input.Guard)
            {
                fighter.AirAttackSpent = false;
                fighter.JumpFrame = 0;
                SetAction(fighter, FighterAction.Jump);
                AdvanceResources(fighter, input, false, false);
                return;
            }

            if (input.Guard && fighter.Resources.Defense > 0 && fighter.Facing == toward)
            {
                fighter.GuardHeld = true;
                bool continuing = fighter.Action == FighterAction.Guard;
                SetAction(fighter, FighterAction.Guard);
                if (continuing) fighter.ActionFrame++;
                AdvanceResources(fighter, input, false, false);
                return;
            }
            if (input.HasMove && IsGroundMove(input.Move, input.Crouch))
            {
                if (TryStartAttack(fighter, input.Move))
                {
                    AdvanceResources(fighter, input, false, false);
                    return;
                }
            }
            if (input.Crouch)
            {
                bool continuing = fighter.Action == FighterAction.Crouch;
                SetAction(fighter, FighterAction.Crouch);
                if (continuing) fighter.ActionFrame++;
                AdvanceResources(fighter, input, false, false);
                return;
            }

            bool stationary = input.Horizontal == 0 && !input.Guard && !input.Crouch;
            if (input.BreakthroughHeld && !input.ChargeHeld && stationary)
            {
                bool continuing = fighter.Action == FighterAction.Breakthrough;
                SetAction(fighter, FighterAction.Breakthrough);
                if (continuing) fighter.ActionFrame++;
                AdvanceResources(fighter, input, true, true);
                return;
            }

            if (input.Horizontal != 0)
            {
                double speed = input.Horizontal == toward ? 405 : 313;
                if (fighter.Resources.Level >= 2) speed *= 1.18;
                fighter.X += input.Horizontal * speed / 60.0;
                fighter.Direction = input.Horizontal;
                if (input.Horizontal == toward) fighter.Facing = toward;
                bool continuing = fighter.Action == FighterAction.Walk;
                SetAction(fighter, FighterAction.Walk);
                if (continuing) fighter.ActionFrame++;
            }
            else SetAction(fighter, FighterAction.Idle);
            AdvanceResources(fighter, input, true, input.Horizontal == 0 && !input.Guard && !input.Crouch);
        }

        void AdvanceKnockdown(RuntimeFighter fighter, RuntimeFighter opponent, DuelInput input)
        {
            fighter.ActionFrame++;
            if (fighter.Action == FighterAction.Falling && fighter.ActionFrame >= 12)
            {
                fighter.ProneFrame = 0;
                SetAction(fighter, FighterAction.Prone);
            }
            else if (fighter.Action == FighterAction.Prone)
            {
                fighter.ProneFrame++;
                if (input.Horizontal != 0) fighter.Facing = Math.Sign(opponent.X - fighter.X);
                if (input.HasMove && (input.Move == MoveId.G01 || input.Move == MoveId.G02))
                    TryStartAttack(fighter, input.Move);
                else if (fighter.ProneFrame >= 30) SetAction(fighter, FighterAction.Rising);
            }
            else if (fighter.Action == FighterAction.Rising && fighter.ActionFrame >= 12)
                SetAction(fighter, FighterAction.Idle);
            AdvanceResources(fighter, input, false, false);
        }

        static bool IsAirMove(MoveId move) => move == MoveId.P07 || move == MoveId.K07 || move == MoveId.R02;
        static bool IsGroundMove(MoveId move, bool crouching) =>
            move != MoveId.G01 && move != MoveId.G02 && !IsAirMove(move) &&
            ((move != MoveId.P06 && move != MoveId.K06) || crouching);

        bool TryStartAttack(RuntimeFighter fighter, MoveId move)
        {
            if ((move == MoveId.R01 || move == MoveId.R02) &&
                !fighter.Resources.TrySpendToken(GamePlanV1.PulseTokenCost)) return false;
            fighter.Move = move;
            fighter.Timing = GamePlanV1.GetMove(move).AtLevel(fighter.Resources.Level);
            fighter.AttackConsumed = false;
            fighter.ActionFrame = 1;
            if (IsAirMove(move)) fighter.AirAttackSpent = true;
            fighter.Action = FighterAction.Attack;
            return true;
        }

        static void SetAction(RuntimeFighter fighter, FighterAction next)
        {
            if (fighter.Action == next) return;
            fighter.Action = next;
            fighter.ActionFrame = 0;
        }

        void AdvanceResources(RuntimeFighter fighter, DuelInput input, bool canAct, bool stationary)
        {
            bool charge = input.ChargeHeld;
            bool breakthrough = input.BreakthroughHeld && !charge;
            fighter.Resources.Advance(charge, breakthrough, stationary, canAct, false);
        }

        bool HasBodyContact(RuntimeFighter source, RuntimeFighter target)
        {
            if (!IsActiveAttack(source)) return false;
            if (target.Action == FighterAction.Falling || target.Action == FighterAction.Rising ||
                target.Action == FighterAction.Dead) return false;
            var move = GamePlanV1.GetMove(source.Move);
            double dx = (target.X - source.X) * source.Facing;
            if (dx + BodyHalfWidth(target) <= move.Near || dx - BodyHalfWidth(target) >= move.Far) return false;
            double targetLow = target.Y;
            double targetHigh = target.Y + BodyHeight(target);
            return targetLow < move.High && targetHigh > move.Low;
        }

        static bool IsActiveAttack(RuntimeFighter source) => source.Action == FighterAction.Attack &&
            !source.AttackConsumed && source.ActionFrame >= source.Timing.Startup &&
            source.ActionFrame < source.Timing.Startup + source.Timing.Active;

        static double BodyHalfWidth(RuntimeFighter f) => f.Action == FighterAction.Prone ? 103 : 64;
        static double BodyHeight(RuntimeFighter f) => f.Action switch
        {
            FighterAction.Crouch => CrouchHeight,
            FighterAction.Jump => AirHeight,
            FighterAction.Prone => ProneHeight,
            _ => StandingHeight
        };

        static bool AttacksOverlap(RuntimeFighter a, RuntimeFighter b)
        {
            var ma = GamePlanV1.GetMove(a.Move);
            var mb = GamePlanV1.GetMove(b.Move);
            double a1 = a.X + a.Facing * ma.Near, a2 = a.X + a.Facing * ma.Far;
            double b1 = b.X + b.Facing * mb.Near, b2 = b.X + b.Facing * mb.Far;
            if (a1 > a2) (a1, a2) = (a2, a1);
            if (b1 > b2) (b1, b2) = (b2, b1);
            return a1 < b2 && b1 < a2 && ma.Low < mb.High && mb.Low < ma.High;
        }

        readonly struct PendingHit
        {
            public readonly RuntimeFighter Source, Target;
            public readonly MoveSpec Move;
            public readonly bool PlayerSource, Blocked, Armored, BreakPunish;
            public readonly int Damage;
            public PendingHit(RuntimeFighter source, RuntimeFighter target, MoveSpec move,
                bool playerSource, bool blocked, bool armored, bool breakPunish, int damage)
            { Source = source; Target = target; Move = move; PlayerSource = playerSource;
                Blocked = blocked; Armored = armored; BreakPunish = breakPunish; Damage = damage; }
        }

        PendingHit? BuildHit(RuntimeFighter source, RuntimeFighter target, bool playerSource)
        {
            var move = GamePlanV1.GetMove(source.Move);
            bool armored = target.Action == FighterAction.Attack && target.Move == MoveId.P03 &&
                GamePlanV1.GetMove(target.Move).HasArmorAt(target.ActionFrame);
            bool blocking = target.GuardHeld && target.Facing == Math.Sign(source.X - target.X) &&
                target.Resources.Defense > 0;
            bool breakPunish = !blocking && target.Resources.GuardFollowUpFrame > 0;
            int damage = blocking ? ResourceRules.BlockChip(move.Damage) :
                ResourceRules.HitDamage(move.Damage, source.Resources.Level, source.Resources.HeatBeforeHit,
                    breakPunish ? 120 : 100);
            return new PendingHit(source, target, move, playerSource, blocking, armored, breakPunish, damage);
        }

        void ApplyHit(PendingHit hit)
        {
            var target = hit.Target;
            target.Health = Math.Max(0, target.Health - hit.Damage);
            // Match the legacy reward rule: non-pulse attacks refund their owner on hit or guard.
            if (hit.Move.Weight != MoveWeight.Projectile)
                hit.Source.Resources.GainToken(GamePlanV1.TokenRewardOnNonPulseContact);
            if (hit.Blocked)
            {
                target.Resources.RegisterGuardedHit(hit.Move.GuardDamage);
                hitStop = Math.Max(hitStop, 2);
                events.Add(new DuelEvent(DuelEventKind.Blocked, frame, hit.PlayerSource, hit.Move.Id, hit.Damage));
                return;
            }

            hit.Source.Resources.RegisterEffectiveHit();
            hit.Source.ComboHits = target.Health > 0 ? hit.Source.ComboHits + 1 : hit.Source.ComboHits;
            hit.Source.LastHitFrame = frame;
            if (hit.BreakPunish) target.Resources.TryConsumeGuardFollowUp();
            target.Resources.InterruptCharge(true);
            if (!hit.Armored && target.Health <= 0)
            {
                SetAction(target, FighterAction.Dead);
                target.Y = 0;
            }
            else if (!hit.Armored && hit.Move.Weight == MoveWeight.Heavy)
            {
                if (target.Action == FighterAction.Attack) EndAttack(target);
                target.ActionFrame = 0;
                target.Action = FighterAction.Falling;
                target.Y = 0;
            }
            else if (!hit.Armored)
            {
                target.HitReturnAction = target.Y > 0 ? FighterAction.Jump : FighterAction.Idle;
                SetAction(target, FighterAction.Hit);
            }
            if (hit.BreakPunish && target.Health > 0)
                hit.Source.X += hit.Source.X < target.X ? -180 : 180;
            hitStop = Math.Max(hitStop, hit.Move.Weight == MoveWeight.Heavy ? 6 : 3);
            events.Add(new DuelEvent(hit.BreakPunish ? DuelEventKind.GuardBroken : DuelEventKind.Hit,
                frame, hit.PlayerSource, hit.Move.Id, hit.Damage));
        }

        static void EndAttack(RuntimeFighter fighter)
        {
            if (fighter.Action == FighterAction.Attack) SetAction(fighter, FighterAction.Idle);
        }

        void ResolveBodySpacing()
        {
            player.X = Math.Max(LeftWall, Math.Min(RightWall, player.X));
            rival.X = Math.Max(LeftWall, Math.Min(RightWall, rival.X));
            double gap = rival.X - player.X;
            if (gap < MinGap)
            {
                double correction = (MinGap - gap) * .5;
                player.X = Math.Max(LeftWall, player.X - correction);
                rival.X = Math.Min(RightWall, rival.X + correction);
            }
        }

        void EndRound()
        {
            if (phase != DuelPhase.Playing) return;
            if (player.Health > rival.Health) playerWins++;
            else if (rival.Health > player.Health) rivalWins++;
            phase = playerWins >= WinTarget || rivalWins >= WinTarget
                ? DuelPhase.MatchEnded : DuelPhase.RoundEnded;
            events.Add(new DuelEvent(DuelEventKind.RoundEnded, frame, player.Health > rival.Health));
            if (phase == DuelPhase.MatchEnded)
                events.Add(new DuelEvent(DuelEventKind.MatchEnded, frame, playerWins > rivalWins));
        }

        /// <summary>Start the next small round after a win or void round; tie results add no point.</summary>
        public DuelFrame StartNextRound()
        {
            if (phase != DuelPhase.RoundEnded) throw new InvalidOperationException("Only a finished round can be restarted.");
            round++;
            remaining = GamePlanV1.RoundFrames;
            hitStop = 0;
            ResetFighter(player, 430, 1);
            ResetFighter(rival, 1170, -1);
            phase = DuelPhase.Playing;
            return State;
        }

        static void ResetFighter(RuntimeFighter fighter, double x, int facing)
        {
            fighter.X = x; fighter.Y = 0; fighter.Facing = facing;
            fighter.Health = GamePlanV1.StartingHealth;
            fighter.Resources = new FighterResources();
            fighter.Action = FighterAction.Idle; fighter.ActionFrame = 0;
            fighter.JumpFrame = fighter.FallFrame = fighter.ProneFrame = 0;
            fighter.Direction = 0; fighter.HitReturnAction = FighterAction.Idle;
            fighter.ComboHits = 0; fighter.AttackConsumed = fighter.AirAttackSpent = false;
        }
    }
}
