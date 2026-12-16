using System;

namespace Cd.Combat
{
    /// <summary>Only this clock changes combat state. Rendering and the CPU consume snapshots.</summary>
    public sealed class MatchController : IMatchController
    {
        MatchRules rules;
        Fighter player, rival;
        int frame, round, remaining;
        bool playerLeft;

        public MatchSnapshot Snapshot { get; private set; }
        public event Action<CombatEvent> EventRaised;

        public void StartMatch(MatchRules rules = null)
        {
            this.rules = rules ?? MatchRules.Default;
            frame = round = 0;
            BeginRound();
        }

        public void StartRound()
        {
            if (Snapshot.Phase != MatchPhase.RoundEnded)
                throw new InvalidOperationException("仅在小局结束后开启下一小局。");
            BeginRound();
        }

        void BeginRound()
        {
            round++;
            remaining = rules.RoundFrames;
            playerLeft = true;
            player = new Fighter(rules, rules.PlayerStartX, 1);
            rival = new Fighter(rules, rules.RivalStartX, -1);
            Publish(MatchPhase.Playing);
            EventRaised?.Invoke(new CombatEvent(CombatEventKind.RoundStarted, frame, round));
        }

        public void Pause()
        {
            if (Snapshot.Phase == MatchPhase.Playing) Publish(MatchPhase.Paused);
        }

        public void Resume()
        {
            if (Snapshot.Phase == MatchPhase.Paused) Publish(MatchPhase.Playing);
        }

        public void Tick(InputFrame input) => Tick(input, default);

        public void Tick(InputFrame playerInput, InputFrame rivalInput)
        {
            if (Snapshot.Phase != MatchPhase.Playing) return;
            frame++;
            if (--remaining == 0) { Finish(); return; }
            double x1 = player.X, x2 = rival.X;
            player.Advance(playerInput, rules);
            rival.Advance(rivalInput, rules);
            ResolveBodies(x1, x2);
            player.Orient(playerLeft ? 1 : -1, x1);
            rival.Orient(playerLeft ? -1 : 1, x2);

            // Capture both contacts before recoil cancels either attack (including double KO).
            var a = player.Contact(rival);
            var b = rival.Contact(player);
            var first = Resolve(a, player, rival, FighterId.Player, FighterId.Rival);
            var second = Resolve(b, rival, player, FighterId.Rival, FighterId.Player);
            bool end = player.Hp <= 0 || rival.Hp <= 0;
            Publish(end ? MatchPhase.RoundEnded : MatchPhase.Playing);
            if (first.HasValue) EventRaised?.Invoke(first.Value);
            if (second.HasValue) EventRaised?.Invoke(second.Value);
            if (end) Finish();
        }

        CombatEvent? Resolve(Strike? hit, Fighter source, Fighter target, FighterId from, FighterId to)
        {
            if (!hit.HasValue) return null;
            double before = target.Hp;
            var kind = target.Receive(hit.Value, source.X <= target.X ? 1 : -1, source.Powered);
            source.Reward(hit.Value);
            return new CombatEvent(kind, frame, round, from, to, before - target.Hp);
        }

        void Finish()
        {
            Publish(MatchPhase.RoundEnded);
            EventRaised?.Invoke(new CombatEvent(CombatEventKind.RoundEnded, frame, round));
        }

        void ResolveBodies(double x1, double x2)
        {
            double wall = rules.ArenaHalfWidth;
            player.X = Math.Clamp(player.X, -wall, wall);
            rival.X = Math.Clamp(rival.X, -wall, wall);
            if (Math.Abs(player.Y - rival.Y) > 1.24)
            {
                if (Math.Abs(player.X - rival.X) > 1e-6) playerLeft = player.X < rival.X;
                return;
            }
            var left = playerLeft ? player : rival;
            var right = playerLeft ? rival : player;
            double gap = rules.MinSeparation;
            if (right.X - left.X >= gap) return;
            double oldLeft = playerLeft ? x1 : x2, oldRight = playerLeft ? x2 : x1;
            // Do not let walking toward a stationary opponent push them across the stage.
            double mid = (left.X + right.X) / 2;
            if (oldRight - oldLeft >= gap - 1e-8)
            {
                if (left.X > oldLeft && right.X >= oldRight) mid = right.X - gap / 2;
                if (right.X < oldRight && left.X <= oldLeft) mid = left.X + gap / 2;
            }
            mid = Math.Clamp(mid, -wall + gap / 2, wall - gap / 2);
            left.X = mid - gap / 2;
            right.X = mid + gap / 2;
        }

        void Publish(MatchPhase phase) => Snapshot = new MatchSnapshot(phase, frame, round,
            remaining, player.Snapshot(), rival.Snapshot());
    }
}
