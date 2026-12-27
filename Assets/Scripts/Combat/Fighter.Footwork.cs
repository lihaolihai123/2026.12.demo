using static Cd.Combat.FighterStateType;

namespace Cd.Combat
{
    internal sealed partial class Fighter
    {
        // The checkpoint retains edge history so prediction can distinguish walking from a dash attack.
        const int ForwardChordTicks = 4;
        const int DashCancelTick = 8;
        const int JumpQueueTicks = 5;
        int rawDirections, walkDirection, directionTicks, takeoffDirection;
        int queuedJump, queuedJumpDirection;
        MoveId dashAttack;
        bool stepIn;

        // A quick reversal can leave both keys depressed for a few ticks.
        // Prefer the newly pressed one until it is released. A simultaneous pair is neutral.
        void TrackFootwork(ref InputFrame input)
        {
            int pressed = (input.Left ? 1 : 0) | (input.Right ? 2 : 0);
            int d = pressed == 3 ? rawDirections switch
            {
                1 => 1, 2 => -1, 3 => walkDirection, _ => 0
            } : input.Horizontal;
            if (pressed == 3)
            {
                input.Left = d < 0;
                input.Right = d > 0;
            }
            rawDirections = pressed;
            directionTicks = d == 0 ? 0 : d != walkDirection ? 1 :
                System.Math.Min(ForwardChordTicks + 1, directionTicks + 1);
            walkDirection = d;
            if (input.ClearAttackBuffer || input.Guard)
            {
                queuedJump = 0;
                dashAttack = MoveId.None;
                return;
            }

            bool lockedDash = state is Dash or Backstep && frame < DashCancelTick;
            int remaining = ActiveEnd + recoveryTicks - frame;
            bool ending = flight == 0 && state == Attack && remaining >= 0 &&
                remaining < JumpQueueTicks && frame > ActiveEnd;
            if (input.JumpPressed && (lockedDash || ending))
            {
                ClearPending();
                queuedJump = lockedDash ? DashCancelTick - frame + 1 : remaining + 2;
                queuedJumpDirection = d;
                dashAttack = MoveId.None;
            }
            if (queuedJump > 0 && --queuedJump == 0)
            {
                input.JumpPressed = true;
                input.Left = queuedJumpDirection < 0;
                input.Right = queuedJumpDirection > 0;
            }
        }

        MoveId GroundOpener(InputFrame input, MoveId move)
        {
            if (input.Crouch && move == MoveId.Normal) return fish ? MoveId.Hammer : MoveId.Elbow;
            if (input.Crouch && move == MoveId.Kick) return fish ? MoveId.ShinTap : MoveId.Sweep;
            if (input.Horizontal == facing && move == MoveId.Normal &&
                (!ruleset.LocalSkills || directionTicks <= ForwardChordTicks))
                return fish ? MoveId.BodyRush : MoveId.Lunge;
            return move;
        }

        void ClearFootwork()
        {
            rawDirections = walkDirection = directionTicks = queuedJump = 0;
            dashAttack = MoveId.None;
        }
    }
}
