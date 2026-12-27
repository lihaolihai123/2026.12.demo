namespace Cd.Combat
{
    public sealed partial class MatchController
    {
        // Practice grants never apply to a regular match, rematch or online checkpoint.
        public void StartLesson(DuelLessons lesson, double? stageHalfWidth = null)
        {
            StartLocalMatch(lesson.PlayerFish, !lesson.PlayerFish, stageHalfWidth:stageHalfWidth);
            if (lesson.Step == 7) player.KeepPracticeEnergy(lesson.Demonstrating ? 90 : 80);
            if (lesson.Step is >= 8 and <= 12) player.KeepPracticeEnergy(MatchRules.MaxEnergy);
            if (lesson.Step is 11 or 12) rival.KeepPracticeEnergy(MatchRules.MaxEnergy);
            Publish(MatchPhase.Playing);
        }
    }

    public sealed partial class DuelLessons
    {
        static readonly string[] Titles = { "", "移动与跳蹲", "刺拳与正踢", "连续格挡", "三连击",
            "四连击", "升龙追击", "命中回蓝", "爆气强化", "大肥鱼 · 无量白饭", "克劳德 · 恕不续写",
            "挡住终结技", "精准对拼", "实战考核" };
        public string Title => Titles[Step];
        public bool PlayerFish => Step != 10;
        public bool Demonstrating { get; private set; }
        public bool DemoFinished { get; private set; }
        public InputFrame ShownInput { get; private set; }
        public bool Retry { get; private set; }
        public string Cue { get; private set; } = "";
        public int MotionIndex { get; private set; } = -1;
        public bool MotionLesson => Step is 9 or 10 or 12;
        bool wonTiming;

        // Each lesson runs the same combat, contact callbacks and cinematic sampler
        // as free play. Only the source of the inputs changes during a demonstration.
        public void Tick(MatchController match, InputFrame human)
        {
            var before = match.Snapshot;
            var p1 = Demonstrating ? Demonstrate(before, match) : human;
            ShownInput = p1;
            var p2 = Opponent(before);
            if (Step == 12)
            {
                // The fighters face opposite ways and use opposite motions, so the
                // same world directions produce two independent valid commands.
                p2 = match.ClashTick > 0
                    ? new InputFrame { NormalPressed = match.ClashTick == MatchController.ClashTargetTick + 7 }
                    : new InputFrame { Left=p1.Left, Right=p1.Right, Crouch=p1.Crouch,
                        FinisherPressed=p1.FinisherPressed };
                if (match.ClashTick > MatchController.ClashInputEnd)
                    wonTiming = match.ClashWinner == 1;
            }
            bool wasClashing = match.ClashTick > 0;
            bool wasPlaying = match.FinisherTick > 0;
            match.Tick(p1,p2);
            var state = match.Snapshot;
            if (Demonstrating)
            {
                // Once the winner is visible the timing lesson needn't repeat the
                // full movie already shown in the individual character lesson.
                if (Step == 12 && wasClashing && match.ClashTick == 0)
                {
                    match.CompleteFinisher();
                    DemoFinished = true;
                }
                else if (Step is 9 or 10 or 12)
                    DemoFinished = wasPlaying && match.FinisherTick == 0 ||
                        (state.Frame > 170 && match.ClashTick == 0 && match.FinisherTick == 0);
                else DemoFinished = state.Frame >= (Step == 11 ? 144 : LessonDemo.Duration(Step == Last ? 4 : Step));
                return;
            }
            MotionIndex = match.PlayerCommand;
            if (match.FinisherTick != 0 || match.ClashTick != 0) return;
            Observe(state);
            if (!Passed && Step is >= 9 and <= 12 && match.ChargeTick == 0)
                Retry = state.Player.Token < 100 || (Step == 11 && state.Frame >= 126) ||
                    (Step == 12 && state.Rival.Token < 100);
        }

        InputFrame Demonstrate(in MatchSnapshot state, MatchController match)
        {
            int tick = state.Frame;
            if (Step <= 8 || Step == Last)
            {
                var input = LessonDemo.Input(Step == Last ? 4 : Step, tick, state, out string keys);
                Cue = keys;
                return input;
            }
            if (Step == 11)
            {
                bool blocked = match.StoppedBy == FinisherStop.Blocked;
                bool guard = blocked || match.ChargeTick >= 6;
                Cue = blocked ? "格挡成功    约 167 点伤害降到 33 点" :
                    guard ? "按住 H    维持防御" : "留意对手指尖的金光，准备格挡";
                return new InputFrame { Guard = guard };
            }
            if (match.ClashTick > 0)
            {
                Cue = match.ClashTick < MatchController.ClashTargetTick ? "等两圈重合" : "重合时点一次 J";
                return new InputFrame { NormalPressed = match.ClashTick == MatchController.ClashTargetTick };
            }
            if (match.ChargeTick > 0)
            {
                Cue = PlayerFish ? "双掌聚水后自动发动    无需长按" : "指尖起墨后自动发动    无需长按";
                return default;
            }
            const int start = 48, hold = 6;
            int elapsed = tick - start;
            MotionIndex = elapsed < 0 ? -1 : System.Math.Min(FinisherCommand.DirectionCount, elapsed / hold);
            Cue = MotionIndex switch
            {
                -1 => Step == 12 ? "双方同时发动    看准光圈按 J" :
                    PlayerFish ? "面朝右，按 S 再按 D + O" : "面朝右，按 S 再按 A + O",
                0 => "按住 S    下蹲",
                1 => PlayerFish ? "保持 S，按下 D" : "保持 S，按下 A",
                2 => PlayerFish ? "松开 S，保留 D" : "松开 S，保留 A",
                _ => "点按 O 确认    演出中按 Enter 可跳过"
            };
            return FinisherCommand.Perform(elapsed,state.Player.Facing,PlayerFish,hold);
        }
    }
}
