using System;

namespace Cd.Combat
{
    // Correct small spatial jumps over a few renders. Normal single-tick movement,
    // contact poses and teleports remain exact. This never feeds back into simulation.
    public struct DuelPoseFilter
    {
        MatchSnapshot last;

        public MatchSnapshot Apply(MatchSnapshot view, double elapsed)
        {
            if (last.Phase != MatchPhase.Playing || view.Phase != MatchPhase.Playing ||
                view.RoundNumber != last.RoundNumber || elapsed >= .1)
                return last = view;
            double ticks = Math.Max(1, elapsed * MatchRules.FramesPerSecond);
            var a = Correct(last.Player, view.Player, ticks);
            var b = Correct(last.Rival, view.Rival, ticks);
            if (Math.Abs(a.Y - b.Y) <= 1.24 && Math.Abs(a.X - b.X) < MatchRules.OnlineDuel.MinSeparation)
                return last = view;
            return last = new MatchSnapshot(view.Phase, view.Frame, view.RoundNumber,
                view.RemainingFrames, a, b, view.PlayerWins, view.RivalWins);
        }

        static FighterSnapshot Correct(FighterSnapshot last, FighterSnapshot f, double ticks)
        {
            if (last.Facing != f.Facing || f.State is FighterStateType.HitStun or FighterStateType.Dead ||
                last.State == FighterStateType.HitStun || Math.Abs(f.X - last.X) > .65 ||
                Math.Abs(f.Y - last.Y) > .65) return f;
            double dx = f.X - last.X, dy = f.Y - last.Y;
            double stride = f.State is FighterStateType.Dash or FighterStateType.Backstep ? .13 : .075;
            double x = last.X + Math.Clamp(dx, -stride * ticks, stride * ticks);
            double y = last.Y + Math.Clamp(dy, -.17 * ticks, .17 * ticks);
            return f.WithPosition(x, y);
        }
    }

    // Entire deterministic state at the end of one host tick, including the input
    // queues that are still advancing while a hit freezes both characters.
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, Pack = 4)]
    public struct RollbackFrame
    {
        public DuelCheckpoint Match;
        public DuelReceiverState Host, Guest;
        public int HitStop;
    }

    // Client-side rollback: the guest never publishes predicted results to the network.
    public sealed class DuelRollback
    {
        public const int Capacity = 64;
        struct Tick
        {
            public InputFrame Keys;
            public int History;
            public RollbackFrame After;
        }

        readonly Tick[] ring = new Tick[Capacity];
        readonly MatchController simulation = new MatchController();
        DuelInputReceiver host, guest;
        int sent, discarded, frozen, simulated, lastHostFrame = -1, confirmed;
        RollbackFrame basis;
        public int Sent => sent;
        public int Depth => Math.Max(0, sent - Math.Max(confirmed, discarded));
        public int Resimulated { get; private set; }
        public int Corrections { get; private set; }
        public int Overflows { get; private set; }
        public int Rewinds { get; private set; }
        public MatchSnapshot Predicted => simulation.Snapshot;

        public DuelRollback() => simulation.EventRaised += OnSimulatedEvent;

        public static int ContactStop(in CombatEvent e, int cinematicTick)
        {
            if (cinematicTick > 0 || e.Kind is not (CombatEventKind.Hit or CombatEventKind.Blocked
                or CombatEventKind.GuardBroken or CombatEventKind.Parried)) return 0;
            return Strike.Get(e.Move).LocalHitStop(e.Kind, e.ComboHits);
        }

        void OnSimulatedEvent(CombatEvent e) =>
            frozen = Math.Max(frozen, ContactStop(e, simulation.FinisherTick));

        // The host and every replay use the same modal input boundaries. Keep the
        // sequence cursors, so repeated packets cannot fire old punches on return.
        public static void Advance(MatchController game, InputFrame a, InputFrame b,
            ref DuelInputReceiver first, ref DuelInputReceiver second, ref int hitStop)
        {
            bool film = game.FinisherTick > 0, clash = game.ClashTick > 0;
            if (hitStop > 0)
            {
                hitStop--;
                game.TickHitStop();
            }
            else
            {
                if (film) a = b = default;
                else if (clash)
                {
                    a = new InputFrame { NormalPressed = a.NormalPressed };
                    b = new InputFrame { NormalPressed = b.NormalPressed };
                }
                else
                {
                    var state = game.Snapshot;
                    if (state.Player.State is FighterStateType.KnockedDown or FighterStateType.GettingUp)
                        a = first.OnFloor();
                    if (state.Rival.State is FighterStateType.KnockedDown or FighterStateType.GettingUp)
                        b = second.OnFloor();
                }
                game.Tick(a, b);
            }
            if (film != (game.FinisherTick > 0) || clash != (game.ClashTick > 0))
            {
                first.ClearPending();
                second.ClearPending();
            }
            if (game.Snapshot.IsRoundOver) hitStop = 0;
        }

        public void Reset()
        {
            sent = discarded = simulated = confirmed = 0;
            lastHostFrame = -1;
            basis = default;
            Resimulated = Corrections = Overflows = Rewinds = 0;
        }

        public void Discard()
        {
            discarded = simulated = sent;
            lastHostFrame = -1;
        }

        // Called exactly once per outgoing Fusion input, never per rendered image.
        public int Record(InputFrame keys, int history)
        {
            int id = ++sent;
            ring[id % Capacity] = new Tick { Keys = keys, History = history };
            return id;
        }

        void Load(in RollbackFrame frame)
        {
            simulation.RestoreOnline(frame.Match);
            host.Restore(frame.Host);
            guest.Restore(frame.Guest);
            frozen = frame.HitStop;
        }

        void Step(InputFrame keys, int history)
        {
            if (simulation.Snapshot.IsRoundOver) return;
            var sample = keys.HeldOnly();
            var a = host.PredictHeld(frozen > 0);
            var b = guest.Read(true, history, sample, frozen > 0);
            Advance(simulation, a, b, ref host, ref guest, ref frozen);
        }

        static bool Changed(in FighterCheckpoint a, in FighterCheckpoint b) =>
            a.State != b.State || a.Frame != b.Frame || a.StrikeId != b.StrikeId ||
            a.HpUnits != b.HpUnits || a.Token != b.Token || a.Facing != b.Facing || Math.Abs(a.X - b.X) > .00001 ||
            Math.Abs(a.Y - b.Y) > .00001;

        // The ack is an input sequence, not a render frame or the round clock. A missing
        // input still consumes a host tick; do not replay its movement twice.
        public MatchSnapshot Reconcile(in RollbackFrame server, int ack, InputFrame pending,
            int pendingHistory, bool blocked = false)
        {
            if (blocked || server.Match.Phase != MatchPhase.Playing || ack < 0 || ack > sent)
            {
                Discard();
                return server.Match.View();
            }
            int through = ack == 0 ? 0 : Math.Min(sent, ack + server.Guest.Missing);
            if (server.Match.Frame > lastHostFrame)
            {
                int start = Math.Max(discarded, through);
                if (sent - start > Capacity)
                {
                    Overflows++;
                    Discard();
                    return server.Match.View();
                }
                if (lastHostFrame >= 0 && through > confirmed && through <= simulated &&
                    sent - through < Capacity && through > discarded)
                {
                    ref var predicted = ref ring[through % Capacity].After;
                    if (predicted.Match.ChargeTick != server.Match.ChargeTick ||
                        predicted.Match.ClashTick != server.Match.ClashTick ||
                        predicted.Match.FinisherTick != server.Match.FinisherTick ||
                        Changed(predicted.Match.Player, server.Match.Player) ||
                        Changed(predicted.Match.Rival, server.Match.Rival) || predicted.HitStop != server.HitStop)
                        Corrections++;
                }
                if (simulated > start)
                {
                    Rewinds++;
                    Resimulated += simulated - start;
                }
                basis = server;
                simulated = start;
                confirmed = through;
                lastHostFrame = server.Match.Frame;
            }
            if (sent - Math.Max(confirmed, discarded) > Capacity)
            {
                Overflows++;
                Discard();
                return server.Match.View();
            }
            Load(basis);
            while (simulated < sent)
            {
                ref var input = ref ring[++simulated % Capacity];
                Step(input.Keys, input.History);
                input.After = new RollbackFrame { Match = simulation.CaptureOnline(), HitStop = frozen,
                    Host = host.Capture(), Guest = guest.Capture() };
                basis = input.After;
            }

            // Show a newly sampled button immediately even if the input callback already ran.
            // It is speculative for this render only and cannot consume the real input queue.
            Step(pending, pendingHistory);
            return simulation.Snapshot;
        }
    }
}
