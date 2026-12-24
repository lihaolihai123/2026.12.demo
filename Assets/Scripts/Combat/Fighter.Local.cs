using System;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat
{
    // Host and prediction read the same timers. The two transient edges are recomputed each tick.
    internal sealed partial class Fighter
    {
        bool fish;
        int previousDirection, tapDirection, tapWindow, dashDirection;
        int flight, jumpBuffer, parryWindow, parryCooldown, counterBuffer;
        bool guardHeld, freshGuard, airUsed, chasing, counterStep;
        const int FlightTicks = 52;

        void ReadEdges(InputFrame input)
        {
            freshGuard = input.Guard && !guardHeld;
            guardHeld = input.Guard;
            if (!guardHeld) parryWindow = 0;
            if (parryCooldown > 0) parryCooldown--;
            if (parryWindow > 0) parryWindow--;
            if (jumpBuffer > 0) jumpBuffer--;
            dashDirection = 0;
            if (tapWindow > 0) tapWindow--;
            int dir = input.Horizontal;
            if (input.ClearAttackBuffer) tapWindow = jumpBuffer = counterBuffer = 0;
            if (state is not (Idle or Move) || input.Guard || input.Crouch || input.JumpPressed)
                tapWindow = 0;
            else if (dir != 0 && dir != previousDirection)
            {
                if (tapWindow > 0 && tapDirection == dir)
                {
                    dashDirection = dir;
                    tapWindow = 0;
                }
                else
                {
                    tapWindow = 13;
                    tapDirection = dir;
                }
            }
            previousDirection = dir;
        }

        void Rebound()
        {
            hitY = Y;
            lift = recoil = 0;
            holdUntil = 0;
            stun = 23;
            Enter(HitStun);
        }

        bool AdvanceTechnique(InputFrame input, ref MoveId move)
        {
            if (state == Parry)
            {
                if (move == MoveId.Normal) counterBuffer = 1;
                if (move == MoveId.Kick) counterBuffer = 2;
                if (frame >= 6 && counterBuffer != 0)
                {
                    AttackWith(counterBuffer == 1 ? MoveId.Normal : MoveId.Kick, false);
                    counterStep = true;
                    counterBuffer = 0;
                    return true;
                }
                if (frame <= 16) return true;
                Enter(Idle);
            }
            if (state is Dash or Backstep)
            {
                int duration = state == Dash ? 17 : 19;
                if (frame <= duration && (frame < 8 ||
                    (!input.Guard && !input.JumpPressed && move == MoveId.None)))
                {
                    DashStep(duration);
                    return true;
                }
                Enter(Idle);
            }
            if (flight > 0)
            {
                if (flight < FlightTicks)
                {
                    AdvanceFlight(input, move);
                    return true;
                }
                flight = 0;
                Enter(Idle);
            }

            if (state == Attack && frame <= ActiveEnd + recoveryTicks)
            {
                if (strike.Id == MoveId.Heavy)
                {
                    if (input.JumpPressed) jumpBuffer = 9;
                    if (jumpBuffer > 0 && spent && combo.Hits is > 0 and < 4 &&
                        combo.Window(frame - 1) > 0)
                    {
                        StartFlight(input, move, true);
                        return true;
                    }
                }
                return false; // existing grounded cancel and recovery queue
            }
            if (input.Guard) return false;
            if (input.JumpPressed)
            {
                StartFlight(input, move, false);
                return true;
            }
            if (input.Crouch && move == MoveId.Normal) move = fish ? MoveId.Hammer : MoveId.Elbow;
            else if (input.Crouch && move == MoveId.Kick) move = fish ? MoveId.ShinTap : MoveId.Sweep;
            else if (input.Horizontal == facing && move == MoveId.Normal) move = fish ? MoveId.BodyRush : MoveId.Lunge;
            if (dashDirection == 0 || move != MoveId.None || input.BreakthroughHeld) return false;
            Enter(dashDirection == facing ? Dash : Backstep);
            direction = dashDirection;
            DashStep(state == Dash ? 17 : 19);
            return true;
        }

        void DashStep(int duration)
        {
            double Ease(double t) => t*t*(3-2*t);
            double progress = Ease((double)frame/duration) - Ease((frame-1.0)/duration);
            X += direction * (state == Dash ? 1.32 : 1.04) * progress;
        }

        void StartFlight(InputFrame input, MoveId move, bool chase)
        {
            flight = 0;
            airUsed = false;
            chasing = chase;
            if (chase) combo.JumpCancel();
            Enter(Jump, chase);
            AdvanceFlight(input, move);
        }

        void AdvanceFlight(InputFrame input, MoveId move)
        {
            flight++;
            double t = flight / (double)FlightTicks;
            Y = 4 * 1.57 * t * (1 - t);
            X += input.Horizontal * ruleset.MoveSpeed * (Bursting ? 1.2 : 1) * MatchRules.StepSeconds;
            MoveId air = move == MoveId.Normal ? MoveId.AirPunch :
                move == MoveId.Kick ? MoveId.AirKick : MoveId.None;
            if (state == Attack)
            {
                if (frame <= ActiveEnd + recoveryTicks)
                {
                    if (flight > FlightTicks - 6) air = MoveId.None;
                    AdvanceLocalAttack(air);
                    return;
                }
                Enter(Jump);
            }
            frame = flight;
            if (airUsed || air == MoveId.None || flight > FlightTicks - LocalAttackTiming.For(air).Start + 1) return;
            airUsed = true;
            AttackWith(air, chasing && combo.Hits > 0);
        }

        bool AdvanceSpacing(Fighter other)
        {
            // Move the combat root, not just the rendered skeleton. ResolveBodies clamps walls afterwards.
            if (state == Attack && frame <= Startup)
            {
                if (strike.Id == MoveId.BodyRush) X += facing * .066;
                if (strike.Id == MoveId.Lunge) X += facing * .062;
                if (counterStep) X += facing * Math.Clamp((other.X-X)*facing - .82, 0, .16);
            }
            if (flight == 0) return false;
            // A late descending attack after the defender recovered is a new string.
            if (chasing && other.state != HitStun)
            {
                chasing = false;
                combo = default;
            }
            if (chasing && flight <= 12)
                X += facing * Math.Clamp((other.X-X)*facing - .84, 0, .10);
            if (state == Attack && linked && frame == 1 && other.state == HitStun)
                other.holdUntil = other.frame + Startup - 1;
            return true;
        }
    }
}
