using System.Collections.Generic;
using Cd.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

namespace Cd.Duel
{
    // Online, seat 0 is this computer's controller for either fighter.
    // Do not use Gamepad.current: either pad can become current on drift.
    internal static class LocalPads
    {
        static readonly Gamepad[] seats = new Gamepad[2];
        static readonly InputFrame[] shown = new InputFrame[2];
        static readonly int[] shownAt = { -1, -1 };
        static readonly string[] firstKeys = { "J", "K", "U", "I", "H", "空格", "E", "O" };
        static readonly string[] secondKeys = { "1", "2", "4", "5", "0", "3", "Enter", "9" };
        static bool solo;
        internal static int Revision { get; private set; }
        internal static void Invalidate() => Revision++;
        internal static Gamepad Last { get; set; }
        internal static Gamepad Pad(int seat) => seats[seat];
        internal static bool Missing(int seat) => seats[seat] != null && !Available(seats[seat]);
        internal static bool Available(Gamepad pad) => pad != null && pad.added && pad.enabled;
        internal static bool KeyboardTwo(int seat) => !solo && seat == 1 && seats[0] == null && seats[1] == null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            navigation.Clear();
            Last = null;
            Assign(null, null, false);
        }

        internal static void Assign(Gamepad first, Gamepad second, bool cpu)
        {
            solo = cpu;
            seats[0] = first;
            seats[1] = cpu || second == first ? null : second;
            ClearDisplay();
            Invalidate();
        }

        internal static void Standalone(bool cpu)
        {
            var all = Gamepad.all;
            Assign(all.Count > 0 ? all[0] : null, all.Count > 1 ? all[1] : null, cpu);
        }

        internal static string Name(Gamepad pad)
        {
            if (pad == null) return "键盘";
            string family = pad is DualShockGamepad ? "PS 手柄" : "手柄";
            for (int i = 0; i < Gamepad.all.Count; i++)
                if (Gamepad.all[i] == pad) return family + " " + (i + 1);
            return family + "（已断开）";
        }

        internal static string Key(int seat, PadAction action) => seats[seat] != null
            ? PadLayout.Key(seats[seat], action)
            : (KeyboardTwo(seat) ? secondKeys : firstKeys)[(int)action];

        internal static string Label(Gamepad pad, string xbox) => pad is DualShockGamepad ? xbox switch
        {
            "A" => "×", "B" => "○", "X" => "□", "Y" => "△",
            "LB" => "L1", "RB" => "R1", "LT" => "L2", "RT" => "R2",
            "Menu" => "Options", "View" => pad.layout.Contains("DualSense") ? "Create" : "Share", _ => xbox
        } : xbox;

        internal static InputFrame Display(int seat) => shown[seat];
        internal static void ClearDisplay()
        {
            shown[0] = shown[1] = default;
            shownAt[0] = shownAt[1] = -1;
        }

        // A slow rendered frame can contain several 60 Hz combat ticks. Preserve
        // each press for the tutorial overlay without re-injecting it into play.
        internal static void ShowInput(int seat, InputFrame keys)
        {
            if (shownAt[seat] == Time.frameCount)
            {
                var earlier = shown[seat];
                keys.NormalPressed |= earlier.NormalPressed;
                keys.KickPressed |= earlier.KickPressed;
                keys.HeavyPressed |= earlier.HeavyPressed;
                keys.RoundhousePressed |= earlier.RoundhousePressed;
                keys.UltimatePressed |= earlier.UltimatePressed;
                keys.FinisherPressed |= earlier.FinisherPressed;
                keys.BurstPressed |= earlier.BurstPressed;
                keys.JumpPressed |= earlier.JumpPressed;
                keys.Guard |= earlier.Guard;
            }
            shownAt[seat] = Time.frameCount;
            shown[seat] = keys;
        }

        struct MenuState
        {
            internal Vector2Int direction, edge;
            internal int frame;
            internal float next;
        }
        static readonly Dictionary<int, MenuState> navigation = new();

        internal static Vector2Int MenuDirection(Gamepad pad)
        {
            if (!Available(pad)) return default;
            if (navigation.TryGetValue(pad.deviceId, out var state) && state.frame == Time.frameCount)
                return state.edge;
            var v = pad.dpad.ReadValue();
            if (v == Vector2.zero) v = pad.leftStick.ReadUnprocessedValue();
            float threshold = state.direction == Vector2Int.zero ? .57f : .43f;
            var direction = Vector2Int.zero;
            if (Mathf.Abs(v.x) > Mathf.Abs(v.y) && Mathf.Abs(v.x) >= threshold)
                direction.x = v.x > 0 ? 1 : -1;
            else if (Mathf.Abs(v.y) >= threshold)
                direction.y = v.y > 0 ? 1 : -1;
            bool changed = direction != state.direction;
            state.edge = changed || Time.unscaledTime >= state.next ? direction : default;
            if (state.edge != Vector2Int.zero) state.next = Time.unscaledTime + (changed ? .38f : .125f);
            state.direction = direction;
            state.frame = Time.frameCount;
            navigation[pad.deviceId] = state;
            return state.edge;
        }
    }
}
