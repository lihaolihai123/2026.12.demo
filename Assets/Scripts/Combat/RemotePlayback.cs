using System;

namespace Cd.Combat
{
    // Presentation only. Rollback still simulates BOTH players for local collisions and
    // inputs. Never put the opponent's replay pose back into the simulation or the HUD.
    public sealed class RemotePlayback
    {
        struct Sample
        {
            public int Tick;
            public FighterCheckpoint Pose;
        }

        readonly Sample[] history = new Sample[16];
        int head, count, round, lastContact, side;
        double cursor, gap, jitter, age, wall, maxSeparation;
        bool fresh;
        ref Sample At(int i) => ref history[(head + i) % history.Length];

        // Measured in simulation ticks. Faster streams need less time in reserve.
        public double BufferTicks => Math.Clamp(1.25 * gap + jitter + .65, 1.9, 6);
        public int Holds { get; private set; }
        public float SampleTick => count == 0 ? 0 : (float)Math.Max(At(0).Tick, cursor);

        public void Reset()
        {
            head = count = round = lastContact = side = Holds = 0;
            cursor = age = 0;
            gap = 3;
            jitter = .6;
            wall = MatchRules.OnlineDuel.ArenaHalfWidth;
            maxSeparation = 2 * wall;
            fresh = false;
        }

        public RemotePlayback() => Reset();

        public void Push(int roundKey, in DuelCheckpoint state, int contactFrame)
        {
            if (roundKey < round) return;
            if (roundKey != round || state.Phase != MatchPhase.Playing)
            {
                Reset();
                round = roundKey;
                if (state.Phase != MatchPhase.Playing) return;
            }

            if (state.ArenaHalfWidth > 0) wall = state.ArenaHalfWidth;
            if (state.MaxSeparation > 0) maxSeparation = state.MaxSeparation;
            if (count > 0)
            {
                int delta = state.Frame - At(count - 1).Tick;
                if (delta <= 0) return;
                if (delta <= 12)
                {
                    jitter += (Math.Abs(delta - gap) - jitter) * .12;
                    gap += (delta - gap) * .12;
                }
                // Contact sounds and damage are confirmed immediately. Show the contact
                // pose with them, and do not interpolate across a network outage.
                if (contactFrame > lastContact || delta > 12 || state.Frame - cursor > 16)
                    count = 0;
            }
            if (count == 0)
            {
                cursor = state.Frame - BufferTicks;
                side = 0;
            }
            if (count == history.Length) DropFirst();
            At(count++) = new Sample { Tick = state.Frame, Pose = state.Player };
            lastContact = contactFrame;
            fresh = true;
        }

        void DropFirst()
        {
            head = (head + 1) % history.Length;
            count--;
        }

        public MatchSnapshot Apply(in MatchSnapshot predicted, double elapsed, out float actionFrame)
        {
            actionFrame = predicted.Player.ActionFrame;
            if (count == 0) return predicted;

            double dt = Math.Max(0, elapsed) * MatchRules.FramesPerSecond;
            int newest = At(count - 1).Tick;
            age = fresh ? 0 : age + dt;
            fresh = false;
            // Follow the host clock, not the packet cadence or the display refresh rate.
            // Slew gently after a burst. Never rewind, or run ahead on a stale direction.
            double error = newest + age - BufferTicks - (cursor + dt);
            double advance = dt * Math.Clamp(1 + error * .08, .88, 1.18);
            if (cursor < newest && cursor + advance >= newest) Holds++;
            cursor = Math.Min(newest, cursor + advance);
            while (count > 1 && At(1).Tick <= cursor) DropFirst();

            ref var first = ref At(0);
            var f = first.Pose.View();
            actionFrame = f.ActionFrame;
            double x = f.X, y = f.Y;
            if (count > 1 && cursor > first.Tick)
            {
                ref var next = ref At(1);
                double t = (cursor - first.Tick) / (next.Tick - first.Tick);
                x = Horizontal(first, next, cursor, t);
                y += (next.Pose.Y - y) * t;
                f = PoseBetween(first, next, cursor, t, out actionFrame);
            }

            // A predicted jump may already have crossed over while the rendered host
            // is still on the ground. Only switch sides when the visible poses allow it.
            var local = predicted.Rival;
            bool airborne = Math.Abs(y - local.Y) > 1.24;
            if ((side == 0 || airborne) && Math.Abs(x - local.X) > 1e-6)
                side = Math.Sign(x - local.X);
            if (!airborne)
            {
                var rules = MatchRules.OnlineDuel;
                if (side == 0) side = predicted.Player.X < local.X ? -1 : 1;
                if (Math.Abs(local.X + side * rules.MinSeparation) > wall + 1e-6)
                    side = -side;
                if ((x - local.X) * side < rules.MinSeparation)
                    x = Math.Clamp(local.X + side * rules.MinSeparation, -wall, wall);
            }
            // Interpolation and prediction sample different ticks. Enforce the
            // same camera-safe spacing as the host, even on a scrolling stage.
            x = local.X + Math.Clamp(x - local.X, -maxSeparation, maxSeparation);
            var remote = f.WithPosition(x, y);
            return new MatchSnapshot(predicted.Phase, predicted.Frame, predicted.RoundNumber,
                predicted.RemainingFrames, remote, local, predicted.PlayerWins, predicted.RivalWins);
        }

        static double Horizontal(in Sample from, in Sample to, double tick, double t)
        {
            // A reversal can have identical endpoint positions. Recover the turn
            // from the new walk's start tick only if both measured endpoints agree.
            ref readonly var a = ref from.Pose;
            ref readonly var b = ref to.Pose;
            if (a.State == FighterStateType.Move && b.State == FighterStateType.Move &&
                a.Direction == -b.Direction && b.Frame <= to.Tick - from.Tick)
            {
                int turn = to.Tick - b.Frame;
                double Stride(in FighterCheckpoint pose) => pose.Direction * MatchRules.OnlineDuel.MoveSpeed *
                    MatchRules.StepSeconds * (pose.Direction == pose.Facing ? 1.2 : 1) *
                    (pose.BurstTicks > 0 ? 1.2 : 1);
                double incoming = Stride(a), outgoing = Stride(b);
                double peak = a.X + incoming * (turn - from.Tick);
                if (Math.Abs(peak + outgoing * b.Frame - b.X) < 1e-6)
                    return peak + (tick - turn) * (tick < turn ? incoming : outgoing);
            }
            return a.X + (b.X - a.X) * t;
        }

        static FighterSnapshot PoseBetween(in Sample from, in Sample to, double tick, double t,
            out float actionFrame)
        {
            var a = from.Pose;
            var b = to.Pose;
            bool same = a.State == b.State && a.Facing == b.Facing && a.Direction == b.Direction &&
                b.Frame >= a.Frame && (a.State != FighterStateType.Attack ||
                    (a.StrikeId == b.StrikeId && ((a.Flags ^ b.Flags) & FighterCheckpoint.Linked) == 0));

            // Fighter.Frame starts at 1. If a packet skipped the start of a new
            // action, reconstruct its first ticks instead of blending two clips.
            double raw = same ? a.Frame + (b.Frame - a.Frame) * t : b.Frame - (to.Tick - tick);
            if (!same && raw < 1)
            {
                var held = a.View();
                actionFrame = held.ActionFrame;
                if (a.State == FighterStateType.Move)
                    actionFrame += (float)(tick - from.Tick);
                return held;
            }
            var pose = same ? a : b;
            pose.Frame = (int)raw;
            if (same && pose.State == FighterStateType.Guard)
                pose.Recovery = Math.Max(0, a.Recovery - (pose.Frame - a.Frame));
            var result = pose.View();
            actionFrame = result.ActionFrame;
            // Attack clips remap authored startup/recovery. Sample between adjacent
            // mapped ticks, preserving held hit-stop frames and same-move restarts.
            if (pose.Frame < b.Frame)
            {
                double fraction = raw - pose.Frame;
                pose.Frame++;
                actionFrame += (float)((pose.View().ActionFrame - result.ActionFrame) * fraction);
            }
            return result;
        }
    }
}
