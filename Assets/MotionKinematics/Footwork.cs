using UnityEngine;
using static UnityEngine.Mathf;
using static MotionKinematics.Timing;

namespace MotionKinematics
{
    public static class Footwork
    {
        // A moving origin and the two sole targets share this same progress.
        // The supporting foot cancels the origin's advance until toe-off.
        public static float Travel(float t,bool fast)
        {
            float a=S(t,fast?.048f:.072f,fast?.721f:.858f);
            return .72f*a+.28f*S(t,.19f,fast?.536f:.68f);
        }

        // Keep the loaded ankle fixed in stage space as the pelvis passes
        // over it, then localize both shoes back into the turning frame.
        public static Vector3 PivotShoe(float t,float yaw,bool lead,float from,float to,
                                       float start,float end,float clearance)
        {
            float a=lead?.056f:.503f,b=lead?.487f:.952f;
            float f=S(t,a,b);
            Vector3 world=new(Lerp(start,-end,f),clearance*Sin(PI*f),-Lerp(from,-to,f));
            world.z+=(lead?-.025f:.034f)*Sin(PI*f);
            return Quaternion.Euler(0,-yaw,0)*world;
        }
    }
}
