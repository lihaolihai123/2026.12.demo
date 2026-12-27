using System.Collections;
using ArenaDemo.Networking;
using Cd.Combat;
using Fusion;
using UnityEngine;
using static Cd.Duel.MenuCanvas;

namespace Cd.Duel
{
    public sealed partial class DuelMenu
    {
        const int RowsPerPage = 8;
        RankDirectory directory;
        RankCard opponent;
        string rankReport;
        int rankHero = 1, boardPage;
        float nextTicket, pairedAt, attemptSince;
        bool conceding;

        void UpdateRankPage()
        {
            if (directory == null) return;
            directory.Tick();
            if (directory.Changed)
            {
                directory.Changed = false;
                if (page == Page.Ladder || page == Page.Rank || page == Page.Results && ranked) refresh = true;
            }
            if (page == Page.Queue && status)
            {
                int elapsed = (int)(Time.unscaledTime - connectingSince);
                status.text = $"{elapsed/60:00} : {elapsed%60:00}";
                if (elapsed >= 180) Leave(Page.Rank, "暂时没有其他玩家，请稍后重新匹配。");
            }
        }

        void JoinQueue()
        {
            if (leaving || room || HasBattle || loading) return;
            LocalPads.Assign(MenuPad, null, true);
            ranked = true;
            wasConnected = Cpu = conceding = false;
            nextTicket = pairedAt = 0;
            opponent = default;
            rankReport = "";
            connectingSince = Time.unscaledTime;
            Show(Page.Queue);
            FindRankRoom();
        }

        void FindRankRoom()
        {
            attemptSince = Time.unscaledTime;
            wasConnected = false;
            nextTicket = pairedAt = 0;
            refresh = true;
            room = new GameObject("CN Ranked Duel").AddComponent<DuelRoom>();
            room.Failed += OnFailed;
            room.FindMatch(directory.Record.self, rankHero);
        }

        void SyncRank()
        {
            if (!Table || string.IsNullOrEmpty(room.Code))
            {
                if (wasConnected || Time.unscaledTime - attemptSince > 60)
                    EndRankConnection("中国区连接已中断。");
                return;
            }
            var r = Table.Room;
            if (r.Revision == 0) return;
            if (!wasConnected)
            {
                wasConnected = true;
                seat = Seat;
                refresh = true;
            }
            snapshot = r;
            if (active && Table.Current.Phase == MatchPhase.MatchEnded)
            {
                ResolveRank((Table.Current.Wins1 > Table.Current.Wins2) == (seat == 0));
                return;
            }
            if (room.OpponentConceded && active)
            {
                ResolveRank(true);
                Leave(Page.Rank, "对方退出    " + rankReport);
                return;
            }
            if (r.Phase == RoomPhase.Selecting)
            {
                if (loading || HasBattle) { Leave(Page.Rank,"对手离开或加载超时，积分不变。"); return; }
                if (r.Guest == PlayerRef.None) { pairedAt = 0; return; }
                if (pairedAt == 0) pairedAt = Time.unscaledTime;
                if (Time.unscaledTime - pairedAt > 15)
                { Leave(Page.Rank,"匹配确认超时，请检查双方玩家编号是否不同。"); return; }
                if (!room.Host && r.Guest == room.Runner.LocalPlayer && Time.unscaledTime >= nextTicket)
                {
                    nextTicket = Time.unscaledTime + 1;
                    Table.SendRankCard();
                }
                return;
            }
            if (!room.Opponent.Valid || !ReadRoomMap(r.Map)) return;
            opponent = room.Opponent;
            Picks[0] = r.P1; Picks[1] = r.P2; locked = r.Locked;
            if (r.Phase == RoomPhase.Loading) StartLoad();
            else if (!loading && HasBattle && !active) EnterBattle();
        }

        void ResolveRank(bool won, bool confirmed = true)
        {
            var record = directory.Record;
            var before = record.self;
            if (!record.Resolve(won,confirmed ? opponent : default)) return;
            directory.Save();
            var after = record.self;
            string change = after.Title == before.Title ? after.Title :
                (won ? "晋升 " : "降至 ") + after.Title;
            rankReport = (won ? "胜利" : "败北") + "    " + before.points + " → " + after.points + " 分    " + change;
        }

        void EndRankConnection(string reason)
        {
            if (directory.Record.pending)
            {
                bool completed = HasBattle && Battle.State.Phase == MatchPhase.MatchEnded;
                bool won = completed && (Battle.State.PlayerWins > Battle.State.RivalWins) == (seat == 0);
                ResolveRank(won, completed);
            }
            Leave(Page.Rank, string.IsNullOrEmpty(rankReport) ? reason + "  未计分。" : rankReport);
        }

        void Concede()
        {
            if (conceding || leaving) return;
            if (!directory.Record.pending) { Leave(Page.Rank, rankReport); return; }
            conceding = true;
            if (Table) Table.RPC_Concede();
            ResolveRank(false);
            StartCoroutine(ExitRank(true));
        }

        void QueueAgain()
        {
            if (!leaving && page == Page.Results) StartCoroutine(ExitRank(false));
        }

        IEnumerator ExitRank(bool surrender)
        {
            if (surrender) yield return new WaitForSecondsRealtime(.45f);
            if (leaving || !ranked) yield break;
            Leave(Page.Rank,rankReport);
            if (surrender) yield break;
            while (leaving) yield return null;
            if (page == Page.Rank) JoinQueue();
        }

        void OpenLadder() { boardPage = 0; Show(Page.Ladder); }
        int LastBoardPage => Mathf.Max(0,(directory.Record.board.Count-1)/RowsPerPage);
        void ShiftBoard(int d)
        {
            boardPage = Mathf.Clamp(boardPage+d,0,LastBoardPage);
            refresh = true;
        }

        void RankHub()
        {
            var me = directory.Record.self;
            int tier = RankLadder.Tier(me.points);
            ui.Art(heroArt,0,0,1280,720);
            ui.Fill(0,0,1280,720,Alpha(Ink,.84f));
            ui.Header("排位对战","RANKED   /   S1","中国大陆    ·    真人 1 对 1    /    三局两胜");
            PanelBox(54,112,685,512);
            ui.Label(me.Tag,86,138,365,42,23,Soft,Left,true);
            ui.Label($"{me.wins} 胜    {me.losses} 负",425,138,278,42,22,Cyan,Right);
            ui.Label(me.Title,86,178,324,88,60,Gold,Left,true);
            ui.Label(me.points+"   分",401,185,300,75,40,Ivory,Right,true);
            bool top = tier == RankLadder.Titles.Length-1;
            int next = top ? me.points : RankLadder.Floors[tier+1];
            float progress = top ? 1 : Mathf.InverseLerp(RankLadder.Floors[tier],next,me.points);
            ui.Fill(88,275,612,10,Panel);
            if (progress > 0) ui.Fill(88,275,612*progress,10,Gold);
            ui.Label(top ? "已达到最高段位" : $"距 {RankLadder.Titles[tier+1]} 还差 {next-me.points} 分",88,297,586,40,21,Soft,Left);
            ui.Label("出战角色",87,354,195,46,24,Ivory,Left,true);
            for (int i=0;i<2;i++)
            {
                int hero = 1-i;
                int x=87+i*313;
                ui.Art(faces[hero],x,413,295,141,0,.19f,1,.56f);
                ui.Fade(x,478,295,76,Ink);
                ui.Label(Names[hero],x,503,295,46,25,rankHero == hero ? Gold : Ivory,Center,true);
                ui.Frame(x,413,295,141,rankHero == hero ? Gold : Soft,rankHero == hero ? 4 : 1);
                ui.Hit(Names[hero],x,413,295,141,()=>{rankHero=hero;refresh=true;});
            }
            ui.Label("←  →   切换角色      /      场地随机",87,563,611,41,19,Soft,Center);
            PanelBox(769,112,458,374);
            ui.Label("段位晋升",800,132,226,44,26,Gold,Left,true);
            ui.Label("所需积分",1047,132,144,44,19,Soft,Right);
            for(int i=0;i<RankLadder.Titles.Length;i++)
            {
                int y=181+i*40;
                if (tier==i) ui.Fill(788,y,417,39,Alpha(Cyan,.14f));
                ui.Label($"0{i+1}     "+RankLadder.Titles[i],803,y,225,39,21,tier==i?Cyan:Ivory,Left,true);
                ui.Label(RankLadder.Floors[i].ToString(),1050,y,140,39,21,tier==i?Cyan:Ivory,Right);
            }
            ui.Button(Nav("X","B") + "    排行榜",770,504,455,47,OpenLadder,false,22);
            ui.Button(Nav("A","Enter") + "    开始匹配",770,563,455,61,JoinQueue,true,27);
            PadFooter(message!="" ? message : "胜 +25    负 −15    ·    最低 0 分，按积分升降段    /    开战后退出计负",Back,"主菜单");
        }

        void Matchmaking()
        {
            Hero();
            ui.Header("排位匹配","MATCHMAKING","S1    /    中国大陆    ·    CN");
            PanelBox(63,149,503,412);
            var me = directory.Record.self;
            ui.Label(me.Title+"    /    "+me.points+" 分    ·    "+Names[rankHero],88,178,454,58,25,Gold,Center,true);
            ui.Label(wasConnected?"正在寻找真人对手":"正在连接中国区",78,242,473,64,32,Ivory,Center,true);
            status=ui.Label("00 : 00",87,312,455,84,50,Cyan,Center,true);
            ui.Label("匹配成功后自动进入对战",82,394,464,44,20,Soft);
            ui.Button("取消匹配",144,462,340,59,Back);
            PadFooter("仅匹配同版本玩家    /    等待期间可取消，不扣分。",Back,"取消");
        }

        void Leaderboard()
        {
            var self = directory.Record.self;
            var list = directory.Record.board;
            int mine = list.FindIndex(c=>c.id==self.id);
            boardPage = Mathf.Min(boardPage,LastBoardPage);
            ui.Fill(0,0,1280,720,Ink);
            ui.Header("排位榜","S1   /   TOP 100","中国大陆    ·    "+directory.Status);
            ui.Label(mine>=0 ? "我的排名    #"+(mine+1) : self.Games==0 ? "完成首场排位后上榜" : "暂未进入前 100",
                63,98,430,56,25,Gold,Left,true);
            ui.Label(self.Tag+"     /     "+self.Title+"    "+self.points+" 分",566,98,649,56,24,Ivory,Right);
            void Line(int y,string pos,string name,string tier,string score,string result,string rate,Color tint)
            {
                ui.Label(pos,68,y,104,46,21,tint,Center,true);
                ui.Label(name,229,y,260,46,22,tint,Left,true);
                ui.Label(tier,480,y,132,46,21,tint);
                ui.Label(score,657,y,140,46,23,tint,Right,true);
                ui.Label(result,844,y,192,46,20,tint);
                ui.Label(rate,1041,y,152,46,21,tint,Right);
            }
            Line(159,"名次","玩家","段位","积分","胜 / 负","胜率",Soft);
            ui.Fill(63,205,1154,2,Gold);
            for (int i=0;i<RowsPerPage;i++)
            {
                int n=boardPage*RowsPerPage+i;
                if (n>=list.Count) break;
                var c=list[n]; int y=210+46*i;
                ui.Fill(63,y,1154,44,n==mine?Alpha(Cyan,.16f):i%2==0?Panel:Ink);
                Line(y,(n+1).ToString("00"),c.Tag+(n==mine?"    你":""),c.Title,c.points.ToString(),
                    $"{c.wins} / {c.losses}",(100f*c.wins/c.Games).ToString("0.#")+"%",n==mine?Cyan:n<3?Gold:Ivory);
            }
            if (list.Count==0) ui.Label("尚无排位战绩",166,338,949,91,28,Soft);
            ui.Button(Nav("X","R") + "    刷新",64,590,193,49,()=>directory.Connect(),false,21);
            if (boardPage>0) ui.Button("上一页",374,590,172,49,()=>ShiftBoard(-1),false,20);
            ui.Label($"{boardPage+1} / {LastBoardPage+1}",555,590,163,49,20,Gold);
            if (boardPage<LastBoardPage) ui.Button("下一页",726,590,172,49,()=>ShiftBoard(1),false,20);
            ui.Button(Nav("A","Enter") + "   排位对战",1003,590,212,49,Back,true,21);
            PadFooter((MenuPad == null ? "← →" : $"← → 或 {Nav("LB","")} / {Nav("RB","")}") +
                "   翻页    /    离线时显示缓存    /    同分先比较胜场，再比较负场。",Back,"排位");
        }
    }
}
