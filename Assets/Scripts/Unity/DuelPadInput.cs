using Cd.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cd.Duel
{
    // One sampler per seat. Only the resulting world-space InputFrame is sent
    // to LocalDuelInput; all facing, cancel, guard and motion rules remain there.
    internal struct DuelPadInput
    {
        Vector2Int previous;
        bool burstLatched;
        float breakthroughAt;

        internal static bool Active(Gamepad pad)
        {
            if (!LocalPads.Available(pad)) return false;
            float deadzone = PadLayout.Deadzone;
            return pad.leftStick.ReadUnprocessedValue().sqrMagnitude > deadzone * deadzone ||
                pad.dpad.ReadValue() != Vector2.zero || pad.rightStick.left.wasPressedThisFrame ||
                pad.rightStick.right.wasPressedThisFrame || pad.leftStickButton.wasPressedThisFrame ||
                pad.rightStickButton.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame ||
                pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame ||
                pad.buttonNorth.wasPressedThisFrame || pad.leftTrigger.wasPressedThisFrame ||
                pad.rightTrigger.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame ||
                pad.rightShoulder.wasPressedThisFrame;
        }

        Vector2Int Direction(Gamepad pad)
        {
            var d = pad.dpad;
            int x = (d.right.isPressed || d.right.wasPressedThisFrame ? 1 : 0)
                - (d.left.isPressed || d.left.wasPressedThisFrame ? 1 : 0);
            int y = (d.up.isPressed || d.up.wasPressedThisFrame ? 1 : 0)
                - (d.down.isPressed || d.down.wasPressedThisFrame ? 1 : 0);
            if (x != 0 || y != 0) return new Vector2Int(x, y);

            // Read raw normalized axes so Unity's stick dead zone is not applied twice.
            var v = pad.leftStick.ReadUnprocessedValue();
            float radius = PadLayout.Deadzone * (previous == Vector2Int.zero ? 1f : .78f);
            if (v.sqrMagnitude <= radius * radius) return default;
            // Eight sectors around 22.5 degrees. A small hysteresis avoids flicker
            // at diagonal boundaries, particularly when rolling down to back.
            float ax = Mathf.Abs(v.x), ay = Mathf.Abs(v.y);
            if (ax >= ay * (previous.x != 0 ? .36f : .45f)) x = v.x > 0 ? 1 : -1;
            if (ay >= ax * (previous.y != 0 ? .36f : .45f)) y = v.y > 0 ? 1 : -1;
            return new Vector2Int(x, y);
        }

        internal InputFrame Sample(Gamepad pad)
        {
            var direction = Direction(pad);
            var guard = PadLayout.Button(pad, PadAction.Guard);
            var charge = PadLayout.Button(pad, PadAction.Breakthrough);
            var confirm = PadLayout.Button(pad, PadAction.Finish);
            bool down = charge.isPressed || charge.wasPressedThisFrame;
            bool trigger = confirm.isPressed || confirm.wasPressedThisFrame;
            if (!down && !trigger) burstLatched = false;
            if (charge.wasPressedThisFrame) breakthroughAt = Time.unscaledTime + .067f;
            // Two triggers cross the press threshold on slightly different frames.
            // Only delay the sustained charge. The final motion edge is time-critical.
            bool burst = !burstLatched && down && trigger &&
                (charge.wasPressedThisFrame || confirm.wasPressedThisFrame);
            burstLatched |= burst;
            var input = new InputFrame
            {
                Left = direction.x < 0, Right = direction.x > 0,
                Crouch = direction.y < 0, JumpPressed = direction.y > 0 && previous.y <= 0,
                NormalPressed = PadLayout.Button(pad, PadAction.Punch).wasPressedThisFrame,
                KickPressed = PadLayout.Button(pad, PadAction.Kick).wasPressedThisFrame,
                HeavyPressed = PadLayout.Button(pad, PadAction.Heavy).wasPressedThisFrame,
                RoundhousePressed = PadLayout.Button(pad, PadAction.Roundhouse).wasPressedThisFrame,
                Guard = guard.isPressed || guard.wasPressedThisFrame,
                UltimatePressed = PadLayout.Button(pad, PadAction.Pulse).wasPressedThisFrame,
                BreakthroughHeld = !burstLatched && charge.isPressed && Time.unscaledTime >= breakthroughAt,
                FinisherPressed = !burstLatched && confirm.wasPressedThisFrame,
                BurstPressed = burst
            };
            previous = direction;
            return input;
        }
    }
}
