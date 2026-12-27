using Cd.Combat;
using Fusion;

namespace ArenaDemo.Networking
{
    public sealed partial class DuelMovement
    {
        internal void SendRankCard()
        {
            if (!lobby || !lobby.Ranked || HasStateAuthority) return;
            var c = lobby.LocalCard;
            RPC_QueueCard(c.id, c.points, c.wins, c.losses, lobby.RankedPick);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        void RPC_QueueCard(string id, int points, int wins, int losses, int pick, RpcInfo info = default)
        {
            var r = Room;
            if (!lobby || !lobby.Ranked || r.Guest == PlayerRef.None || r.Guest != info.Source ||
                r.Phase != RoomPhase.Selecting || pick < 0 || pick > 1) return;
            var peer = new RankCard { id=id, points=points, wins=wins, losses=losses };
            var me = lobby.LocalCard;
            if (!peer.Valid || me.id == peer.id) return;
            Runner.SessionInfo.IsOpen = false;
            lobby.Opponent = peer;
            r.P1 = lobby.RankedPick;
            r.P2 = pick;
            r.Map = Cd.Duel.DuelMenu.FirstMapId + UnityEngine.Random.Range(0, Cd.Duel.DuelMenu.MapCount);
            r.Locked = 3;
            r.Loaded = 0;
            r.Phase = RoomPhase.Loading;
            r.Revision++;
            countdown = default;
            timeout = TickTimer.CreateFromSeconds(Runner,75);
            Room = r;
            RPC_OpponentCard(me.id,me.points,me.wins,me.losses);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All, InvokeLocal = false)]
        void RPC_OpponentCard(string id, int points, int wins, int losses)
        {
            if (!lobby || !lobby.Ranked) return;
            var peer = new RankCard { id=id, points=points, wins=wins, losses=losses };
            if (peer.Valid && peer.id != lobby.LocalCard.id) lobby.Opponent = peer;
        }

        [Rpc(RpcSources.All, RpcTargets.All, InvokeLocal = false)]
        public void RPC_Concede(RpcInfo info = default)
        {
            if (!lobby || !lobby.Ranked || Room.Phase != RoomPhase.Fighting ||
                Current.Phase == MatchPhase.MatchEnded || info.Source == Runner.LocalPlayer) return;
            if (!HasStateAuthority || info.Source == Room.Guest) lobby.OpponentConceded = true;
        }
    }
}
