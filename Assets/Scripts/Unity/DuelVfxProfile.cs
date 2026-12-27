using Cd.Combat;
using UnityEngine;

namespace Cd.Duel
{
    // Timing is measured in presentation frames at 60 Hz. No rule or damage
    // data is read back from this profile. Color is authored in HUD sRGB.
    internal static class DuelVfxProfile
    {
        const string ReducedKey = "Duel.ReduceEffects";
        static bool? reduced;
        internal static bool Reduced
        {
            get
            {
                if (!reduced.HasValue) reduced = PlayerPrefs.GetInt(ReducedKey, 0) != 0;
                return reduced.Value;
            }
            set
            {
                reduced = value;
                PlayerPrefs.SetInt(ReducedKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        internal static readonly Color32 Gold = new(255, 214, 97, 255);
        internal static readonly Color32 Ember = new(255, 111, 51, 255);
        internal static readonly Color32 Rose = new(255, 124, 107, 255);
        internal static readonly Color32 Foam = new(218, 254, 255, 255);
        internal static readonly Color32 Cyan = new(113, 232, 255, 255);
        internal static readonly Color32 Blue = new(43, 145, 229, 255);
        internal static readonly Color32 Pearl = new(255, 250, 221, 255);
        internal static readonly Color32 Ink = new(7, 18, 37, 255);
        internal static readonly Color32 Dust = new(221, 191, 161, 255);

        internal const int Contacts = 16, Landings = 4;
        internal const int PulseStart = 12, PulseEnd = 34;

        internal enum Cue : byte
        {
            Light, Drive, Heavy, Block, Parry, Break, Clash, Land, Fall, Slide, Burst, Rise, Interrupt, Scatter
        }

        internal static Cue Result(in CombatEvent e) => e.Kind switch
        {
            CombatEventKind.Parried => Cue.Parry,
            CombatEventKind.Blocked => Cue.Block,
            CombatEventKind.GuardBroken => Cue.Break,
            _ when e.ComboHits >= 4 => Cue.Heavy,
            _ => e.Move switch
            {
                MoveId.Normal or MoveId.ShinTap => Cue.Light,
                MoveId.Heavy or MoveId.Roundhouse or MoveId.AirKick or MoveId.Hammer or
                    MoveId.Ultimate or MoveId.Finisher => Cue.Heavy,
                _ => Cue.Drive
            }
        };

        internal static float Frames(Cue cue) => cue switch
        {
            Cue.Light or Cue.Land => 8,
            Cue.Drive or Cue.Block => 11,
            Cue.Parry or Cue.Slide or Cue.Interrupt or Cue.Scatter => 12,
            Cue.Heavy => 15,
            Cue.Clash or Cue.Fall => 16,
            Cue.Break or Cue.Burst => 18,
            _ => 23
        };

        internal static float Tilt(MoveId move) => move switch
        {
            MoveId.Heavy => 58,
            MoveId.Hammer => -60,
            MoveId.AirPunch or MoveId.AirKick => -28,
            MoveId.Sweep or MoveId.BodyRush or MoveId.Ultimate => 0,
            MoveId.Roundhouse => 18,
            MoveId.Kick => 23,
            _ => 8
        };
    }
}
