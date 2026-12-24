using System;

namespace Cd.Combat
{
    // Attack windows use one-based combat frames and world-space distances.
    public readonly struct Strike
    {
        public readonly MoveId Id;
        public readonly int Frames, First, Last, Damage, Stun;
        public readonly double Reach, Height, Push;

        // Local balance trial. Keep the released damage table for online rollback.
        public int DamageFor(MatchRules rules) => !rules.LocalSkills ? Damage : Id switch
        {
            MoveId.Normal => 10,
            MoveId.Kick => 14,
            MoveId.Heavy => 17,
            MoveId.Roundhouse => 22,
            MoveId.Ultimate => 24,
            _ => Damage
        };

        // Only confirmed follow-ups use a shortened wind-up. Recovery remains unchanged.
        public int LinkStartup => Id switch
        {
            MoveId.Normal => 6,
            MoveId.Kick or MoveId.Heavy => 8,
            MoveId.Roundhouse => 10,
            MoveId.Ultimate => 9,
            _ => First
        };

        // Freeze only the local battle clock. Inputs and the HUD keep updating.
        public int LocalHitStop(CombatEventKind kind, int hits)
        {
            if (kind == CombatEventKind.Blocked) return 2;
            if (kind == CombatEventKind.Parried || kind == CombatEventKind.GuardBroken) return 5;
            if (hits >= 4) return 6;
            return Id switch
            {
                MoveId.Normal or MoveId.ShinTap => 2,
                MoveId.Heavy or MoveId.Hammer or MoveId.Sweep => 5,
                MoveId.AirKick or MoveId.Roundhouse or MoveId.Ultimate => 6,
                MoveId.BodyRush or MoveId.Lunge or MoveId.Elbow => 4,
                _ => 3
            };
        }

        // Online prediction and authority must use identical timings.
        public int HitStopTicks(CombatEventKind kind) =>
            kind == CombatEventKind.Parried ? 5 : HitStopTicks(kind == CombatEventKind.Blocked);

        public int HitStopTicks(bool blocked) => blocked ? 1 : Id switch
        {
            MoveId.Normal or MoveId.ShinTap => 1,
            MoveId.BodyRush or MoveId.Lunge or MoveId.Hammer or MoveId.Elbow or MoveId.Sweep
                or MoveId.AirPunch or MoveId.AirKick => 2,
            MoveId.Kick or MoveId.Heavy => 2,
            MoveId.Roundhouse or MoveId.Ultimate => 3,
            MoveId.Finisher => 10,
            _ => 0
        };

        Strike(MoveId id, int frames, int first, int last, int damage, int stun,
            double reach, double height, double push)
        {
            Id = id; Frames = frames; First = first; Last = last;
            Damage = damage; Stun = stun; Reach = reach; Height = height; Push = push;
        }

        public static Strike Get(MoveId id) => id switch
        {
            MoveId.Normal => new Strike(id, 29, 11, 14, 17, 14, .77, 1.30, .12),
            MoveId.Heavy => new Strike(id, 49, 17, 21, 30, 23, .93, 1.29, .36),
            MoveId.Kick => new Strike(id, 43, 19, 24, 24, 20, .99, .92, .24),
            MoveId.Roundhouse => new Strike(id, 65, 28, 34, 39, 30, 1.25, 1.12, .48),
            MoveId.Ultimate => new Strike(id, 49, 18, 24, 46, 32, 2.04, 1.13, .68),
            // Local directionals. Aerial heights are relative to the fighter's feet.
            MoveId.BodyRush => new Strike(id, 35, 14, 18, 15, 19, .91, .94, .39),
            MoveId.Lunge => new Strike(id, 38, 14, 17, 15, 18, 1.04, 1.18, .32),
            MoveId.Hammer => new Strike(id, 46, 18, 22, 19, 22, .92, .86, .27),
            MoveId.Elbow => new Strike(id, 33, 11, 14, 14, 16, .76, 1.08, .20),
            MoveId.Sweep => new Strike(id, 47, 19, 24, 17, 23, 1.18, .32, .42),
            MoveId.ShinTap => new Strike(id, 28, 9, 12, 12, 15, .94, .40, .17),
            MoveId.AirPunch => new Strike(id, 50, 20, 25, 12, 19, 1.02, .64, .16),
            MoveId.AirKick => new Strike(id, 54, 23, 29, 16, 24, 1.22, .57, .48),
            // Guaranteed contact. Fighter.Receive derives damage from the defender's max HP.
            MoveId.Finisher => new Strike(id, 90, 46, 46, 0, 56, 0, 1.05, 1.05),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
    }
}
