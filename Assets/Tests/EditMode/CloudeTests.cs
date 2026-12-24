using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public class CloudeTests
    {
        MatchController game;
        static InputFrame Jab => new InputFrame { NormalPressed = true };
        static InputFrame Guard => new InputFrame { Guard = true };

        [SetUp]
        public void Start() => Reset();

        void Reset(double hp = 300, double energy = 50, double distance = .78)
        {
            game = new MatchController();
            game.StartMatch(new MatchRules(-distance/2, distance/2, 3, .72,
                initialHp: hp, initialToken: energy));
        }

        MatchSnapshot Step(int n, InputFrame a = default, InputFrame b = default)
        {
            for (int i=0; i<n; ++i) game.Tick(i==0?a:a.HeldOnly(), i==0?b:b.HeldOnly());
            return game.Snapshot;
        }

        [TestCase(MoveId.Normal, 17)]
        [TestCase(MoveId.Heavy, 30)]
        [TestCase(MoveId.Kick, 24)]
        [TestCase(MoveId.Roundhouse, 39)]
        [TestCase(MoveId.Ultimate, 46)]
        public void ActiveWindowHitsOnlyOnce(MoveId id, int damage)
        {
            var s = Strike.Get(id);
            var i = new InputFrame { NormalPressed = id==MoveId.Normal, HeavyPressed=id==MoveId.Heavy,
                KickPressed=id==MoveId.Kick, RoundhousePressed=id==MoveId.Roundhouse, UltimatePressed=id==MoveId.Ultimate };
            Assert.AreEqual(300, Step(s.First-1,i).Rival.Hp);
            Assert.AreEqual(300-damage, Step(1).Rival.Hp);
            Assert.AreEqual(300-damage, Step(80).Rival.Hp);
            Assert.AreEqual(id==MoveId.Ultimate?0:63, game.Snapshot.Player.Token);
        }

        [Test] public void TradeAndRestart()
        {
            Reset(17);
            int results=0;
            game.EventRaised += e => { if(e.Kind==CombatEventKind.RoundEnded) ++results; };
            var s=Step(90,Jab,Jab);
            Assert.AreEqual(0,s.Rival.Hp+s.Player.Hp);
            Assert.AreEqual(1,results);
            Assert.AreEqual(11,s.Frame);
            game.StartRound();
            Assert.AreEqual(17,game.Snapshot.Player.Hp);
        }

        [Test] public void GuardBreak()
        {
            for (int i=0;i<4;i++) Step(30,Jab,Guard);
            Assert.AreEqual(0,game.Snapshot.Rival.Defense);
            Assert.AreEqual(FighterStateType.HitStun,game.Snapshot.Rival.State);
            Assert.Greater(game.Snapshot.Rival.Hp,290);
        }

        [Test] public void EvadeHighAndInterrupt()
        {
            Assert.AreEqual(300,Step(32,Jab,new InputFrame{Crouch=true}).Rival.Hp);
            Assert.AreEqual(300,Step(80,Jab,new InputFrame{HeavyPressed=true}).Player.Hp);
        }

        [Test] public void JumpCrossesAndMirrors()
        {
            var s=Step(52,new InputFrame{Right=true,JumpPressed=true});
            Assert.Greater(s.Player.X,s.Rival.X);
            Assert.AreEqual(-1,s.Player.Facing);
            Step(50,new InputFrame{Left=true});
            Assert.AreEqual(283,Step(12,Jab).Rival.Hp);
        }

        [Test] public void WhiffNoReward()
        {
            Reset(distance:2.5);
            var s=Step(60,Jab);
            Assert.AreEqual(300,s.Rival.Hp);
            Assert.AreEqual(50,s.Player.Token);
        }

        [Test] public void UpgradeOnce()
        {
            Reset(energy:100);
            var hold=new InputFrame{BreakthroughHeld=true};
            Assert.AreEqual(0,Step(179,hold).Player.Level);
            Assert.AreEqual(1,Step(1,hold).Player.Level);
            Assert.AreEqual(50,game.Snapshot.Player.Token);
            Assert.AreEqual(279.6,Step(12,Jab).Rival.Hp,0.001);
        }
    }
}
