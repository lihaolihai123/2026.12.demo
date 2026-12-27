using Cd.Combat;
using UnityEngine;
using static Cd.Duel.DuelVfxProfile;
using static Cd.Combat.FighterStateType;

namespace Cd.Duel
{
    // A match owns its pool and confirmation history. Rendering the same
    // network frame again can fade sparks, never spend a second contact.
    internal sealed partial class DuelVfx
    {
        struct Effect
        {
            internal Cue cue;
            internal MoveId move;
            internal Vector3 point;
            internal int sign;
            internal float age, duration, seed;
            internal Vector3 castPoint;
            internal bool water;
        }

        struct Anchor
        {
            internal Vector3 point;
            internal int sign;
        }

        sealed class Trail
        {
            internal readonly Vector3[] points = new Vector3[6];
            internal int count, sign, frame, index;
            internal MoveId move;
            internal bool clipped;
            internal Vector3 end;

            internal void Clear()
            {
                count = frame = 0;
                move = MoveId.None;
                clipped = false;
            }
        }

        // A given source can resolve at most one contact per simulation tick.
        // Keep outcomes and progression separate since both can occur together.
        readonly int[] lastContact = new int[2], lastProgress = new int[2];
        readonly Anchor[] anchors = new Anchor[2];
        readonly Effect[] pool = new Effect[Contacts + Landings];
        readonly Trail first = new(), second = new();
        readonly DuelStrokes draw;
        readonly Camera lens;
        readonly DuelHud hud;
        MatchSnapshot previous;
        bool observed, clashing, reduced;
        int live;
        internal bool Available => draw.Available;

        internal DuelVfx(Camera camera, DuelHud display, bool enabled)
        {
            lens = camera;
            hud = display;
            draw = new DuelStrokes(lens, enabled);
            if (hud) hud.SetStrokes(Available);
            Reset();
        }

        internal void Dispose() => draw.Dispose();

        internal void Reset()
        {
            lastContact[0] = lastContact[1] = lastProgress[0] = lastProgress[1] = -1;
            clashing = false;
            ClearScene();
        }

        // A movie or disconnect hides the arena without forgetting already
        // consumed network hits. Resume with a fresh baseline for landings.
        internal void ClearScene()
        {
            System.Array.Clear(pool, 0, pool.Length);
            live = 0;
            first.Clear();
            second.Clear();
            observed = false;
            cast = default;
            contestActive = false;
            draw.Hide();
        }

        // The pause menu can change quality mid-contact. Keep the current
        // confirm, beam endpoint and clash history, drop the old mesh now.
        internal void Reduce()
        {
            first.count = second.count = 0;
            draw.Hide();
        }

        internal void Advance(float dt)
        {
            if (live == 0) return;
            float step = dt * MatchRules.FramesPerSecond;
            for (int i = 0; i < pool.Length; i++)
            {
                ref Effect fx = ref pool[i];
                if (fx.duration <= 0) continue;
                fx.age += step;
                if (fx.age >= fx.duration)
                {
                    fx.duration = 0;
                    live--;
                }
            }
        }

        void Emit(Cue cue, Vector3 point, int sign, int frame, MoveId move = MoveId.None, float age = 0,
            bool water = false, Vector3 castPoint = default)
        {
            if (!Available || age >= Frames(cue)) return;
            bool ground = cue is Cue.Land or Cue.Fall or Cue.Slide;
            int start = ground ? Contacts : 0, end = ground ? pool.Length : Contacts;
            int slot = start;
            float oldest = -1;
            for (int i = start; i < end; i++)
            {
                ref Effect effect = ref pool[i];
                if (effect.duration <= 0) { slot = i; break; }
                float spent = effect.age / effect.duration;
                // Preserve two simultaneous main impacts over old fragments.
                if (effect.cue is Cue.Interrupt or Cue.Slide or Cue.Burst or Cue.Land) spent += .35f;
                if (spent > oldest) { oldest = spent; slot = i; }
            }
            if (pool[slot].duration <= 0) live++;
            pool[slot] = new Effect
            {
                cue = cue, point = point, sign = sign, move = move, water = water, castPoint = castPoint,
                age = age, duration = Frames(cue), seed = Mathf.Repeat(frame * .381966f + sign * .19f, 1)
            };
        }

        internal bool Confirm(in CombatEvent e, in MatchSnapshot state, out Vector3 point)
        {
            point = default;
            int source = e.Source == FighterId.Player ? 0 : 1;
            if (e.Frame <= lastContact[source]) return false;
            lastContact[source] = e.Frame;
            if (state.Frame - e.Frame >= Frames(Result(e))) return false;
            var attacker = source == 0 ? state.Player : state.Rival;
            var target = source == 0 ? state.Rival : state.Player;
            point = CloudeView.LogicalContact(e.Move, attacker, target);
            anchors[source] = new Anchor { point = point, sign = attacker.Facing };
            return true;
        }

        internal void Progress(FighterId source, bool success, in MatchSnapshot state)
        {
            int index = source == FighterId.Player ? 0 : 1;
            if (state.Frame <= lastProgress[index]) return;
            lastProgress[index] = state.Frame;
            var f = index == 0 ? state.Player : state.Rival;
            Emit(success ? Cue.Rise : Cue.Interrupt, Center(f), f.Facing, state.Frame);
        }

        internal Vector3 Contact(in CombatEvent e, int frame, CloudeView source, CloudeView defender,
            in FighterSnapshot a, in FighterSnapshot b)
        {
            int index = e.Source == FighterId.Player ? 0 : 1;
            var anchor = anchors[index];
            int elapsed = Mathf.Max(0, frame - e.Frame);
            // Contact can cancel an attacker on the same tick (parry or trade).
            // A late packet, changed side or different attack must not carry a
            // spark to a limb which has already started another move.
            bool same = a.Facing == anchor.sign && Mathf.Abs((float)b.X - anchor.point.x) < .5f;
            bool fresh = same && (elapsed == 0 && (a.State != Attack || a.Move == e.Move) ||
                elapsed <= 5 && a.Move == e.Move &&
                a.ActionFrame >= Strike.Get(e.Move).First && a.ActionFrame <= Strike.Get(e.Move).Last);
            Vector3 point = fresh ? source.ContactPoint(e, defender, a, b) : anchor.point;
            // Freeze both ends of the deflected cast at contact. The
            // recovery hand moves away before the shield has disappeared.
            Vector3 start = point;
            if (e.Move == MoveId.Finisher && e.Kind != CombatEventKind.Hit && same)
                start = cast.sign == anchor.sign && cast.first == (index == 0) && frame - cast.frame <= 5
                    ? cast.point : elapsed == 0 ? source.CastPoint : point;
            Emit(Result(e), point, anchor.sign, e.Frame, e.Move, elapsed, source.Fish, start);
            if (e.Move == MoveId.Ultimate && same && a.Move == e.Move && a.State == Attack &&
                a.ActionFrame is >= PulseStart and <= PulseEnd)
            {
                Trail trail = index == 0 ? first : second;
                Prepare(trail, a);
                trail.end = point;
                trail.clipped = true;
            }
            return point;
        }

        static Vector3 Center(in FighterSnapshot f) => new((float)f.X, (float)f.Y + .84f, 0);
        static Vector3 Floor(in FighterSnapshot f) => new((float)f.X, .04f, 0);
        static bool Aerial(in FighterSnapshot f) => f.State == Jump ||
            f.State == Attack && f.Move is MoveId.AirPunch or MoveId.AirKick;
        static bool FloorContact(in FighterSnapshot f) => f.State == HitStun && f.Y <= .001 &&
            f.StunTicks > 0 && f.ActionFrame >= f.StunTicks &&
            f.Reaction is HitReaction.Launch or HitReaction.Air or HitReaction.Knockdown or HitReaction.Slam;

        void Changes(in FighterSnapshot before, in FighterSnapshot now, FighterId side, in MatchSnapshot state,
            bool online)
        {
            if (now.BurstTicks > before.BurstTicks && now.BurstTicks > MatchRules.BurstDuration - 16)
                Emit(Cue.Burst, Floor(now), now.Facing, state.Frame);
            if (online)
            {
                if (now.Level > before.Level) Progress(side, true, state);
                else if (before.State == Breakthrough && now.State is HitStun or Dead &&
                    lastContact[side == FighterId.Player ? 1 : 0] > previous.Frame)
                    Progress(side, false, state);
            }
            // The shoulder touches on the final recoil sample. A late snapshot
            // may skip to prone or its small bounce. Never mark both as falls.
            if (FloorContact(now) && !FloorContact(before))
                Emit(Cue.Fall, Floor(now), now.Facing, state.Frame, age: now.ActionFrame - now.StunTicks);
            else if (now.State == KnockedDown && before.State != KnockedDown && !FloorContact(before))
                Emit(Cue.Fall, Floor(now), now.Facing, state.Frame, age: Mathf.Max(0, now.ActionFrame));
            else if (before.Y > .001 && now.Y <= .001 && Aerial(before) && now.State is not (HitStun or Dead))
                Emit(Cue.Land, Floor(now), now.Facing, state.Frame);
        }

        void Observe(in MatchSnapshot state, CloudeView one, CloudeView two, bool online)
        {
            if (observed && state.Frame <= previous.Frame) return;
            var a = state.Player;
            var b = state.Rival;
            if (observed)
            {
                Changes(previous.Player, a, FighterId.Player, state, online);
                Changes(previous.Rival, b, FighterId.Rival, state, online);
            }
            bool clash = DuelClash.IsActive(state);
            if (clash && !clashing)
            {
                var center = new Vector3((float)((a.X + b.X) * .5),
                    (float)((a.Y + b.Y) * .5 + Strike.Get(a.Move).Height), 0);
                if (a.Move != MoveId.Ultimate)
                {
                    Vector3 bones = .5f * (one.Leading(a.Move, a.Facing) + two.Leading(b.Move, b.Facing));
                    center += Vector3.ClampMagnitude(new Vector3(bones.x, bones.y, 0) - center, .18f);
                }
                else
                {
                    Prepare(first, a);
                    Prepare(second, b);
                    first.end = second.end = center;
                    first.clipped = second.clipped = true;
                }
                Emit(Cue.Clash, center, a.Facing, state.Frame, a.Move);
                Emit(Cue.Slide, Floor(a), a.Facing, state.Frame);
                Emit(Cue.Slide, Floor(b), b.Facing, state.Frame);
                if (hud && Available) hud.ShowClash(center);
            }
            previous = state;
            clashing = clash;
            observed = true;
        }

        // Called after pair resolution and the camera framing for this render.
        internal void Present(in MatchSnapshot state, in FighterSnapshot a, in FighterSnapshot b,
            CloudeView one, CloudeView two, int chargeA, int chargeB, bool online, FinisherStop stopped)
        {
            if (!Available) return;
            Observe(state, one, two, online);
            ObserveCast(state.Frame, one, two, a, b, chargeA, chargeB, stopped);
            if (live == 0 && chargeA == 0 && chargeB == 0 && a.State != Attack && b.State != Attack)
            {
                if (first.move != MoveId.None) first.Clear();
                if (second.move != MoveId.None) second.Clear();
                draw.Hide();
                return;
            }
            reduced = Reduced;
            draw.Begin(lens);
            Track(first, one, a, chargeA);
            Track(second, two, b, chargeB);
            // Ground dust goes behind the sharp contact silhouettes.
            for (int i = Contacts; i < pool.Length; ++i)
                if (pool[i].duration > 0) Draw(pool[i]);
            for (int i = 0; i < Contacts; ++i)
                if (pool[i].duration > 0) Draw(pool[i]);
            draw.Flush();
        }
    }
}
