using Cd.Combat;
using Fusion;
using UnityEngine;
using System.Runtime.InteropServices;

namespace ArenaDemo.Networking
{
    // The host alone publishes results. A guest restores this state and replays local inputs.
    public sealed partial class DuelMovement : NetworkBehaviour
    {
        // Keep each side's last confirmed contact across snapshots, including simultaneous hits.
        public struct Contact : INetworkStruct
        {
            public int Frame, DamageUnits, ComboHits, ComboDamageUnits;
            public CombatEventKind Kind;
            public MoveId Move;

            internal CombatEvent ToEvent(int round, FighterId source) => new CombatEvent(
                Kind, Frame, round, source, source == FighterId.Player ? FighterId.Rival : FighterId.Player,
                DamageUnits / 100.0, Move, ComboHits, ComboDamageUnits);
        }

        // The combat assembly has no Fusion dependency. Keep raw values bit-exact,
        // including the motion history and timers needed for a guest rewind.
        public struct ReplayWords : INetworkStruct
        {
            public _64 First, Second;
            public _8 Tail;
        }

        [StructLayout(LayoutKind.Explicit)]
        struct ReplayPacket
        {
            [FieldOffset(0)] internal ReplayWords Wire;
            [FieldOffset(0)] internal RollbackFrame Value;
        }

        public struct CombatFrame : INetworkStruct
        {
            public int Hits1, Hits2, Damage1, Damage2, Best1, Best2;
            public int GuestAck, MissingInputs, SourceTick;
            public ReplayWords Packet;
            public RollbackFrame Simulation
            {
                get => new ReplayPacket { Wire = Packet }.Value;
                set => Packet = new ReplayPacket { Value = value }.Wire;
            }
            public Contact FirstHit, SecondHit;
            public int RoundKey, EndTicks;
            public PlayerRef Guest;

            public int HitStop => Simulation.HitStop;
            public int Frame => Simulation.Match.Frame;
            public int Round => Simulation.Match.RoundNumber;
            public int Remaining => Simulation.Match.RemainingFrames;
            public int Wins1 => Simulation.Match.PlayerWins;
            public int Wins2 => Simulation.Match.RivalWins;
            public MatchPhase Phase => Simulation.Match.Phase;
            public FighterCheckpoint First => Simulation.Match.Player;
            public FighterCheckpoint Second => Simulation.Match.Rival;
            internal MatchSnapshot View() => Simulation.Match.View();
        }

        internal static readonly MatchRules Rules = MatchRules.OnlineDuel;
        internal const int Intermission = 3 * MatchRules.FramesPerSecond;
        [Networked, Fusion.RenderAttribute(RenderTimeframe.Remote, RenderSource.Latest)]
        public CombatFrame Current { get; private set; }
        MatchController match;
        DuelMovementSession session;
        InputHistory hostInput, guestInput;
        Contact firstHit, secondHit;
        int roundKey, endTicks, hitStop;
        int hits1, hits2, damage1, damage2, best1, best2;

        struct InputHistory
        {
            NetworkButtons previous;
            internal DuelInputReceiver Receiver;
            public bool Rematch { get; private set; }
            public int Sequence { get; private set; }
            public int MissingInputs { get; private set; }
            public DuelReceiverState State => Receiver.Capture();

            internal InputFrame Read(NetworkRunner runner, PlayerRef player, int round, bool frozen, bool clash)
            {
                Rematch = false;
                InputFrame sample = default;
                bool valid = runner.TryGetInputForPlayer(player, out FightingInputFrame packet)
                    && packet.DuelRound == round;
                if (valid)
                {
                    Sequence = packet.InputSequence;
                    sample = packet.DuelHeld();
                    Rematch = packet.WasPressed(FightButton.Rematch, previous);
                    previous = packet.Buttons;
                }
                else if (Sequence > 0) MissingInputs++;
                var keys = Receiver.Read(valid, packet.AttackHistory, sample, frozen);
                // Consume the sequence, but never judge a delayed combat jab as
                // the guest's one chance at a clash (or the reverse).
                if (valid && packet.IsHeld(FightButton.Clash) != clash)
                {
                    Receiver.ClearPending();
                    return default;
                }
                return keys;
            }
        }

        public override void Spawned()
        {
            if (Marshal.SizeOf<ReplayWords>() != Marshal.SizeOf<RollbackFrame>())
                throw new System.InvalidOperationException("Rollback packet layout mismatch");
            session = Runner.GetComponent<DuelMovementSession>();
            AttachRoom();
            Debug.Log($"[Duel] spawned id={Object.Id} rate={Runner.TickRate} role={(Runner.IsServer ? "P1" : "P2")}");
            if (!HasStateAuthority) return;
            match = new MatchController();
            match.EventRaised += RecordContact;
            Begin(PlayerRef.None, true);
        }

        void RecordContact(CombatEvent e)
        {
            if (e.Kind != CombatEventKind.Hit && e.Kind != CombatEventKind.Blocked &&
                e.Kind != CombatEventKind.GuardBroken && e.Kind != CombatEventKind.Parried) return;
            var hit = new Contact { Frame = e.Frame, Move = e.Move, Kind = e.Kind,
                ComboHits = e.ComboHits, ComboDamageUnits = e.ComboDamageUnits,
                DamageUnits = (int)System.Math.Round(e.Amount * 100) };
            if (e.Source == FighterId.Player) firstHit = hit;
            else secondHit = hit;
            if (e.Source == FighterId.Player)
            {
                damage1 += hit.DamageUnits;
                if (e.Kind == CombatEventKind.Hit) { hits1++; best1 = Mathf.Max(best1,e.ComboHits); }
            }
            else
            {
                damage2 += hit.DamageUnits;
                if (e.Kind == CombatEventKind.Hit) { hits2++; best2 = Mathf.Max(best2,e.ComboHits); }
            }
            hitStop = Mathf.Max(hitStop, DuelRollback.ContactStop(e, match.FinisherTick));
        }

        void Begin(PlayerRef guest, bool newMatch)
        {
            roundKey++;
            endTicks = hitStop = 0;
            hostInput = guestInput = default;
            firstHit = secondHit = default;
            if (newMatch)
            {
                hits1=hits2=damage1=damage2=best1=best2=0;
                match.StartOnlineMatch(lobby && Room.P1 == 1, lobby && Room.P2 == 1);
            }
            else match.StartRound();
            // Only the authority reads the authored stage size. The receiver uses
            // the two bounds in this round's checkpoint, never its display aspect.
            if (session) session.ConfigureArena(match);
            Publish(guest);
        }

        void Publish(PlayerRef guest)
        {
            Current = new CombatFrame
            {
                GuestAck = guestInput.Sequence, MissingInputs = guestInput.MissingInputs, SourceTick = Runner.Tick.Raw,
                Simulation = new RollbackFrame { Match = match.CaptureOnline(), HitStop = hitStop,
                    Host = hostInput.State, Guest = guestInput.State },
                Hits1=hits1, Hits2=hits2, Damage1=damage1, Damage2=damage2, Best1=best1, Best2=best2,
                Guest = guest, RoundKey = roundKey,
                FirstHit = firstHit, SecondHit = secondHit, EndTicks = endTicks
            };
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !Runner.IsForward) return;
            var guest = PlayerRef.None;
            foreach (var player in Runner.ActivePlayers)
                if (player != Runner.LocalPlayer) { guest = player; break; }
            if (lobby && !AdvanceRoom(ref guest)) return;
            if (guest != Current.Guest) { Begin(guest, true); return; }
            if (guest == PlayerRef.None) return;

            bool clash = match.ClashTick > 0;
            var a = hostInput.Read(Runner, Runner.LocalPlayer, roundKey, hitStop > 0, clash);
            var b = guestInput.Read(Runner, guest, roundKey, hitStop > 0, clash);
            if (match.Snapshot.IsRoundOver)
            {
                endTicks = Mathf.Min(endTicks + 1, Intermission);
                if (match.Snapshot.Phase == MatchPhase.RoundEnded && endTicks == Intermission)
                {
                    Begin(guest, false);
                    return;
                }
                if (match.Snapshot.Phase == MatchPhase.MatchEnded && endTicks >= 30 && hostInput.Rematch &&
                    (!lobby || !lobby.Ranked))
                {
                    Begin(guest, true);
                    return;
                }
            }
            else DuelRollback.Advance(match, a, b, ref hostInput.Receiver, ref guestInput.Receiver, ref hitStop);
            Publish(guest);
        }

        public override void Render()
        {
            if (lobby && (Room.Phase != RoomPhase.Fighting || !lobby.Seated)) return;
            var state = Current;
            if (state.First.Facing == 0 || !session) return;
            session.Present(state);
        }
    }
}
