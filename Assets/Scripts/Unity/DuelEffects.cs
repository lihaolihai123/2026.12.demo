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
        // The short cast voice can stop on interruption without cutting off a hit.
        readonly AudioSource accent, castVoice;
        readonly AudioClip flick, cloth, ripple, rim;
        int chargeTick, filmTick;
        readonly bool local;
        FighterSnapshot lastPlayer, lastRival;
        int lastFrame = -1, lastSwing = -1, lastContact = -1;

        internal static float Volume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, .9f));
            set { PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        public DuelEffects(GameObject owner, DuelSoundBank sounds, bool local)
        {
            bank = sounds;
            this.local = local;
            normal = owner.AddComponent<AudioSource>();
            heavy = owner.AddComponent<AudioSource>();
            normal.playOnAwake = heavy.playOnAwake = false;
            normal.spatialBlend = heavy.spatialBlend = 0;
            heavy.pitch = .84f;
            flick = Resources.Load<AudioClip>("RiceFoley/Flick");
            cloth = Resources.Load<AudioClip>("RiceFoley/Silk");
            ripple = Resources.Load<AudioClip>("RiceFoley/Ripple");
            rim = Resources.Load<AudioClip>("RiceFoley/Rim");
            castVoice = owner.AddComponent<AudioSource>();
            castVoice.playOnAwake = false;
            castVoice.spatialBlend = 0;
            if (local && bank)
            {
                accent = owner.AddComponent<AudioSource>();
                accent.playOnAwake = false;
                accent.spatialBlend = 0;
            }
        }

        public void Reset()
        {
            EndCast();
            normal.Stop();
            heavy.Stop();
            if (accent) accent.Stop();
            lastPlayer = lastRival = default;
            lastFrame = lastSwing = lastContact = -1;
        }

        internal void Windup(int tick, bool water)
        {
            if (tick == chargeTick) return;
            if (tick == 0) { EndCast(); return; }
            if (chargeTick == 0 && tick <= 6)
                Play(castVoice, water ? ripple : flick, water ? 1.38f : 1.65f, water ? .14f : .11f);
            chargeTick = tick;
            float fade = 1 - Mathf.InverseLerp(MatchController.ChargeDuration - 8, MatchController.ChargeDuration, tick);
            castVoice.volume = (water ? .14f : .11f) * Volume * fade;
        }

        // Start the sweep over the arena, then let the bowl ring when the
        // crest exposes it. Do not replay a missed cue on a late snapshot.
        internal void CutSound(int tick, bool book)
        {
            if (tick <= filmTick) return;
            if (chargeTick > 0) EndCast();
            if (filmTick == 0 && tick <= 6)
                Play(castVoice, book ? cloth : ripple, book ? 1.74f : .97f, book ? .115f : .12f);
            if (!book && filmTick < FinisherCut.RimLight && tick >= FinisherCut.RimLight && tick < FinisherCut.RimLight + 4)
                Play(castVoice, rim, 1.25f, .087f);
            filmTick = tick;
        }

        internal void PauseCast(bool pause)
        {
            if (pause) castVoice.Pause();
            else castVoice.UnPause();
        }

        internal void EndCast()
        {
            if (castVoice && (chargeTick > 0 || filmTick > 0)) castVoice.Stop();
            chargeTick = filmTick = 0;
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
            if (local)
            {
                if (lastSwing == lastFrame || lastContact == lastFrame) return;
                lastSwing = lastFrame;
                Play(normal, bank.swing, strong ? .88f : 1.12f, strong ? .30f : .18f);
                return;
            }
            (strong ? heavy : normal).PlayOneShot(bank.swing, Volume * (strong ? .43f : .27f));
        }

        static void Play(AudioSource voice, AudioClip clip, float pitch, float gain)
        {
            if (!clip) return;
            voice.clip = clip;
            voice.pitch = pitch;
            voice.volume = gain * Volume;
            voice.Play();
        }

        public void Clash()
        {
            if (!local || !bank) return;
            normal.Stop();
            Play(heavy, bank.guard, .96f, .65f);
            Play(accent, bank.freeze, 1.12f, .26f);
        }

        public void Land(bool fromAir)
        {
            if (!local || !bank) return;
            Play(accent, bank.kick, fromAir ? .68f : .79f, fromAir ? .46f : .31f);
        }

        // No new clip assets are needed. Pitch is fixed per voice, so a light swing
        // cannot change the pitch of a heavy impact that is still playing.
        void LocalContact(CombatEvent e, bool kick)
        {
            if (lastContact == e.Frame) return;
            lastContact = e.Frame;
            normal.Stop();
            switch (e.Kind)
            {
                case CombatEventKind.Blocked:
                    Play(heavy, bank.guard, 1.04f, .52f);
                    break;
                case CombatEventKind.Parried:
                    Play(heavy, bank.guard, 1.32f, .66f);
                    Play(accent, bank.freeze, 1.40f, .28f);
                    break;
                case CombatEventKind.GuardBroken:
                    Play(heavy, bank.guard, .78f, .75f);
                    Play(accent, bank.punch, .81f, .44f);
                    break;
                default:
                    bool end = e.ComboHits >= 4 || e.Move is MoveId.Ultimate or MoveId.Finisher;
                    bool strong = Heavy(e.Move) || e.Move == MoveId.Sweep;
                    float pitch = end ? .80f : strong ? .91f : 1.09f - .04f * Mathf.Max(0, e.ComboHits - 1);
                    Play(heavy, kick ? bank.kick : bank.punch, pitch, end ? .90f : strong ? .82f : .67f);
                    if (end) Play(accent, bank.freeze, .94f, .24f);
                    break;
            }
        }

        public void Contact(CombatEvent e)
        {
            if (!bank) return;
            bool blocked = e.Kind is CombatEventKind.Blocked or CombatEventKind.GuardBroken or CombatEventKind.Parried;
            bool kick = e.Move is MoveId.Kick or MoveId.Roundhouse or MoveId.ShinTap or MoveId.Sweep or MoveId.AirKick;
            if (local) { LocalContact(e, kick); return; }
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
