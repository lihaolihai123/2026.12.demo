using Cd.Combat;
using Fusion;
using UnityEngine;

namespace ArenaDemo.Networking
{
    // The original movement prefab owns both fighters. Only the host advances combat.
    public sealed class DuelMovement : NetworkBehaviour
    {
        public struct Pose : INetworkStruct
        {
            public Vector2 Position;
            public int Facing, Direction, ActionFrame, Level, HpUnits, ChargeTicks;
            public int ComboHits, CancelFrames;
            public float Defense, Energy;
            public FighterStateType State;
            public MoveId Move;

            internal Pose(FighterSnapshot f)
            {
                Position = new Vector2((float)f.X, (float)f.Y);
                Facing = f.Facing;
                Direction = f.Direction;
                ActionFrame = f.ActionFrame;
                State = f.State;
                Move = f.Move;
                Level = f.Level;
                ComboHits = f.ComboHits;
                CancelFrames = f.CancelFrames;
                HpUnits = (int)System.Math.Round(f.Hp * 100);
                Defense = (float)f.Defense;
                Energy = (float)f.Token;
                ChargeTicks = (int)System.Math.Round(f.BreakthroughSeconds * MatchRules.FramesPerSecond);
            }

            internal FighterSnapshot View() => new FighterSnapshot(Position.x, Position.y,
                Facing, State, HpUnits / 100.0, Defense, Energy, Move, ActionFrame, Level,
                ChargeTicks * MatchRules.StepSeconds, direction: Direction,
                comboHits: ComboHits, cancelFrames: CancelFrames);
        }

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

        public struct CombatFrame : INetworkStruct
        {
            public Pose First, Second;
            public Contact FirstHit, SecondHit;
            public int Frame, RoundKey, Round, Remaining, Wins1, Wins2, EndTicks, HitStop;
            public MatchPhase Phase;
            public PlayerRef Guest;

            internal MatchSnapshot View() => new MatchSnapshot(Phase, Frame, Round, Remaining,
                First.View(), Second.View(), Wins1, Wins2);
        }

        internal static readonly MatchRules Rules = new(-1.18, 1.18, 2.5, .76, 2.55);
        internal const int Intermission = 3 * MatchRules.FramesPerSecond;
        [Networked] public CombatFrame Current { get; private set; }
        MatchController match;
        DuelMovementSession session;
        InputHistory hostInput, guestInput;
        Contact firstHit, secondHit;
        int roundKey, endTicks, hitStop;

        struct InputHistory
        {
            NetworkButtons previous, pending;
            InputFrame held;
            int missing;
            public bool Rematch { get; private set; }

            internal InputFrame Read(NetworkRunner runner, PlayerRef player, bool frozen)
            {
                Rematch = false;
                if (runner.TryGetInputForPlayer(player, out FightingInputFrame packet))
                {
                    missing = 0;
                    held = new InputFrame
                    {
                        Left = packet.Move.x < -.5f, Right = packet.Move.x > .5f,
                        Crouch = packet.IsHeld(FightButton.Crouch),
                        Guard = packet.IsHeld(FightButton.Guard),
                        BreakthroughHeld = packet.IsHeld(FightButton.Breakthrough)
                    };
                    Rematch = packet.WasPressed(FightButton.Rematch, previous);
                    pending = new NetworkButtons(pending.Bits | packet.Pressed.Bits |
                        (packet.Buttons.Bits & ~previous.Bits));
                    previous = packet.Buttons;
                }
                else if (++missing > 3) held = default;
                if (frozen) return default;
                var input = held;
                input.JumpPressed = pending.IsSet(FightButton.Jump);
                input.NormalPressed = pending.IsSet(FightButton.BasicAttack);
                input.HeavyPressed = pending.IsSet(FightButton.Heavy);
                input.KickPressed = pending.IsSet(FightButton.Kick);
                input.RoundhousePressed = pending.IsSet(FightButton.Roundhouse);
                input.UltimatePressed = pending.IsSet(FightButton.Pulse);
                pending = default;
                return input;
            }
        }

        public override void Spawned()
        {
            session = Runner.GetComponent<DuelMovementSession>();
            Debug.Log($"[Duel] spawned id={Object.Id} rate={Runner.TickRate} role={(Runner.IsServer ? "P1" : "P2")}");
            if (!HasStateAuthority) return;
            match = new MatchController();
            match.EventRaised += RecordContact;
            Begin(PlayerRef.None, true);
        }

        void RecordContact(CombatEvent e)
        {
            if (e.Kind != CombatEventKind.Hit && e.Kind != CombatEventKind.Blocked &&
                e.Kind != CombatEventKind.GuardBroken) return;
            var hit = new Contact { Frame = e.Frame, Move = e.Move, Kind = e.Kind,
                ComboHits = e.ComboHits, ComboDamageUnits = e.ComboDamageUnits,
                DamageUnits = (int)System.Math.Round(e.Amount * 100) };
            if (e.Source == FighterId.Player) firstHit = hit;
            else secondHit = hit;
            hitStop = Mathf.Max(hitStop, Strike.Get(e.Move).HitStopTicks(e.Kind != CombatEventKind.Hit));
        }

        void Begin(PlayerRef guest, bool newMatch)
        {
            roundKey++;
            endTicks = hitStop = 0;
            hostInput = guestInput = default;
            firstHit = secondHit = default;
            if (newMatch) match.StartMatch(Rules);
            else match.StartRound();
            Publish(guest);
        }

        void Publish(PlayerRef guest)
        {
            var s = match.Snapshot;
            Current = new CombatFrame
            {
                First = new Pose(s.Player), Second = new Pose(s.Rival),
                Frame = s.Frame, Guest = guest, RoundKey = roundKey, Round = s.RoundNumber,
                Remaining = s.RemainingFrames, Phase = s.Phase, Wins1 = s.PlayerWins, Wins2 = s.RivalWins,
                FirstHit = firstHit, SecondHit = secondHit, EndTicks = endTicks, HitStop = hitStop
            };
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !Runner.IsForward) return;
            var guest = PlayerRef.None;
            foreach (var player in Runner.ActivePlayers)
                if (player != Runner.LocalPlayer) { guest = player; break; }
            if (guest != Current.Guest) { Begin(guest, true); return; }
            if (guest == PlayerRef.None) return;

            var a = hostInput.Read(Runner, Runner.LocalPlayer, hitStop > 0);
            var b = guestInput.Read(Runner, guest, hitStop > 0);
            if (match.Snapshot.IsRoundOver)
            {
                endTicks = Mathf.Min(endTicks + 1, Intermission);
                if (match.Snapshot.Phase == MatchPhase.RoundEnded && endTicks == Intermission)
                {
                    Begin(guest, false);
                    return;
                }
                if (match.Snapshot.Phase == MatchPhase.MatchEnded && endTicks >= 30 && hostInput.Rematch)
                {
                    Begin(guest, true);
                    return;
                }
            }
            else if (hitStop > 0)
            {
                hitStop--;
                match.TickHitStop();
            }
            else match.Tick(a, b);
            if (match.Snapshot.IsRoundOver) hitStop = 0;
            Publish(guest);
        }

        public override void Render()
        {
            var state = Current;
            if (state.First.Facing == 0 || !session) return;
            if (!HasStateAuthority && TryGetSnapshotsBuffers(out var from, out var to, out var alpha))
            {
                var reader = GetPropertyReader<CombatFrame>(nameof(Current));
                var a = reader.Read(from);
                var b = reader.Read(to);
                if (a.RoundKey == b.RoundKey && b.RoundKey == state.RoundKey &&
                    b.Frame >= a.Frame && a.First.Facing != 0)
                {
                    state = b;
                    state.First.Position = Vector2.Lerp(a.First.Position, b.First.Position, alpha);
                    state.Second.Position = Vector2.Lerp(a.Second.Position, b.Second.Position, alpha);
                }
            }
            session.Present(state);
        }
    }
}
