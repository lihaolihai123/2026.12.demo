using static InfiniteRice.RiceFinisher.At;

namespace InfiniteRice
{
    internal static class RiceSoundCuts
    {
        // Clip, onset (s), audible span, gain, replay rate, emitter,
        // screen pan endpoints, distance multiples, fades. First entry is the stereo shore.
        static readonly RiceCueSound[] list={
            new("Shore",0,15.40f,.255f,1,Path, -.17f,.14f,1,1,.18f,.48f),
            new("Wind",0,3.42f,.071f,.83f,Path, .61f,-.69f,1,2,.52f,.37f),
            new("Silk",.20f,.92f,.085f,1.08f,Sleeve, .5f,.17f,1,1),
            new("Rim",.845f,.67f,.105f,.88f,Bowl, .29f,.23f,1,1),
            new("Ripple",1.19f,1.27f,.052f,.8f,Path, -.82f,-.51f,2,2),
            new("Silk",1.52f,.96f,.145f,1.11f,Cuff, -.52f,-.28f,1,1),
            new("Rice",1.84f,.64f,.141f,.91f,Bowl, .43f,.12f,1,1),
            new("Rim",2.34f,.58f,.155f,1.11f,Bowl, .2f,.08f,1,1),
            new("Cuff",2.40f,.76f,.14f,1.56f,Sleeve, .14f,.72f,1,1.35f),
            new("Flick",2.47f,.55f,.148f,1.04f,Bowl, -.15f,.21f,.86f,1.8f),
            new("Skirt",2.57f,.86f,.188f,1.42f,Cuff, -.26f,-.63f,1,1),
            new("Step",2.864f,.47f,.19f,.91f,Toe, .39f,.33f,1,1),
            new("Ripple",2.871f,.62f,.185f,.89f,Tail, -.53f,.76f,1.1f,.9f),
            new("Pass",2.967f,.90f,.28f,1.28f,Tail, .84f,-.14f,1.2f,.85f),
            new("Slap",2.994f,1.47f,.49f,1.18f,Tail, .75f,-.17f,1,1.6f),
            new("Glaze",3.321f,1.12f,.67f,.61f,Bowl, .2f,-.06f,.83f,1.36f),
            new("Crash",3.327f,.73f,.28f,1.41f,Path, .04f,0,1,2,.001f,.25f),
            new("Dive",3.182f,1.65f,.30f,1.25f,Path, -.54f,.55f,1.04f,2.82f),
            new("Rice",3.408f,.81f,.19f,1.03f,Path, -.26f,.73f,1,2),
            new("Breaker",3.508f,1.24f,.158f,1.3f,Path, .65f,.91f,1,4,.048f,.46f),

            // Rising through the cloud bank. Keep a separate air bed under the moving passes.
            new("Wind",3.43f,4.93f,.24f,1.045f,Path, .29f,-.23f,2.1f,1.32f,.58f,.42f),
            new("Pass",3.99f,1.42f,.30f,.87f,Path, -.13f,.80f,.76f,3),
            new("Dive",4.434f,1.94f,.395f,.96f,Path, -.66f,.88f,1,1.68f),
            new("Flick",5.061f,.69f,.28f,.69f,Path, .94f,-.94f,1,.85f),
            new("Pass",5.236f,1.32f,.47f,.89f,Path, -.97f,.93f,.89f,1.69f),
            new("Glaze",5.736f,1.01f,.14f,.68f,Path, .18f,.08f,2,3),
            new("Dive",5.923f,1.55f,.21f,.8f,Path, .92f,0,2,.78f),
            new("Pass",6.017f,1.36f,.195f,.77f,Path, -.88f,.03f,2,.95f),
            new("Rice",6.516f,.76f,.25f,.81f,Path, -.91f,.05f,1.6f,.9f),
            new("Rice",6.758f,.66f,.19f,1.18f,Path, .74f,-.06f,1.5f,.9f),
            new("Call",6.705f,1.62f,.31f,1.11f,WhaleA, .86f,-.05f,1,1,.28f,.37f),
            new("Call",6.926f,1.43f,.184f,.74f,WhaleB, -.83f,.03f,1,1,.27f,.36f),
            new("Slap",6.807f,1.39f,.31f,1.04f,WhaleB, -.74f,-.44f,.8f,1.3f),
            new("Breaker",7.319f,1.02f,.24f,1.03f,WhaleA, .76f,.44f,.87f,1.4f,.022f,.35f),
            new("Dive",7.174f,1.15f,.209f,.76f,Path, .27f,0,2,.94f,.11f,.27f),

            // Back to the sitter. Suspended shoes have no landing cue.
            new("Skirt",8.164f,1.08f,.092f,1.14f,Path, -.51f,-.11f,1.9f,1.28f,.19f,.20f),
            new("Ripple",8.289f,1.05f,.185f,.97f,Tail, .59f,.83f,.83f,1.16f),
            new("Slap",8.412f,1.06f,.141f,1.22f,Tail, .71f,.29f,1,1.53f,.10f,.31f),
            new("Silk",8.796f,.86f,.123f,1.24f,Cuff, -.68f,-.24f,1,.78f),
            new("Pinch",9.47f,.27f,.095f,1.11f,Tip, -.47f,-.25f,.84f,.77f),
            new("Silk",9.519f,.78f,.052f,.98f,Cuff, -.42f,-.12f,1,1),
            new("Bite",9.861f,.415f,.17f,.93f,Mouth, -.05f,0,1,1),
            new("Swallow",10.289f,.529f,.127f,.90f,Mouth, 0,.06f,1,1),
            new("Silk",10.339f,.812f,.071f,1.18f,Cuff, 0,-.49f,1,1.22f),
            new("Breath",10.603f,.64f,.048f,1.05f,Mouth, .03f,.08f,1,1),
            new("Cuff",11.001f,.76f,.143f,1.59f,Cuff, -.52f,-.34f,.92f,.93f),
            new("Flick",11.085f,.51f,.068f,1.19f,Tip, -.61f,-.21f,1.3f,1),
            new("Skirt",11.378f,.91f,.119f,1.29f,Cuff, -.45f,-.05f,1.07f,.76f),
            new("Pass",11.64f,.76f,.224f,1.41f,Tip, -.36f,.11f,1.53f,.61f,.01f,.18f),
            new("Ripple",11.863f,.56f,.117f,1.38f,Path, -.51f,.93f,1.02f,1.43f),
            new("Rice",11.848f,.49f,.087f,1.65f,Tip, -.11f,.38f,.92f,1.48f),

            // A brief pressure gap before contact. Two wavefronts diverge after the crack.
            new("Wind",12.035f,1.826f,.455f,1.49f,Path, -.31f,.18f,4.73f,.66f,.41f,.134f),
            new("Dive",12.044f,1.65f,.32f,.67f,Path, .6f,-.27f,3.06f,1.04f,.27f,.32f),
            new("Pass",12.858f,1.013f,.36f,.72f,Path, -.69f,.42f,2.58f,.66f,.03f,.13f),
            new("Dive",13.241f,.637f,.51f,1.085f,Path, .39f,-.17f,1.95f,.56f,.06f,.095f),
            new("Crash",13.847f,1.553f,.93f,1,Stone, 0,0,.89f,1.12f,.001f,.35f),
            new("Glaze",13.844f,1.17f,.46f,.49f,Stone, 0,.23f,.98f,1.4f),
            new("Chips",13.924f,1.35f,.30f,.97f,Path, -.13f,-.85f,.91f,1.6f),
            new("Chips",14.022f,1.27f,.227f,1.28f,Path, .16f,.86f,1,1.6f),
            new("Breaker",13.976f,1.424f,.478f,1.04f,Path, -.3f,-.97f,.84f,2.4f,.018f,.37f),
            new("Slap",13.832f,1.568f,.421f,1.33f,Path, .28f,.97f,.89f,1.85f,.17f,.31f),
            new("Rice",14.47f,.759f,.25f,.83f,Path, .19f,-.52f,1.12f,2.19f),
            new("Wind",14.212f,1.188f,.397f,1.23f,Path, .21f,-.41f,.87f,1.94f,.19f,.47f),
            new("Ripple",14.598f,.802f,.15f,1.18f,Path, .59f,.85f,1.07f,2.9f,.06f,.26f)
        };
        internal static RiceCueSound[] List=>list;
    }
}
