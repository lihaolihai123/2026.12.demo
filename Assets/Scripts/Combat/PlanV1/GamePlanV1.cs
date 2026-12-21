using System;
using System.Collections.Generic;

namespace Cd.Combat.PlanV1
{
    /// <summary>
    /// Design document constants for the first playable ruleset. Kept separate from the
    /// older CloudeDuel prototype values so each runtime can opt in deliberately.
    /// Units are the document's 1600 x 900 arena units and logical frames.
    /// </summary>
    public static class GamePlanV1
    {
        public const int FramesPerSecond = 60;
        public const int RoundFrames = 6000;
        public const int StartingHealth = 1000;
        public const int StartingDefense = 100;
        public const int StartingToken = 50;
        public const int MaxToken = 100;
        public const int PulseTokenCost = 50;
        public const int TokenRewardOnNonPulseContact = 13;
        public const int WinsToTakeMatch = 2;
        public const int DefenseBreakFrames = 30;

        static readonly IReadOnlyDictionary<MoveId, MoveSpec> moves = BuildMoves();

        public static MoveSpec GetMove(MoveId id) => moves.TryGetValue(id, out var move)
            ? move : throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown plan move.");

        public static IReadOnlyCollection<MoveSpec> Moves => (IReadOnlyCollection<MoveSpec>)moves.Values;

        static IReadOnlyDictionary<MoveId, MoveSpec> BuildMoves()
        {
            var result = new Dictionary<MoveId, MoveSpec>();
            void Add(MoveId id, int startup, int active, int recovery, int damage, int guard,
                double near, double far, double low, double high, MoveWeight weight = MoveWeight.Light,
                int armorFrom = 0, int armorTo = 0)
            {
                result.Add(id, new MoveSpec(id, startup, active, recovery, damage, guard,
                    near, far, low, high, weight, armorFrom, armorTo));
            }

            // Normal form: frame triplet is startup / active / recovery.
            Add(MoveId.P01, 5, 4, 9, 31, 5, 65, 188, 212, 264);
            Add(MoveId.P02, 12, 6, 19, 73, 18, 48, 166, 134, 440, MoveWeight.Heavy);
            Add(MoveId.P03, 19, 6, 17, 85, 20, 48, 195, 68, 320, MoveWeight.Heavy, 19, 41);
            Add(MoveId.P04, 7, 5, 13, 41, 8, 65, 214, 212, 264);
            Add(MoveId.P05, 6, 5, 11, 35, 6, 65, 182, 212, 264);
            Add(MoveId.P06, 7, 5, 10, 33, 6, 42, 174, 52, 109);
            Add(MoveId.P07, 6, 6, 12, 39, 8, 65, 186, 58, 140);
            Add(MoveId.K01, 8, 5, 12, 42, 7, 54, 245, 128, 198);
            Add(MoveId.K02, 15, 6, 19, 80, 19, 50, 230, 166, 423, MoveWeight.Heavy);
            Add(MoveId.K03, 18, 7, 21, 89, 20, 50, 222, 44, 261, MoveWeight.Heavy);
            Add(MoveId.K04, 10, 5, 15, 50, 10, 54, 258, 128, 198);
            Add(MoveId.K05, 9, 5, 13, 42, 8, 54, 231, 128, 198);
            Add(MoveId.K06, 10, 5, 15, 46, 9, 52, 229, 25, 87);
            Add(MoveId.K07, 8, 8, 14, 49, 10, 65, 216, -27, 78);
            // Beam/projectile contact lanes. These are resolved by the deterministic tick,
            // while the legacy HUD draws the matching pulse beam for presentation.
            Add(MoveId.R01, 17, 4, 18, 49, 9, 0, 900, 220, 440, MoveWeight.Projectile);
            Add(MoveId.R02, 14, 4, 17, 47, 9, 0, 760, 80, 300, MoveWeight.Projectile);
            Add(MoveId.G01, 5, 3, 8, 19, 4, 36, 168, 67, 100);
            Add(MoveId.G02, 8, 3, 11, 26, 6, 36, 226, 35, 74);
            return result;
        }
    }

    public enum MoveWeight { Light, Heavy, Projectile }

    /// <summary>Document move identifiers are stable across data, replay logs, and events.</summary>
    public enum MoveId
    {
        P01, P02, P03, P04, P05, P06, P07,
        K01, K02, K03, K04, K05, K06, K07,
        R01, R02, G01, G02
    }

    /// <summary>Immutable, data-driven move timing and axis-aligned contact region.</summary>
    public readonly struct MoveSpec
    {
        public readonly MoveId Id;
        public readonly int Startup, Active, Recovery, Damage, GuardDamage;
        public readonly double Near, Far, Low, High;
        public readonly MoveWeight Weight;
        public readonly int ArmorFrom, ArmorTo;
        // Startup is the first active frame index (P01 is active on frames 5 through 8).
        public int TotalFrames => Startup + Active + Recovery - 1;

        public MoveSpec(MoveId id, int startup, int active, int recovery, int damage, int guardDamage,
            double near, double far, double low, double high, MoveWeight weight,
            int armorFrom, int armorTo)
        {
            if (startup <= 0 || active <= 0 || recovery <= 0 || damage < 0 || guardDamage < 0)
                throw new ArgumentOutOfRangeException(nameof(startup), "Move timings must be positive and damage non-negative.");
            Id = id; Startup = startup; Active = active; Recovery = recovery;
            Damage = damage; GuardDamage = guardDamage;
            Near = near; Far = far; Low = low; High = high;
            Weight = weight; ArmorFrom = armorFrom; ArmorTo = armorTo;
        }

        /// <summary>Apply the authored level speed-up to startup and recovery only.</summary>
        public MoveSpec AtLevel(int level)
        {
            int clamped = Math.Max(1, Math.Min(4, level));
            double factor = 1 - .085 * (clamped - 1);
            return new MoveSpec(Id, Math.Max(1, (int)Math.Round(Startup * factor,
                    MidpointRounding.AwayFromZero)), Active,
                Math.Max(1, (int)Math.Round(Recovery * factor, MidpointRounding.AwayFromZero)),
                Damage, GuardDamage, Near, Far, Low, High, Weight, ArmorFrom, ArmorTo);
        }

        public bool HasArmorAt(int actionFrame) => ArmorFrom > 0 &&
            actionFrame >= ArmorFrom && actionFrame <= ArmorTo;
    }
}
