using System;

namespace Cd.Combat
{
    /// <summary>Unity 驱动层与模拟数据源共用的入口。每次 Tick 只推进一个逻辑帧。</summary>
    public interface IMatchController
    {
        MatchSnapshot Snapshot { get; }
        event Action<CombatEvent> EventRaised;

        void StartMatch(MatchRules rules = null);
        void StartRound();
        void Tick(InputFrame input);
        void Pause();
        void Resume();
    }
}
