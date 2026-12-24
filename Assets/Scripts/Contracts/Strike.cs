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

        // Shared by local rendering and the authoritative 60 Hz online clock.
        public int HitStopTicks(bool blocked) => blocked ? 1 : Id switch
        {
            MoveId.Normal => 1,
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
            // Guaranteed contact. Fighter.Receive derives damage from the defender's max HP.
            MoveId.Finisher => new Strike(id, 90, 46, 46, 0, 56, 0, 1.05, 1.05),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
    }
}
