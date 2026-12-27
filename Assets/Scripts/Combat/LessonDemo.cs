namespace Cd.Combat
{
    // P1 only. The normal opponent, movement, hit detection and meter rules run throughout.
    public static class LessonDemo
    {
        readonly struct Cue
        {
            public readonly int Tick;
            public readonly string Keys;
            public readonly InputFrame Command;

            public Cue(int tick, string keys, InputFrame command = default)
            {
                Tick = tick;
                Keys = keys;
                Command = command;
            }
        }

        static readonly InputFrame Jab = new() { NormalPressed = true };
        static readonly InputFrame Kick = new() { KickPressed = true };
        static readonly InputFrame Spin = new() { RoundhousePressed = true };
        static readonly InputFrame Guard = new() { Guard = true };

        // 60 Hz simulation ticks, paused during hit stop. Let the partner approach before
        // the opener. Each new button lands inside the preceding hit's cancel window.
        static readonly (int duration, Cue[] cues)[] Steps =
        {
            default, // DuelLessons starts at 1.
            (204, new Cue[]
            {
                new(0, "准备    A → D → W → S"),
                new(22, "按住 A 左移", new InputFrame { Left = true }),
                new(49, "换按 D 右移", new InputFrame { Right = true }),
                new(74, "松开 D，准备原地跳"),
                new(96, "轻按 W 跳跃", new InputFrame { JumpPressed = true }),
                new(148, "落地后准备下蹲"),
                new(167, "按住 S 下蹲", new InputFrame { Crouch = true })
            }),
            (132, new Cue[]
            {
                new(0, "准备    走近后分别出拳、出脚"),
                new(12, "按住 D 靠近对手", new InputFrame { Right = true }),
                new(23, "松开 D，准备刺拳"),
                new(44, "轻按 J 刺拳", Jab),
                new(68, "等收拳后再出脚"),
                new(86, "轻按 K 正踢", Kick)
            }),
            (230, new Cue[]
            {
                new(0, "准备    按住 H 连挡三拳"),
                // The partner jabs at frames 60, 130 and 200. Hold well before impact.
                new(32, "按住 H 格挡第一拳", Guard),
                new(85, "继续按住 H 挡第二拳", Guard),
                new(155, "保持 H 挡第三拳", Guard),
                new(220, "松开 H")
            }),
            (124, new Cue[]
            {
                new(0, "准备    J → K → I"),
                new(44, "[J] → K → I    刺拳", Jab),
                new(57, "J → [K] → I    接正踢", Kick),
                new(70, "J → K → [I]    回旋踢收尾", Spin)
            }),
            (138, new Cue[]
            {
                new(0, "准备    两次 J 之间要松手"),
                new(44, "[J] → J → K → I    点按后松开", Jab),
                new(57, "J → [J] → K → I    再按一次", Jab),
                new(70, "J → J → [K] → I    正踢", Kick),
                new(83, "J → J → K → [I]    回旋踢收尾", Spin)
            }),
            (120, new Cue[]
            {
                new(0, "准备    U 挑空后接 I"),
                new(44, "[U] → I    升龙挑空", new InputFrame { HeavyPressed = true }),
                new(61, "U → [I]    对手浮空时接回旋踢", Spin)
            }),
            (104, new Cue[]
            {
                new(0, "准备    看蓝条，刺拳命中回 5 蓝"),
                new(38, "轻按 J 命中回蓝", Jab),
                new(70, "再按 J 补满蓝条", Jab)
            }),
            (128, new Cue[]
            {
                new(0, "准备    L 爆气后接 J → K"),
                new(36, "轻按 L 爆气，消耗 50 蓝", new InputFrame { BurstPressed = true }),
                new(70, "[J] → K    强化刺拳", Jab),
                new(82, "J → [K]    强化正踢", Kick),
                new(100, "爆气期间，命中回蓝更多")
            })
        };

        public static int Duration(int step) => step > 0 && step < Steps.Length ? Steps[step].duration : 0;

        public static InputFrame Input(int step, int tick, in MatchSnapshot state, out string keys)
        {
            keys = string.Empty;
            if (tick < 0 || tick >= Duration(step)) return default;
            var cues = Steps[step].cues;
            for (int i = cues.Length - 1; i >= 0; i--)
            {
                var cue = cues[i];
                if (tick < cue.Tick) continue;
                keys = cue.Keys;
                if (step == 7 && state.Player.Token >= MatchRules.MaxEnergy)
                    keys = "蓝条已满    100 / 100";
                // Keep the cue visible, but generate a press edge only once.
                return tick == cue.Tick ? cue.Command : cue.Command.HeldOnly();
            }
            return default;
        }
    }
}
