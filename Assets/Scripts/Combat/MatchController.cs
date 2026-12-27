using System;

namespace Cd.Combat
{
    /// <summary>Only this clock changes combat state. Rendering and the CPU consume snapshots.</summary>
    public sealed partial class MatchController : IMatchController
    {
        MatchRules rules;
        Fighter player, rival;
        const int WinsRequired = 2;
        int frame, round, remaining, playerWins, rivalWins;
        bool playerLeft;
        double maxSeparation, arenaHalfWidth;

        public MatchSnapshot Snapshot { get; private set; }
        // The 30 fps shots use the 60 Hz battle clock. V2 cuts from F47 to F203
        // and closes the book at F353. Neither shot advances the round timer.
        public const int RiceImpactTick = 417 * 2, RiceDurationTicks = 462 * 2;
        public const int BookImpactTick = (47 + 353 - 203) * 2, BookDurationTicks = 295 * 2;
        public int FinisherTick { get; private set; }
        public bool PlayerCasting => FinisherTick > 0 && playerCast;
        public bool BookCasting => FinisherTick > 0 && !(playerCast ? playerFish : rivalFish);
        bool playerFish, rivalFish, playerCast;
        public event Action<CombatEvent> EventRaised;

        public DuelCheckpoint CaptureOnline()
        {
            if (rules != MatchRules.OnlineDuel)
                throw new InvalidOperationException("仅联机对战可保存回滚状态。");
            return new DuelCheckpoint
            {
                Player = player.CaptureOnline(), Rival = rival.CaptureOnline(),
                Frame = frame, Phase = Snapshot.Phase, RoundNumber = round, RemainingFrames = remaining,
                PlayerWins = playerWins, RivalWins = rivalWins, PlayerLeft = playerLeft ? 1 : 0,
                ArenaHalfWidth = arenaHalfWidth, MaxSeparation = maxSeparation,
                PlayerMotion = playerMotion, RivalMotion = rivalMotion, StopUntil = stopUntil,
                FilmTick = (ushort)FinisherTick, WindupTick = (byte)ChargeTick, ContestTick = (byte)ClashTick,
                P1Error = (sbyte)PlayerError, P2Error = (sbyte)RivalError, Winner = (byte)ClashWinner,
                Caster = playerCast ? (byte)1 : (byte)0, StopReason = StoppedBy
            };
        }

        // Restore without calling BeginRound or replaying external effects. In particular,
        // listeners must never receive a second RoundStarted event during reconciliation.
        public void RestoreOnline(DuelCheckpoint checkpoint)
        {
            if (checkpoint.Phase == MatchPhase.NotStarted || checkpoint.RoundNumber < 1)
                throw new ArgumentException("未初始化的联机回滚状态。", nameof(checkpoint));
            if (rules != MatchRules.OnlineDuel)
            {
                rules = MatchRules.OnlineDuel;
                player = new Fighter(rules, rules.PlayerStartX, 1, 0);
                rival = new Fighter(rules, rules.RivalStartX, -1, 0);
            }
            playerFish = checkpoint.Player.IsFish;
            rivalFish = checkpoint.Rival.IsFish;
            playerMotion = checkpoint.PlayerMotion;
            rivalMotion = checkpoint.RivalMotion;
            stopUntil = checkpoint.StopUntil;
            FinisherTick = checkpoint.FinisherTick;
            ChargeTick = checkpoint.ChargeTick;
            ClashTick = checkpoint.ClashTick;
            PlayerError = checkpoint.PlayerError;
            RivalError = checkpoint.RivalError;
            ClashWinner = checkpoint.ClashWinner;
            playerCast = checkpoint.Caster != 0;
            StoppedBy = checkpoint.StoppedBy;
            frame = checkpoint.Frame;
            round = checkpoint.RoundNumber;
            remaining = checkpoint.RemainingFrames;
            playerWins = checkpoint.PlayerWins;
            rivalWins = checkpoint.RivalWins;
            playerLeft = checkpoint.PlayerLeft != 0;
            arenaHalfWidth = checkpoint.ArenaHalfWidth;
            maxSeparation = checkpoint.MaxSeparation;
            player.RestoreOnline(checkpoint.Player);
            rival.RestoreOnline(checkpoint.Rival);
            Publish(checkpoint.Phase);
        }

        public void StartMatch(MatchRules rules = null)
            => StartMatch(rules, false, false);

        void StartMatch(MatchRules rules, bool firstFish, bool secondFish)
        {
            playerFish = firstFish;
            rivalFish = secondFish;
            this.rules = rules ?? MatchRules.Default;
            arenaHalfWidth = this.rules.ArenaHalfWidth;
            maxSeparation = 2 * arenaHalfWidth;
            frame = round = playerWins = rivalWins = 0;
            BeginRound(0, 0);
        }

        public void StartOnlineMatch(bool playerIsFish, bool rivalIsFish)
            => StartMatch(MatchRules.OnlineDuel, playerIsFish, rivalIsFish);

        // The host fixes both limits once per match. Neither client measures its viewport
        // during simulation, and subsequent rounds keep the limits in the checkpoint.
        public void SetOnlineArena(double halfWidth, double separation)
        {
            if (rules != MatchRules.OnlineDuel)
                throw new InvalidOperationException("请先开始联机对局。");
            if (!double.IsFinite(halfWidth) || halfWidth < rules.MinSeparation / 2)
                throw new ArgumentOutOfRangeException(nameof(halfWidth));
            if (!double.IsFinite(separation) || separation < rules.MinSeparation)
                throw new ArgumentOutOfRangeException(nameof(separation));
            arenaHalfWidth = halfWidth;
            maxSeparation = Math.Min(2 * halfWidth, separation);
            ResolveBodies(player.X, rival.X);
            Publish(Snapshot.Phase);
        }

        public void StartLocalMatch(bool playerIsFish, bool rivalIsFish, bool continuePractice = false,
            double? stageHalfWidth = null)
        {
            double earned = continuePractice ? Snapshot.Player.Token : 0;
            var localRules = stageHalfWidth.HasValue ? MatchRules.LocalArena(stageHalfWidth.Value) : MatchRules.LocalDuel;
            StartMatch(localRules, playerIsFish, rivalIsFish);
            if (continuePractice)
            {
                player.KeepPracticeEnergy(earned);
                Publish(MatchPhase.Playing);
            }
        }

        public void StartRound()
        {
            if (Snapshot.Phase != MatchPhase.RoundEnded)
                throw new InvalidOperationException("仅在小局结束后开启下一小局。");
            BeginRound(player.Level, rival.Level);
        }

        void BeginRound(int playerLevel, int rivalLevel)
        {
            ResetFinisher();
            round++;
            remaining = rules.RoundFrames;
            playerLeft = true;
            player = new Fighter(rules, rules.PlayerStartX, 1, playerLevel, playerFish);
            rival = new Fighter(rules, rules.RivalStartX, -1, rivalLevel, rivalFish);
            ResolveBodies(player.X, rival.X);
            Publish(MatchPhase.Playing);
            EventRaised?.Invoke(new CombatEvent(CombatEventKind.RoundStarted, frame, round));
        }

        public void Pause()
        {
            ClearBufferedAttacks();
            if (Snapshot.Phase == MatchPhase.Playing) Publish(MatchPhase.Paused);
        }

        public void ClearBufferedAttacks()
        {
            playerMotion = rivalMotion = default;
            player?.ClearBufferedAttacks();
            rival?.ClearBufferedAttacks();
        }

        public void Resume()
        {
            if (Snapshot.Phase == MatchPhase.Paused) Publish(MatchPhase.Playing);
        }

        public void Tick(InputFrame input) => Tick(input, default);

        // Online hit stop freezes the fighters while the round clock keeps running.
        public void TickHitStop()
        {
            if (AdvanceClock()) Publish(MatchPhase.Playing);
        }

        bool AdvanceClock()
        {
            if (Snapshot.Phase != MatchPhase.Playing) return false;
            frame++;
            if (--remaining > 0) return true;
            EndRound();
            return false;
        }

        int ImpactTick => BookCasting ? BookImpactTick : RiceImpactTick;
        int DurationTicks => BookCasting ? BookDurationTicks : RiceDurationTicks;

        // If rendering fails, settle just the outstanding events, once each.
        public void CompleteFinisher()
        {
            if (FinisherTick == 0 || Snapshot.Phase != MatchPhase.Playing) return;
            if (FinisherTick < ImpactTick) AdvanceFinisher(ImpactTick - FinisherTick);
            AdvanceFinisher(DurationTicks - FinisherTick);
        }

        void AdvanceFinisher(int ticks)
        {
            frame += ticks;
            FinisherTick += ticks;
            if (FinisherTick == ImpactTick)
            {
                var hit = Strike.Get(MoveId.Finisher);
                var first = playerCast ? Resolve(hit, player, rival, FighterId.Player, FighterId.Rival) : null;
                var second = !playerCast ? Resolve(hit, rival, player, FighterId.Rival, FighterId.Player) : null;
                Publish(MatchPhase.Playing);
                Notify(first, second, null, null);
            }
            else if (FinisherTick >= DurationTicks)
            {
                FinisherTick = 0;
                if (player.Hp == 0 || rival.Hp == 0) EndRound();
                else Publish(MatchPhase.Playing);
            }
            else Publish(MatchPhase.Playing);
        }

        public void Tick(InputFrame playerInput, InputFrame rivalInput)
        {
            if (rules != null && rules.LocalSkills && Snapshot.Phase == MatchPhase.Playing &&
                TickFinisher(ref playerInput, ref rivalInput)) return;
            if (!AdvanceClock()) return;
            int levelA = player.Level, levelB = rival.Level;
            double x1 = player.X, x2 = rival.X;
            player.Advance(playerInput, rules);
            rival.Advance(rivalInput, rules);
            player.FollowThrough(rival);
            rival.FollowThrough(player);
            ResolveBodies(x1, x2);
            player.Orient(playerLeft ? 1 : -1, x1);
            rival.Orient(playerLeft ? -1 : 1, x2);

            // Capture both contacts before recoil cancels either attack (including double KO).
            var a = player.Contact(rival);
            var b = rival.Contact(player);
            bool interruptedA = b.HasValue && player.Charging;
            bool interruptedB = a.HasValue && rival.Charging;
            var first = Resolve(a, player, rival, FighterId.Player, FighterId.Rival);
            var second = Resolve(b, rival, player, FighterId.Rival, FighterId.Player);
            if (rules.LocalSkills)
            {
                if (a.HasValue) rivalMotion = default;
                if (b.HasValue) playerMotion = default;
                if (ChargeTick > 0) ResolveCharge(ref first, ref second);
            }
            var progressA = Progress(FighterId.Player, player.Level > levelA, interruptedA);
            var progressB = Progress(FighterId.Rival, rival.Level > levelB, interruptedB);
            if (player.Hp == 0 || rival.Hp == 0)
            {
                EndRound(first, second, progressA, progressB);
                return;
            }
            Publish(MatchPhase.Playing);
            Notify(first, second, progressA, progressB);
        }

        CombatEvent? Progress(FighterId id, bool completed, bool interrupted)
        {
            if (!completed && !interrupted) return null;
            return new CombatEvent(completed ? CombatEventKind.BreakthroughCompleted :
                CombatEventKind.BreakthroughInterrupted, frame, round, id);
        }

        void Notify(CombatEvent? first, CombatEvent? second, CombatEvent? progressA, CombatEvent? progressB)
        {
            if (first.HasValue) EventRaised?.Invoke(first.Value);
            if (second.HasValue) EventRaised?.Invoke(second.Value);
            if (progressA.HasValue) EventRaised?.Invoke(progressA.Value);
            if (progressB.HasValue) EventRaised?.Invoke(progressB.Value);
        }

        CombatEvent? Resolve(Strike? hit, Fighter source, Fighter target, FighterId from, FighterId to)
        {
            if (!hit.HasValue) return null;
            double before = target.Hp;
            var kind = target.Receive(hit.Value, source.X <= target.X ? 1 : -1, source.Strength,
                source.DamagePercent, source.NextHit);
            int units = (int)Math.Round((before - target.Hp) * 100);
            var chain = source.Confirm(hit.Value, kind, units);
            return new CombatEvent(kind, frame, round, from, to, units / 100.0, hit.Value.Id,
                chain.Hits, chain.DamageUnits);
        }

        void EndRound(CombatEvent? first = null, CombatEvent? second = null,
            CombatEvent? progressA = null, CombatEvent? progressB = null)
        {
            if (player.Hp > rival.Hp) playerWins++;
            else if (rival.Hp > player.Hp) rivalWins++;
            bool final = playerWins >= WinsRequired || rivalWins >= WinsRequired;
            Publish(final ? MatchPhase.MatchEnded : MatchPhase.RoundEnded);
            var ended = new CombatEvent(CombatEventKind.RoundEnded, frame, round, Snapshot.RoundWinner);
            var finished = new CombatEvent(CombatEventKind.MatchEnded, frame, round, Snapshot.RoundWinner);
            Notify(first, second, progressA, progressB);
            EventRaised?.Invoke(ended);
            if (final) EventRaised?.Invoke(finished);
        }

        // A fixed camera needs absolute walls, even when both fighters are near the same edge.
        public void SetVisibleHalfWidth(double halfWidth)
        {
            if (rules == null) throw new InvalidOperationException("请先开始对局。");
            if (!double.IsFinite(halfWidth) || halfWidth < rules.MinSeparation / 2)
                throw new ArgumentOutOfRangeException(nameof(halfWidth));
            double wall = Math.Min(halfWidth, rules.ArenaHalfWidth);
            if (wall == arenaHalfWidth) return;
            arenaHalfWidth = wall;
            if (Math.Abs(player.X) <= wall && Math.Abs(rival.X) <= wall) return;
            ResolveBodies(player.X, rival.X);
            Publish(Snapshot.Phase);
        }

        // A narrower viewport may require both positions to move inward together.
        public void SetMaxSeparation(double distance)
        {
            if (rules == null) throw new InvalidOperationException("请先开始对局。");
            if (!(distance >= rules.MinSeparation && double.IsFinite(distance)))
                throw new ArgumentOutOfRangeException(nameof(distance));
            double limit = Math.Min(distance, 2 * rules.ArenaHalfWidth);
            if (limit == maxSeparation) return;
            maxSeparation = limit;
            if (Math.Abs(player.X - rival.X) <= limit) return;
            LimitDistance(player.X, rival.X);
            Publish(Snapshot.Phase);
        }

        void LimitDistance(double oldPlayer, double oldRival)
        {
            double gap = Math.Abs(player.X - rival.X);
            if (gap <= maxSeparation) return;

            // Cancel the excess retreat of each fighter without dragging a stationary opponent.
            double sign = player.X < rival.X ? 1 : -1;
            double a = Math.Max(0, sign * (oldPlayer - player.X));
            double b = Math.Max(0, sign * (rival.X - oldRival));
            double share = a + b > 0 ? a / (a + b) : .5;
            double excess = gap - maxSeparation;
            player.X += sign * excess * share;
            rival.X -= sign * excess * (1 - share);
        }

        void ResolveBodies(double x1, double x2)
        {
            double wall = arenaHalfWidth;
            if (rules.LocalSkills)
            {
                player.CheckWall(wall);
                rival.CheckWall(wall);
            }
            player.X = Math.Clamp(player.X, -wall, wall);
            rival.X = Math.Clamp(rival.X, -wall, wall);
            LimitDistance(x1, x2);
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
            remaining, player.Snapshot(), rival.Snapshot(), playerWins, rivalWins);
    }
}
