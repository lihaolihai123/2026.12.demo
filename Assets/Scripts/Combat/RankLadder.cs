using System;
using System.Collections.Generic;

namespace Cd.Combat
{
    [Serializable]
    public struct RankCard
    {
        public string id;
        public int points, wins, losses;
        public int Games => wins + losses;
        public bool Valid => id != null && Guid.TryParseExact(id,"N",out _) &&
            wins >= 0 && wins <= 1000000 && losses >= 0 && losses <= 1000000 &&
            points >= 0 && points <= wins * RankLadder.Win;
        public string Tag => "旅人 " + id.Substring(0, 6).ToUpperInvariant();
        public string Title => RankLadder.Titles[RankLadder.Tier(points)];
        public RankCard After(bool won)
        {
            var copy = this;
            if (won) { copy.wins++; copy.points += RankLadder.Win; }
            else { copy.losses++; copy.points = Math.Max(0, points - RankLadder.Loss); }
            return copy;
        }
    }

    [Serializable]
    public sealed class SeasonRecord
    {
        public RankCard self;
        public List<RankCard> board = new();
        public bool pending;

        public void Begin() => pending = true;
        public bool Resolve(bool won, RankCard opponent)
        {
            if (!pending) return false;
            pending = false;
            self = self.After(won);
            board = RankLadder.Merge(board, opponent.Valid ? new[]{opponent.After(!won)} : Array.Empty<RankCard>(), self);
            return true;
        }
    }

    public static class RankLadder
    {
        public const int Win = 25, Loss = 15, Capacity = 100;
        public static readonly string[] Titles = { "初星", "流火", "惊雷", "破晓", "凌云", "星穹", "天极" };
        public static readonly int[] Floors = { 0, 100, 250, 450, 700, 1000, 1400 };
        public static int Tier(int score)
        {
            for (int i = Floors.Length - 1; i > 0; i--)
                if (score >= Floors[i]) return i;
            return 0;
        }

        // A newer result can be a loss. Merge by completed matches, never by peak score.
        public static List<RankCard> Merge(IEnumerable<RankCard> local, IEnumerable<RankCard> remote, RankCard self)
        {
            var rows = new Dictionary<string,RankCard>(StringComparer.OrdinalIgnoreCase);
            void Accept(RankCard row)
            {
                if (!row.Valid || row.Games == 0 || string.Equals(row.id,self.id,StringComparison.OrdinalIgnoreCase)) return;
                if (!rows.TryGetValue(row.id,out var old) || row.Games > old.Games ||
                    (row.Games == old.Games && Compare(row,old) < 0)) rows[row.id] = row;
            }
            foreach (var row in local) Accept(row);
            foreach (var row in remote) Accept(row);
            if (self.Valid && self.Games > 0) rows[self.id] = self;
            var list = new List<RankCard>(rows.Values);
            list.Sort(Compare);
            if (list.Count > Capacity) list.RemoveRange(Capacity,list.Count-Capacity);
            return list;
        }

        static int Compare(RankCard a, RankCard b)
        {
            int order = b.points.CompareTo(a.points);
            if (order == 0) order = b.wins.CompareTo(a.wins);
            if (order == 0) order = a.losses.CompareTo(b.losses);
            return order != 0 ? order : string.CompareOrdinal(a.id,b.id);
        }
    }
}
