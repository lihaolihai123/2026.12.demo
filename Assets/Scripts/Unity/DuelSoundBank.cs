using UnityEngine;

namespace Cd.Duel
{
    [CreateAssetMenu(menuName = "Duel/Combat sounds")]
    public sealed class DuelSoundBank : ScriptableObject
    {
        public AudioClip punch, kick, swing, guard, freeze;
    }
}
