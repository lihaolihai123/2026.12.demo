using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace Cd.Duel
{
    internal enum PadAction { Punch, Kick, Heavy, Roundhouse, Guard, Pulse, Breakthrough, Finish }

    // Both local seats share a layout. The saved values are physical positions,
    // independent of the current controller's brand, device ID and translated labels.
    internal static class PadLayout
    {
        const string Prefix = "Duel.Pad.";
        const string Defaults = "01234567";
        const int DefaultStrength = 70, DefaultDeadzone = 20;
        static readonly GamepadButton[] Positions = {
            GamepadButton.West, GamepadButton.South, GamepadButton.North, GamepadButton.East,
            GamepadButton.LeftShoulder, GamepadButton.RightShoulder, GamepadButton.LeftTrigger, GamepadButton.RightTrigger
        };
        static readonly string[] Names = { "X", "A", "Y", "B", "LB", "RB", "LT", "RT" };
        static readonly char[] mapping = LoadMapping();
        internal static bool Vibration { get; private set; } = PlayerPrefs.GetInt(Prefix + "Vibration", 1) != 0;
        internal static int StrengthPercent { get; private set; } =
            Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Strength", DefaultStrength), 10, 100) / 10 * 10;
        internal static int DeadzonePercent { get; private set; } =
            Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Deadzone", DefaultDeadzone), 5, 45) / 5 * 5;
        internal static float Strength => Vibration ? StrengthPercent / 100f : 0;
        internal static float Deadzone => DeadzonePercent / 100f;

        static char[] LoadMapping()
        {
            string value = PlayerPrefs.GetString(Prefix + "Layout", Defaults);
            if (value.Length != Defaults.Length) return Defaults.ToCharArray();
            foreach (char key in Defaults)
                if (value.IndexOf(key) < 0) return Defaults.ToCharArray();
            return value.ToCharArray();
        }

        internal static int Position(PadAction action) => mapping[(int)action] - '0';
        internal static int Owner(int position) => Array.IndexOf(mapping, (char)('0' + position));
        internal static ButtonControl Physical(Gamepad pad, int position) => pad[Positions[position]];
        internal static string Label(Gamepad pad, int position) =>
            pad == null ? Names[position] : LocalPads.Label(pad, Names[position]);
        internal static ButtonControl Button(Gamepad pad, PadAction action) => Physical(pad, Position(action));
        internal static string Key(Gamepad pad, PadAction action) => Label(pad, Position(action));

        // Preserve one distinct control per action, including both halves of Burst.
        internal static void Bind(PadAction action, int position)
        {
            int row = (int)action;
            int previous = Owner(position);
            if (previous == row || previous < 0) return;
            mapping[previous] = mapping[row];
            mapping[row] = (char)('0' + position);
            Save();
        }

        internal static void ToggleVibration()
        {
            Vibration = !Vibration;
            Save();
        }

        internal static void AdjustStrength(int step)
        {
            // A confirmation cycles to the next value. Direction presses stop at the limits.
            int next = step == 0 ? StrengthPercent % 100 + 10 : Mathf.Clamp(StrengthPercent + 10 * step, 10, 100);
            if (next == StrengthPercent && Vibration) return;
            StrengthPercent = next;
            Vibration = true;
            Save();
        }

        internal static void AdjustDeadzone(int step)
        {
            int next = step == 0 ? DeadzonePercent % 45 + 5 : Mathf.Clamp(DeadzonePercent + 5 * step, 5, 45);
            if (next == DeadzonePercent) return;
            DeadzonePercent = next;
            Save();
        }

        internal static void RestoreDefaults()
        {
            Defaults.CopyTo(0, mapping, 0, Defaults.Length);
            Vibration = true;
            StrengthPercent = DefaultStrength;
            DeadzonePercent = DefaultDeadzone;
            Save();
        }

        static void Save()
        {
            PlayerPrefs.SetString(Prefix + "Layout", new string(mapping));
            PlayerPrefs.SetInt(Prefix + "Vibration", Vibration ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "Strength", StrengthPercent);
            PlayerPrefs.SetInt(Prefix + "Deadzone", DeadzonePercent);
            PlayerPrefs.Save();
            LocalPads.Invalidate();
        }
    }
}
