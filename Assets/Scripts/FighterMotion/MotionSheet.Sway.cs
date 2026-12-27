using UnityEngine;

namespace Cd.Duel
{
    public sealed partial class MotionSheet
    {
        // Fixed 60 Hz, evaluated once per authored track. Keeping the response
        // on the motion clock makes scrubbing, hit stop and baking reversible.
        internal struct Sway
        {
            internal Vector3 skirt, hair;
            internal float turn, rise;

            internal static Sway Mix(Sway a,Sway b,float t) => new()
            {
                skirt = Vector3.LerpUnclamped(a.skirt,b.skirt,t),
                hair = Vector3.LerpUnclamped(a.hair,b.hair,t),
                turn = Mathf.LerpUnclamped(a.turn,b.turn,t),
                rise = Mathf.LerpUnclamped(a.rise,b.rise,t)
            };
        }

        [System.NonSerialized] Sway[] responses;

        struct Spring
        {
            Vector3 v, x;
            public Vector3 Step(Vector3 drive, float stiffness, float drag)
            {
                v = drag * v + drive - stiffness * x;
                x = Vector3.ClampMagnitude(x + v,1);
                return x;
            }
        }

        void PrepareSway()
        {
            int n = path.Length;
            responses = new Sway[n * Actors];
            if (n < 2) return;
            bool cyclic = id is "M01" or "M02" or "M03" or "M06" or "M08" or "M09" or
                "G02" or "G03" or "G04" or "G06" or "G07" or "G08" or "H11" or "E02" or "E05";
            static Vector3 Point(float[] p,int i) => new(p[i],p[i+1],-p[i+2]);
            for (int actor = 0; actor < Actors; actor++)
            {
                Spring drape = default, strand = default, spin = default;
                Vector3 velocity = default, headSpeed = default;
                float climb = 0;
                int start = cyclic ? -Mathf.Max(64,n*2) : 0;
                for (int k=start; k<n; ++k)
                {
                    int j = cyclic ? ((k-1) % (n-1) + n-1) % (n-1) + 1 : k;
                    var a = path[Mathf.Max(0,j-1)].Data(actor);
                    var b = path[j].Data(actor);
                    Vector3 speed = Point(b,0) - Point(a,0);
                    Vector3 cap = Point(b,3) - Point(a,3) + .26f * (Point(b,12) - Point(a,12));
                    Vector3 front = Point(b,15);
                    float yaw = Vector3.Cross(Point(a,15),front).y;
                    // Change of velocity makes the hem lag at lift-off, then
                    // overtake the knee during braking. Shorter hair reacts faster.
                    var hem = drape.Step(Vector3.ClampMagnitude((velocity-speed)*1.54f - speed*.21f,.23f),.092f,.765f);
                    var end = strand.Step(Vector3.ClampMagnitude((headSpeed-cap)*1.85f - cap*.23f,.27f),.12f,.73f);
                    float twist = spin.Step(new Vector3(Mathf.Clamp(-yaw*.44f,-.18f,.18f),0,0),.128f,.71f).x;
                    climb = Mathf.Lerp(climb,Mathf.Clamp(speed.y*6,-1,1),.47f);
                    velocity = speed;
                    headSpeed = cap;
                    if (k >= 0) responses[actor*n+k] = new Sway {skirt=hem,hair=end,turn=twist,rise=climb};
                }
                if (cyclic) responses[actor*n+n-1] = responses[actor*n];
            }
        }

        internal Sway SampleSway(int actor, float frame)
        {
            float t = Mathf.Clamp(frame-First,0,path.Length-1);
            int i = Mathf.FloorToInt(t);
            int start = actor * path.Length;
            return Sway.Mix(responses[start+i],responses[start+Mathf.Min(path.Length-1,i+1)],t-i);
        }
    }
}
