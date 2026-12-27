using Fusion;
using UnityEngine;
using Cd.Combat;

namespace ArenaDemo.Networking
{
    public enum RoomPhase { Selecting, Loading, Fighting }
    public enum RoomOp { Sit, Stand, Pick, Map, Ready, Start, Loaded, Return, Move, Greet }

    public sealed partial class DuelMovement
    {
        public struct RoomFrame : INetworkStruct
        {
            public PlayerRef Guest;
            public RoomPhase Phase;
            public int Map, P1, P2, Locked, Loaded, Revision;
            public bool Ready(int slot) => (Locked & (1 << slot)) != 0;
        }

        public struct Visitor : INetworkStruct
        {
            public PlayerRef Player;
            public Vector2 Position;
            public TickTimer Greeting;
        }

        [Networked] public RoomFrame Room { get; private set; }
        [Networked, Capacity(4)] public NetworkArray<Visitor> Visitors => default;
        DuelRoom lobby;
        TickTimer countdown, timeout;

        void AttachRoom()
        {
            lobby = Runner.GetComponent<DuelRoom>();
            if (!lobby) return;
            lobby.Table = this;
            if (HasStateAuthority) Room = new RoomFrame { P1 = 1, Map = Cd.Duel.DuelMenu.FirstMapId, Revision = 1 };
        }

        public void Send(RoomOp op, int value = 0, Vector2 position = default)
        {
            if (!lobby || !Object || !Object.IsValid) return;
            if (HasStateAuthority) Command(Runner.LocalPlayer, op, value, position, Room.Revision);
            else RPC_Request(op, value, position, Room.Revision);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        void RPC_Request(RoomOp op, int value, Vector2 position, int revision, RpcInfo info = default)
        {
            if (lobby) Command(info.Source, op, value, position, revision);
        }

        void Command(PlayerRef sender, RoomOp op, int value, Vector2 position, int revision)
        {
            var r = Room;
            bool host = sender == Runner.LocalPlayer;
            if (sender == PlayerRef.None) return;
            if (lobby.Ranked && op != RoomOp.Loaded) return;
            if (lobby.Plaza && (op == RoomOp.Move || op == RoomOp.Greet))
            {
                for (int i = 0; i < Visitors.Length; i++)
                {
                    var v = Visitors[i];
                    if (v.Player != sender) continue;
                    if (op == RoomOp.Greet) v.Greeting = TickTimer.CreateFromSeconds(Runner, 2);
                    else if (float.IsFinite(position.x) && float.IsFinite(position.y))
                        v.Position = new Vector2(Mathf.Clamp(position.x, 85, 1195), Mathf.Clamp(position.y, 320, 555));
                    Visitors.Set(i, v);
                    break;
                }
                return;
            }
            if (revision != r.Revision) return;
            if (op == RoomOp.Sit && lobby.Plaza && !host && r.Guest == PlayerRef.None)
            {
                SetGuest(sender);
                return;
            }
            if (!host && r.Guest != sender) return;
            int bit = host ? 1 : 2;
            if (op == RoomOp.Loaded && r.Phase == RoomPhase.Loading)
            {
                r.Loaded |= bit;
                if (r.Loaded == 3 && !countdown.IsRunning) countdown = TickTimer.CreateFromSeconds(Runner, 1);
            }
            else if (op == RoomOp.Return && r.Phase == RoomPhase.Fighting && Current.Phase == MatchPhase.MatchEnded)
            {
                ResetSelection(ref r);
            }
            else if (op == RoomOp.Stand && lobby.Plaza && r.Phase == RoomPhase.Selecting)
            {
                SetGuest(PlayerRef.None);
                return;
            }
            else if (r.Phase == RoomPhase.Selecting)
            {
                switch (op)
                {
                    case RoomOp.Pick when value == 0 || value == 1:
                        if (host) r.P1 = value; else r.P2 = value;
                        r.Locked &= ~bit;
                        break;
                    case RoomOp.Map when host && Cd.Duel.DuelMenu.SupportsMapId(value) && r.Map != value:
                        r.Map = value;
                        r.Locked = 0;
                        r.Revision++;
                        break;
                    case RoomOp.Ready:
                        if (value == 1) r.Locked |= bit;
                        else r.Locked &= ~bit;
                        break;
                    case RoomOp.Start when host && r.Guest != PlayerRef.None && r.Locked == 3:
                        r.Phase = RoomPhase.Loading;
                        r.Loaded = 0;
                        r.Revision++;
                        countdown = default;
                        timeout = TickTimer.CreateFromSeconds(Runner, 75);
                        break;
                    default: return;
                }
            }
            Room = r;
        }

        static void ResetSelection(ref RoomFrame r)
        {
            r.Phase = RoomPhase.Selecting;
            r.Locked = r.Loaded = 0;
            r.Revision++;
        }

        void SetGuest(PlayerRef next)
        {
            var r = Room;
            r.Guest = next;
            ResetSelection(ref r);
            Room = r;
            Begin(next, true);
        }

        void TrackVisitors()
        {
            for (int i = 0; i < Visitors.Length; i++)
            {
                var v = Visitors[i];
                if (v.Player != PlayerRef.None && !Runner.IsPlayerValid(v.Player)) Visitors.Set(i, default);
            }
            foreach (var player in Runner.ActivePlayers)
            {
                int empty = -1;
                for (int i = 0; i < Visitors.Length; i++)
                {
                    if (Visitors[i].Player == player) { empty = -1; break; }
                    if (Visitors[i].Player == PlayerRef.None && empty < 0) empty = i;
                }
                if (empty >= 0) Visitors.Set(empty, new Visitor { Player = player, Position = new Vector2(250 + empty * 255, 455) });
            }
        }

        bool AdvanceRoom(ref PlayerRef guest)
        {
            if (lobby.Plaza)
            {
                TrackVisitors();
                guest = Room.Guest;
                if (guest != PlayerRef.None && !Runner.IsPlayerValid(guest)) guest = PlayerRef.None;
            }
            if (guest != Room.Guest)
            {
                if (lobby.Ranked && Room.Guest != PlayerRef.None && Room.Phase == RoomPhase.Fighting)
                {
                    // Preserve the final frame for settlement even if the guest closes immediately.
                    lobby.OpponentConceded = true;
                    return false;
                }
                SetGuest(guest);
                return false;
            }
            var r = Room;
            if (r.Phase == RoomPhase.Loading)
            {
                if (r.Loaded == 3 && countdown.Expired(Runner))
                {
                    r.Phase = RoomPhase.Fighting;
                    Begin(guest, true);
                }
                else if (timeout.Expired(Runner)) ResetSelection(ref r);
                Room = r;
                return false;
            }
            return r.Phase == RoomPhase.Fighting;
        }
    }
}
