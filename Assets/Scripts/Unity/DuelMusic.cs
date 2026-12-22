using UnityEngine;

namespace Cd.Duel
{
    // The menu stays loaded across additive arenas. Direct arena launches own their own player.
    [DisallowMultipleComponent]
    public sealed class DuelMusic : MonoBehaviour
    {
        const string MusicKey = "Duel.MusicVolume";
        const float FadeSeconds = .8f;
        readonly AudioSource[] channels = new AudioSource[2];
        readonly float[] gains = new float[2];
        int current;
        float mix;
        public float Volume { get; private set; }

        void Awake()
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("Duel.Volume", .8f));
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, .6f));
            for (int i = 0; i < channels.Length; i++)
            {
                var channel = new GameObject("Music " + (i + 1));
                channel.transform.SetParent(transform, false);
                var source = channel.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0;
                source.volume = 0;
                channels[i] = source;
            }
        }

        public void SetVolume(float value)
        {
            Volume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicKey, Volume);
            PlayerPrefs.Save();
        }

        public void Play(AudioClip clip, float level)
        {
            mix = clip ? Mathf.Clamp01(level) : 0;
            if (!clip || channels[current].clip == clip) return;

            // Reverse a pending crossfade if the player immediately returns to the previous track.
            current = 1 - current;
            var source = channels[current];
            if (source.clip == clip) return;
            source.Stop();
            source.clip = clip;
            source.volume = gains[current] = 0;
            source.Play();
        }

        void Update()
        {
            for (int i = 0; i < channels.Length; i++)
            {
                var source = channels[i];
                if (!source.clip) continue;
                float target = i == current ? mix : 0;
                gains[i] = Mathf.MoveTowards(gains[i], target, Time.unscaledDeltaTime / FadeSeconds);
                source.volume = gains[i] * Volume;
                if (i != current && gains[i] == 0)
                {
                    source.Stop();
                    source.clip = null;
                }
            }
        }
    }
}
