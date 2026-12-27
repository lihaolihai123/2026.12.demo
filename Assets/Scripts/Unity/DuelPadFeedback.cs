using Cd.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cd.Duel
{
    // Output only. Use confirmed contacts, never a button press or the start of
    // an attack. The two motors represent weight and a shorter high-frequency tap.
    internal sealed class DuelPadFeedback
    {
        struct Motor
        {
            Gamepad current;
            float low, high, start, duration;
            bool swell;
            Vector2 previous;

            internal void Pulse(float bass, float treble, float seconds, bool rises)
            {
                if (Time.unscaledTime < start + duration && bass + treble < (low + high) * .65f) return;
                low = bass;
                high = treble;
                duration = seconds;
                start = Time.unscaledTime;
                swell = rises;
            }

            internal void Stop()
            {
                if (current != null && current.added && previous != Vector2.zero)
                    current.SetMotorSpeeds(0, 0);
                this = default;
            }

            internal void Update(Gamepad pad, float ring, float strength)
            {
                if (pad != current)
                {
                    if (current != null) Stop();
                    current = pad;
                }
                if (!LocalPads.Available(pad) || strength <= 0)
                {
                    Stop();
                    return;
                }
                float t = duration > 0 ? (Time.unscaledTime - start) / duration : 1;
                float pulse = t >= 1 ? 0 : swell ? .24f + .76f * t : 1 - t * t;
                var next = strength * new Vector2(Mathf.Max(low * pulse, ring), Mathf.Max(high * pulse, ring * .5f));
                if (next == previous) return;
                pad.SetMotorSpeeds(next.x, next.y);
                previous = next;
            }
        }

        readonly Motor[] motors = new Motor[2];

        internal void Contact(in CombatEvent hit)
        {
            bool guarded = hit.Kind is CombatEventKind.Blocked or CombatEventKind.Parried;
            int victim = hit.Target == FighterId.Player ? 0 : 1;
            float weight = guarded ? .24f :
                hit.Move == MoveId.Finisher ? 1f :
                hit.ComboHits >= 4 || hit.Kind == CombatEventKind.GuardBroken ? .9f :
                hit.Move is MoveId.Heavy or MoveId.Roundhouse ? .76f :
                hit.Move is MoveId.Normal or MoveId.AirPunch ? .32f : .52f;
            float duration = guarded ? .065f : hit.Move == MoveId.Finisher ? .36f : .04f + weight * .13f;
            motors[victim].Pulse(weight, weight * .65f, duration, false);
            motors[1 - victim].Pulse(weight * .65f, weight, duration * .86f, false);
        }

        internal void Motion(int seat, in FighterSnapshot before, in FighterSnapshot after)
        {
            if (after.State == FighterStateType.KnockedDown && before.State != after.State)
                motors[seat].Pulse(.85f, .31f, .16f, false);
            if (after.BurstTicks > 0 && before.BurstTicks == 0)
                motors[seat].Pulse(.72f, .5f, .23f, true);
        }

        internal void Update(int clashTick, int networkSeat)
        {
            // The cinematic's actual damage tick comes through Contact. The ring
            // rises to the target tick and stops before the outcome is shown.
            float ring = clashTick > 0 && clashTick <= MatchController.ClashTargetTick
                ? .45f * clashTick / MatchController.ClashTargetTick : 0;
            for (int i = 0; i < 2; i++)
                motors[i].Update(networkSeat < 0 ? LocalPads.Pad(i) : i == networkSeat ? LocalPads.Pad(0) : null,
                    ring, PadLayout.Strength);
        }

        internal void Stop()
        {
            motors[0].Stop();
            motors[1].Stop();
        }
    }
}
