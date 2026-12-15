using System;

namespace Cd.Combat
{
    public sealed class MatchController : IMatchController
    {
        private MatchRules _rules;
        private Fighter _player, _rival;
        private int _frame, _roundNumber, _remainingFrames;

        public MatchSnapshot Snapshot { get; private set; }
        public event Action<CombatEvent> EventRaised;

        public void StartMatch(MatchRules rules = null)
        {
            _rules = rules ?? MatchRules.Default;
            _frame = 0;
            _roundNumber = 0;
            BeginRound();
        }

        public void StartRound()
        {
            if (Snapshot.Phase != MatchPhase.RoundEnded)
                throw new InvalidOperationException("请先开始对局，且仅在小局结束后开启下一小局。");
            BeginRound();
        }

        private void BeginRound()
        {
            _roundNumber++;
            _remainingFrames = _rules.RoundFrames;
            _player = new Fighter(_rules, _rules.PlayerStartX, 1);
            _rival = new Fighter(_rules, _rules.RivalStartX, -1);
            PublishSnapshot(MatchPhase.Playing);
            EventRaised?.Invoke(new CombatEvent(CombatEventKind.RoundStarted, _frame, _roundNumber));
        }

        public void Pause()
        {
            if (Snapshot.Phase == MatchPhase.Playing)
                PublishSnapshot(MatchPhase.Paused);
        }

        public void Resume()
        {
            if (Snapshot.Phase == MatchPhase.Paused)
                PublishSnapshot(MatchPhase.Playing);
        }

        // 陪练 AI 接入前，默认对手保持原位。
        public void Tick(InputFrame input) => Tick(input, default);

        /// <summary>双输入入口供测试与陪练调试使用，左右均为世界方向。</summary>
        public void Tick(InputFrame playerInput, InputFrame rivalInput)
        {
            if (Snapshot.Phase != MatchPhase.Playing)
                return;

            _frame++;
            _remainingFrames--;
            if (_remainingFrames == 0)
            {
                PublishSnapshot(MatchPhase.RoundEnded);
                EventRaised?.Invoke(new CombatEvent(CombatEventKind.RoundEnded, _frame, _roundNumber));
                return;
            }

            MoveFighters(playerInput.Horizontal, rivalInput.Horizontal);
            PublishSnapshot(MatchPhase.Playing);
        }

        private void MoveFighters(int playerDirection, int rivalDirection)
        {
            double step = _rules.MoveSpeed * MatchRules.StepSeconds;
            double wall = _rules.ArenaHalfWidth;
            double gap = _rules.MinSeparation;
            double playerX = Math.Max(-wall, _player.X + playerDirection * step);
            double rivalX = Math.Min(wall, _rival.X + rivalDirection * step);

            // 从同一帧的起点计算双方意图，避免先更新的一方占用全部剩余空间。
            if (rivalX - playerX < gap)
            {
                if (playerDirection > 0 && rivalDirection < 0)
                {
                    playerX = (_player.X + _rival.X - gap) * 0.5;
                    rivalX = playerX + gap;
                }
                else if (playerDirection > 0)
                    playerX = rivalX - gap;
                else
                    rivalX = playerX + gap;
            }

            _player.ApplyPosition(playerX);
            _rival.ApplyPosition(rivalX);
        }

        private void PublishSnapshot(MatchPhase phase)
        {
            Snapshot = new MatchSnapshot(phase, _frame, _roundNumber, _remainingFrames,
                _player.Snapshot(), _rival.Snapshot());
        }
    }
}
