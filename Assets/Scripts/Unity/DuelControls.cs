using System;
using Cd.Combat;
using UnityEngine.InputSystem;

namespace Cd.Duel
{
    internal static class DuelControls
    {
        // Edges survive render frames without ticks and short hit stops.
        public static void Sample(Keyboard k, ref InputFrame a, ref InputFrame b)
        {
            SampleFirst(k,ref a);
            SampleSecond(k,ref b);
            // Both online roles use the first layout. A tap can end in one render.
            a.Guard |= k.hKey.wasPressedThisFrame;
            b.Guard |= k.digit0Key.wasPressedThisFrame || k.numpad0Key.wasPressedThisFrame;
            a.BurstPressed |= k.lKey.wasPressedThisFrame;
            a.FinisherPressed |= k.oKey.wasPressedThisFrame;
            b.BurstPressed |= k.digit6Key.wasPressedThisFrame || k.numpad6Key.wasPressedThisFrame;
            b.FinisherPressed |= k.digit9Key.wasPressedThisFrame || k.numpad9Key.wasPressedThisFrame;
        }

        internal static void SampleFirst(Keyboard k, ref InputFrame a)
        {
            a.Left=k.aKey.isPressed;
            a.Right=k.dKey.isPressed;
            a.Crouch=k.sKey.isPressed;
            a.Guard=k.hKey.isPressed;
            a.BreakthroughHeld=k.eKey.isPressed;
            a.JumpPressed |= k.wKey.wasPressedThisFrame;
            a.NormalPressed |= k.jKey.wasPressedThisFrame;
            a.KickPressed |= k.kKey.wasPressedThisFrame;
            a.HeavyPressed |= k.uKey.wasPressedThisFrame;
            a.RoundhousePressed |= k.iKey.wasPressedThisFrame;
            a.UltimatePressed |= k.spaceKey.wasPressedThisFrame;
        }

        static void SampleSecond(Keyboard k, ref InputFrame b)
        {
            b.Left=k.leftArrowKey.isPressed;
            b.Right=k.rightArrowKey.isPressed;
            b.Crouch=k.downArrowKey.isPressed;
            b.Guard=k.digit0Key.isPressed || k.numpad0Key.isPressed;
            b.BreakthroughHeld=k.enterKey.isPressed || k.numpadEnterKey.isPressed;
            b.JumpPressed |= k.upArrowKey.wasPressedThisFrame;
            b.NormalPressed |= k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame;
            b.KickPressed |= k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame;
            b.HeavyPressed |= k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame;
            b.RoundhousePressed |= k.digit5Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame;
            b.UltimatePressed |= k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame;
        }

        public static InputFrame Spar(MatchSnapshot s, bool fish, int clashTick, int motionProgress)
        {
            var me=s.Rival;
            if (clashTick > 0)
            {
                int offset = ((s.Frame - clashTick) % 17) - 8;
                return new InputFrame { NormalPressed = clashTick == MatchController.ClashTargetTick + offset };
            }
            double dx=s.Player.X-me.X;
            // Save for either fighter's finisher in round one, then mix in bursts.
            if (me.Token >= MatchRules.MaxEnergy)
            {
                // Cloude moves backward while rolling. Finish a motion already in
                // progress even if it takes us across the approach threshold.
                if (motionProgress == 0 && Math.Abs(dx) > 1.60)
                    return new InputFrame { Left=dx<0, Right=dx>0 };
                return FinisherCommand.Perform(s.Frame % 36, me.Facing, fish);
            }
            if (me.CancelFrames == 7)
            {
                if (me.ComboHits >= 2 || me.Move == MoveId.Heavy)
                    return me.Token >= MatchRules.LocalDuel.PulseCost && s.RoundNumber > 1
                        ? new InputFrame { UltimatePressed = true }
                        : new InputFrame { RoundhousePressed = true };
                return me.Move == MoveId.Normal ? new InputFrame { KickPressed = true }
                    : new InputFrame { HeavyPressed = true };
            }
            int cycle=s.Frame%210;
            if (me.Token >= MatchRules.BurstCost && me.BurstCooldownTicks == 0 && s.RoundNumber > 1 && me.State != FighterStateType.Attack)
                return new InputFrame { BurstPressed = true };
            if (cycle<25) return default;
            if (cycle>157) return new InputFrame {Guard=true};
            if (Math.Abs(dx)>1.08)
                return new InputFrame {Left=dx<0, Right=dx>0};
            if (s.Frame%18!=0) return default;
            return (s.Frame/18%5) switch
            {
                0 when me.Token>=MatchRules.LocalDuel.PulseCost && me.Token < 40 => new InputFrame {UltimatePressed=true},
                1 => new InputFrame {NormalPressed=true},
                2 => new InputFrame {HeavyPressed=true},
                3 => new InputFrame {RoundhousePressed=true},
                _ => new InputFrame {KickPressed=true}
            };
        }
    }
}
