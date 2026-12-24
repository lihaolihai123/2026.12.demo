using System;
using static Cd.Combat.FighterStateType;

namespace Cd.Combat
{
    internal sealed partial class Fighter
    {
        HitReaction reaction;
        bool wallBounced;
        int flightEnd, descentStart;
        double descentHeight;
        bool chaseArc;
        MoveId airOpener;
        bool airKickQueued;
        const int ChaseDuration = 46;

        // Contact, time on the floor and getting up are separate stages.
        void SetReaction(MoveId incoming, int percent)
        {
            wallBounced = false;
            reaction = incoming switch
            {
                _ when percent == 55 && hitY > .05 => HitReaction.Slam,
                _ when percent == 55 => HitReaction.Knockdown,
                MoveId.Heavy when hitY < .1 => HitReaction.Launch,
                MoveId.AirKick when hitY > .05 => HitReaction.Slam,
                MoveId.Sweep or MoveId.AirKick => HitReaction.Knockdown,
                MoveId.Roundhouse or MoveId.Ultimate when percent < 100 =>
                    hitY > .05 ? HitReaction.Slam : HitReaction.Knockdown,
                _ when hitY > .05 => HitReaction.Air,
                MoveId.ShinTap => HitReaction.Low,
                MoveId.BodyRush or MoveId.Hammer or MoveId.Elbow or MoveId.Kick or MoveId.Ultimate
                    => HitReaction.Body,
                _ => HitReaction.High
            };
            if (reaction is HitReaction.Slam or HitReaction.Knockdown)
            {
                stun = 10;
                lift = 0;
            }
            if (reaction == HitReaction.Launch) lift = .92;
            if (reaction == HitReaction.Air && incoming == MoveId.AirPunch) lift = .40;
        }

        bool fellFromAir;
        internal bool ProtectedFromHits => state is KnockedDown or GettingUp ||
            state == HitStun && reaction is HitReaction.Slam or HitReaction.Knockdown;

        bool AdvanceKnockdown()
        {
            if (state == HitStun && frame > Math.Max(stun, holdUntil) &&
                reaction is HitReaction.Knockdown or HitReaction.Slam or HitReaction.Launch or HitReaction.Air)
            {
                fellFromAir = reaction == HitReaction.Slam;
                ClearBufferedAttacks();
                Enter(KnockedDown);
            }
            if (state == KnockedDown)
            {
                double t = Math.Min(1, frame / 7.0);
                Y = fellFromAir ? .32 * t * (1 - t) : 0;
                if (frame <= 12) return true;
                Enter(GettingUp);
            }
            if (state != GettingUp) return false;
            if (frame <= 18) return true;
            Enter(Idle);
            return true; // discard buttons sampled while the fighter was still getting up
        }

        void AdvanceRecoil()
        {
            double t = Math.Min(1, (frame - 1.0) / (stun - 1));
            // Integrate a linearly decaying velocity with the same total push as the data table.
            if (frame <= stun) X += recoil * (2 - (2 * frame - 3.0) / (stun - 1));
            if (reaction == HitReaction.Slam)
            {
                double drop = Math.Min(1, (frame - 1) / 9.0);
                Y = hitY * (1 - drop * drop);
            }
            else Y = hitY * (1 - t * t) + 4 * lift * t * (1 - t);
        }

        internal void CheckWall(double wall)
        {
            if (state != HitStun || wallBounced || Math.Abs(X) < wall ||
                reaction is not (HitReaction.Knockdown or HitReaction.Slam)) return;
            wallBounced = true;
            recoil *= -.40;
        }

        // A confirmed aerial follow-up ends the chase. Shorten only the remaining
        // arc, starting at the actual contact height so the attacker never teleports.
        void FinishAirAttack(int remaining)
        {
            if (flight + remaining >= flightEnd) return;
            descentStart = flight;
            descentHeight = Y;
            flightEnd = flight + remaining;
        }

        double FlightHeight()
        {
            if (descentStart > 0)
            {
                double fall = (flight - descentStart) / (double)(flightEnd - descentStart);
                return descentHeight * (1 - fall * fall);
            }
            double t = flight / (double)flightEnd;
            return 4 * (chaseArc ? 1.02 : 1.57) * t * (1 - t);
        }
    }
}
