namespace Cd.Combat
{
    /// <summary>一个逻辑帧的输入。Left/Right 是世界方向，不随角色朝向翻转。</summary>
    public struct InputFrame
    {
        public bool Left, Right, Crouch, Guard, Charge, BreakthroughHeld;
        public bool HeavyPressed, KickPressed, RoundhousePressed;
        public bool JumpPressed, NormalPressed, BurstPressed, FinisherPressed;
        public bool ClearAttackBuffer;
        public bool SkillCPressed, SkillDPressed, UltimatePressed, BreakthroughPressed;

        public int Horizontal => Left == Right ? 0 : (Right ? 1 : -1);

        /// <summary>同一渲染帧需要补算多步时，从第二步开始只传持续输入。</summary>
        public InputFrame HeldOnly() => new InputFrame
        {
            Left = Left,
            Right = Right,
            Crouch = Crouch,
            Guard = Guard,
            Charge = Charge,
            BreakthroughHeld = BreakthroughHeld
        };
    }
}
