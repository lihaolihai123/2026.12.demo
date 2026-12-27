using UnityEngine;

namespace BookProjectionLab
{
    // A single runtime asset keeps the cinematic shaders and ordered texture set
    // in the player build without including the standalone preview scene.
    public sealed class CloudeBookAssets : ScriptableObject
    {
        public Shader character, geometry, book, ink, costume;
        public Texture2D[] textures;
        public AudioClip effect;
    }
}
