using Cd.Combat;
using UnityEngine;

namespace Cd.Duel
{
    // Swing follows the rendered animation. Only an authoritative combat event makes contact.
    internal sealed class DuelEffects
    {
        const string VolumeKey = "Duel.EffectsVolume";
        readonly DuelSoundBank bank;
        readonly AudioSource normal, heavy;
        FighterSnapshot lastPlayer, lastRival;
        int lastFrame = -1;

        internal static float Volume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, .9f));
            set { PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public DuelEffects(GameObject owner, DuelSoundBank sounds)
        {
            bank = sounds;
            normal = owner.AddComponent<AudioSource>();
            heavy = owner.AddComponent<AudioSource>();
            normal.playOnAwake = heavy.playOnAwake = false;
            normal.spatialBlend = heavy.spatialBlend = 0;
            heavy.pitch = .84f;
        }

        public void Reset()
        {
            normal.Stop();
            heavy.Stop();
            lastPlayer = lastRival = default;
            lastFrame = -1;
        }

        static bool Heavy(MoveId move) =>
            move is MoveId.Heavy or MoveId.Roundhouse or MoveId.Ultimate or MoveId.Finisher
                or MoveId.BodyRush or MoveId.Hammer or MoveId.Lunge or MoveId.AirKick;

        public void Observe(MatchSnapshot state)
        {
            if (!bank || state.Frame <= lastFrame) return;
            lastFrame = state.Frame;
            Swing(state.Player, lastPlayer);
            Swing(state.Rival, lastRival);
            lastPlayer = state.Player;
            lastRival = state.Rival;
        }

        void Swing(FighterSnapshot fighter, FighterSnapshot previous)
        {
            if (fighter.State != FighterStateType.Attack || !bank.swing) return;
            int first = Strike.Get(fighter.Move).First;
            int cue = Mathf.Max(1, first - 8);
            if (fighter.ActionFrame < cue || fighter.ActionFrame >= first) return;
            if (previous.Move == fighter.Move && previous.ActionFrame >= cue &&
                previous.ActionFrame <= fighter.ActionFrame) return;
            bool strong = Heavy(fighter.Move);
            (strong ? heavy : normal).PlayOneShot(bank.swing, Volume * (strong ? .43f : .27f));
        }

        public void Contact(CombatEvent e)
        {
            if (!bank) return;
            bool blocked = e.Kind is CombatEventKind.Blocked or CombatEventKind.GuardBroken or CombatEventKind.Parried;
            bool kick = e.Move is MoveId.Kick or MoveId.Roundhouse or MoveId.ShinTap or MoveId.Sweep or MoveId.AirKick;
            bool strong = !blocked && Heavy(e.Move);
            var clip = blocked ? bank.guard : kick ? bank.kick : bank.punch;
            float gain = blocked ? .76f : strong ? .96f : .82f;
            if (clip) (strong ? heavy : normal).PlayOneShot(clip, gain * Volume);
            if (bank.freeze && (e.Kind == CombatEventKind.GuardBroken ||
                (!blocked && (e.Move == MoveId.Ultimate || e.ComboHits >= 4))))
                normal.PlayOneShot(bank.freeze, .28f * Volume);
        }
    }
}
