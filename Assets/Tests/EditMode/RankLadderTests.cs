using System;
using System.Linq;
using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class RankLadderTests
    {
        static RankCard Card(int wins = 0, int losses = 0, int points = 0) =>
            new() { id = Guid.NewGuid().ToString("N"), wins = wins, losses = losses, points = points };

        [TestCase(100, "流火")]
        [TestCase(250, "惊雷")]
        [TestCase(450, "破晓")]
        [TestCase(700, "凌云")]
        [TestCase(1000, "星穹")]
        [TestCase(1400, "天极")]
        public void PromoteAtThresholdAndDropBelowIt(int floor, string name)
        {
            var card = Card(floor/25-1, 0, floor-25);
            var promoted = card.After(true);
            Assert.AreEqual(name, promoted.Title);
            Assert.AreEqual(card.Title, promoted.After(false).Title);
            Assert.AreNotEqual(name, RankLadder.Titles[RankLadder.Tier(floor-1)]);
        }

        [Test]
        public void ResultRequiresStartedMatchAndCountsOnlyOnceForEitherSeat()
        {
            var a = new SeasonRecord {self=Card()};
            var b = new SeasonRecord {self=Card()};
            Assert.IsFalse(a.Resolve(true,b.self));
            Assert.IsEmpty(a.board);
            var before = a.self;
            a.Begin();
            b.Begin();
            Assert.IsTrue(a.Resolve(false,b.self));
            Assert.IsTrue(b.Resolve(true,before));
            Assert.IsFalse(b.Resolve(true,before));
            Assert.AreEqual(0,a.self.points);
            Assert.AreEqual("初星",a.self.Title);
            Assert.AreEqual(1,a.self.losses);
            Assert.AreEqual(25,b.self.points);
            CollectionAssert.AreEqual(a.board,b.board);
            Assert.AreEqual(b.self,a.board[0]);
        }

        [Test]
        public void MergePreservesLocalProfileAndMostRecentLoss()
        {
            var me = Card(1,0,25);
            var previous = Card(4,0,100);
            var lost = previous.After(false);
            var merged = RankLadder.Merge(new[]{lost}, new[]{previous,me.After(true),Card(),Card(0,0,100),default}, me);
            Assert.AreEqual(85,lost.points);
            CollectionAssert.AreEqual(new[]{lost,me},merged);
        }

        [Test]
        public void SortByScoreThenWinsThenFewestLossesWithTop100Limit()
        {
            var a = Card(4,0,100);
            var b = Card(7,5,100);
            var c = Card(7,6,100);
            var rows = RankLadder.Merge(Enumerable.Range(0,120).Select(_=>Card(1,0,25)),new[]{a,b,c},Card());
            Assert.AreEqual(100,rows.Count);
            CollectionAssert.AreEqual(new[]{b,c,a},rows.Take(3));
        }
    }
}
