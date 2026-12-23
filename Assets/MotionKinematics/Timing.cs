using UnityEngine;
using static UnityEngine.Mathf;

namespace MotionKinematics
{
    // Shape-preserving cubic interpolation. Carry velocity over in-between
    // poses, stop only at an actual reversal or a contact hold.
    public sealed class Curve
    {
        readonly (float t,float value)[] keys;
        readonly float[] slope;
        public Curve(params (float t,float value)[] keys)
        {
            this.keys=keys;
            slope=new float[keys.Length];
            float Secant(int i)=>(keys[i+1].value-keys[i].value)/(keys[i+1].t-keys[i].t);
            for(int i=1;i+1<keys.Length;i++){
                float a=Secant(i-1), b=Secant(i);
                if(a*b>0)slope[i]=2*a*b/(a+b);
            }
        }
        public float At(float t)
        {
            if(t<=keys[0].t)return keys[0].value;
            int i=0;
            while(i+2<keys.Length && keys[i+1].t<t)i++;
            float dt=keys[i+1].t-keys[i].t,u=Clamp01((t-keys[i].t)/dt);
            return Lerp(keys[i].value,keys[i+1].value,u*u*(3-2*u))+
                    dt*u*(1-u)*((1-u)*slope[i]-u*slope[i+1]);
        }
    }

    public static class Timing
    {
        public static float S(float t,float a,float b)
        {
            float u=Clamp01((t-a)/(b-a));
            return u*u*(3-2*u);
        }
        public static float Pulse(float t,float a,float b,float c)=>S(t,a,b)*(1-S(t,b,c));
        public static float Hold(float t,float a,float b,float c,float d)=>S(t,a,b)*(1-S(t,c,d));
        public static float Throw(float t,float a,float b)
        {
            // Keep the load short. Most of the travel happens in the last
            // third of extension, then the joint brakes into the contact.
            float u=Clamp01((t-a)/(b-a));
            return u*u*u*(4-3*u);
        }
        public static float Flight(float t,float launch,float touch,float apex)
        {
            float u=Clamp01((t-launch)/(touch-launch));
            return 4*apex*u*(1-u);
        }
    }
}
