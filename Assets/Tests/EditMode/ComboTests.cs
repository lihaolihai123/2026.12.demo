using System.Collections.Generic;
using NUnit.Framework;

namespace Cd.Combat.Tests
{
    public sealed class ComboTests
    {
        readonly MatchController game = new();
        readonly List<CombatEvent> hits = new();
        static readonly InputFrame Guard = new() { Guard = true };
        MatchSnapshot State => game.Snapshot;

        [OneTimeSetUp]
        public void Listen() => game.EventRaised += e =>
        {
            if (e.Kind is CombatEventKind.Hit or CombatEventKind.Blocked or CombatEventKind.GuardBroken)
                hits.Add(e);
        };

        [SetUp]
        public void Begin() => Reset();

        void Reset(double gap = .8, double hp = 300, double energy = 50, bool local = false)
        {
            hits.Clear();
            game.StartMatch(new MatchRules(-gap/2, gap/2, initialHp: hp, initialToken: energy,
                localAttackTiming: local));
        }

        static InputFrame Key(char key) => new()
        {
            NormalPressed = key == 'J', KickPressed = key == 'K', HeavyPressed = key == 'U',
            RoundhousePressed = key == 'I', UltimatePressed = key == 'P'
        };

        void Wait(int frames, InputFrame b = default)
        {
            for (int i=0; i<frames; i++) game.Tick(default, b);
        }

        // Hold block from the first confirmed hit until the string ends. Even one
        // actionable gap will turn the next contact into a block instead of a hit.
        void String(string route, int delay = 1, bool mirror = false)
        {
            for (int i=0; i<route.Length; ++i)
            {
                var defend = i == 0 ? default : Guard;
                for (int j=1; i>0 && j<delay; ++j)
                    game.Tick(mirror ? defend : default, mirror ? default : defend);
                var attack = Key(route[i]);
                game.Tick(mirror ? defend : attack, mirror ? attack : defend);
                for (int n=0; hits.Count<=i && n<35; n++)
                    game.Tick(mirror ? defend : default, mirror ? default : defend);
                Assert.AreEqual(i+1, hits.Count, route + " at " + i);
                Assert.AreEqual(CombatEventKind.Hit, hits[i].Kind);
                Assert.AreEqual(i+1, hits[i].ComboHits);
            }
        }

        [TestCase("JJU", 7450)]
        [TestCase("JKI", 9210)]
        [TestCase("KJU", 8450)]
        [TestCase("JUI", 9975)]
        [TestCase("JJKI", 9900)]
        [TestCase("JKUP", 11875)]
        [TestCase("KU", 7055)]
        [TestCase("UI", 9060)]
        [TestCase("JP", 7925)]
        public void FullWindowAndBothSides(string route, int hundredths)
        {
            foreach (var local in new[]{false,true})
            foreach (var mirror in new[]{false,true})
            foreach (var delay in new[]{1,6,12})
            {
                Reset(route[0]=='K' ? 1.19 : .97, local: local);
                String(route, delay, mirror);
                Assert.AreEqual(hundredths, hits[^1].ComboDamageUnits);
                Assert.AreEqual(300 - hundredths/100.0, mirror ? State.Player.Hp : State.Rival.Hp, .0001);
                if (route == "JKUP") Assert.AreEqual(39, mirror ? State.Rival.Token : State.Player.Token);
            }
        }

        [TestCase(8, 2)]
        [TestCase(9, 1)]
        public void PreBufferExpiresAtEightFrames(int before, int count)
        {
            game.Tick(Key('J'), default);
            Wait(11-before-2);
            game.Tick(Key('K'), default);
            Wait(55);
            Assert.AreEqual(count, hits.Count);
        }

        [Test]
        public void HitStopDoesNotConsumeCancelFrames()
        {
            String("J");
            for(int n=0;n<6;n++) game.TickHitStop();
            Assert.AreEqual(12, State.Player.CancelFrames);
            Wait(11);
            game.Tick(Key('K'), Guard);
            Wait(9, Guard);
            Assert.AreEqual(2, hits[^1].ComboHits);
        }

        [Test]
        public void LateInputAndSeparateHitsDoNotChain()
        {
            String("J");
            Wait(12);
            game.Tick(Key('K'), default);
            Wait(10);
            Assert.AreEqual(1,hits.Count);
            game.Tick(Key('K'), default);
            Wait(20);
            Assert.AreEqual(2,hits.Count);
            Assert.AreEqual(1,hits[^1].ComboHits);
            Assert.AreEqual(3400,hits[^1].ComboDamageUnits);
        }

        [Test]
        public void WhiffBlockAndTradeCancelNothing()
        {
            Reset(1.5);
            game.Tick(Key('J'),default);
            Wait(10);
            game.Tick(Key('P'),default);
            Wait(35);
            Assert.AreEqual(0,hits.Count);
            Assert.AreEqual(50,State.Player.Token);
            Reset();
            game.Tick(Key('J'),Guard);
            Wait(10, Guard);
            game.Tick(Key('I'),default);
            Wait(50);
            Assert.AreEqual(1,hits.Count);
            Assert.AreEqual(0,hits[0].ComboHits);
            Reset();
            game.Tick(Key('J'),Key('J'));
            Wait(10);
            Assert.AreEqual(2,hits.Count);
            Assert.AreEqual(0, State.Player.CancelFrames + State.Rival.CancelFrames);
            game.Tick(Key('K'),Key('K'));
            Wait(35);
            Assert.AreEqual(2,hits.Count);
        }

        [TestCase("JJ",'J')]
        [TestCase("JJKI",'J')]
        [TestCase("JJU",'P')]
        [TestCase("KJU",'I')]
        [TestCase("JP",'J')]
        public void InvalidRepeatOrFinisherMustRecover(string route, char key)
        {
            String(route);
            game.Tick(Key(key),default);
            Wait(30);
            Assert.AreEqual(route.Length,hits.Count);
        }

        [Test]
        public void PulseUsesEnergyAtCancelAndLauncherAllowsAirFollowup()
        {
            Reset(energy:36);
            String("J");
            game.Tick(Key('P'),default);
            Assert.AreEqual(49,State.Player.Token);
            Assert.AreEqual(MoveId.Normal,State.Player.Move);
            Reset(energy:37);
            String("U");
            Wait(4);
            Assert.Greater(State.Rival.Y,.1);
            game.Tick(Key('P'),Guard);
            Wait(8, Guard);
            Assert.AreEqual(0,State.Player.Token);
            Assert.AreEqual(2,hits[^1].ComboHits);
            Assert.Greater(State.Rival.Y,0);
        }

        [Test]
        public void KoUsesActualDamageAndNewRoundClearsCombo()
        {
            Reset(hp:40);
            String("JJ");
            Assert.AreEqual(4000,hits[^1].ComboDamageUnits);
            Assert.AreEqual(1,State.PlayerWins);
            game.StartRound();
            Assert.AreEqual(0,State.Player.ComboHits + State.Player.CancelFrames);
        }

        [Test]
        public void PoweredComboScalesOnce()
        {
            Reset(energy:100);
            for(int i=0;i<180;i++) game.Tick(new InputFrame {BreakthroughHeld=true},default);
            String("JJKI");
            Assert.AreEqual(11880,hits[^1].ComboDamageUnits);
        }
    }
}
