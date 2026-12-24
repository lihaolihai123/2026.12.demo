using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static InfiniteRice.Sculpt;
using static InfiniteRice.V7Performance;

namespace InfiniteRice
{
    public sealed partial class RiceFinisher
    {
        // Authored as a continuous dolly after the cut to the front at 1.8 s.
        // Source frame, composition centre XYZ, vertical span in metres, radius,
        // azimuth, depression and roll. A changing focal length keeps the prop in frame.
        static readonly float[,] Table={
            {34, .037f,1.395f,0,   .706f,1.47f, 0,  8, 0},
            {43, .009f,1.34f,0,   .77f, 1.53f, 0,  7, 0},
            {52,-.013f,1.293f,0,   .868f,1.65f, 1,  5, 0},
            {62, .035f,1.273f,0,   .912f,1.71f, 4,  4, 0},
            {70, .103f,1.245f,0,   .992f,1.84f, 8,  2, 1},
            {77, .137f,1.25f,0,  1.09f, 2.04f,13, .5f,1},
            {81, .154f,1.268f,.04f,1.29f,2.23f,15, 1, 1},
            {87, .166f,1.26f,.07f,1.605f,2.55f,23, 2, 0},
            {96, .191f,1.056f,.12f,2.08f,2.89f,32, 0, 0},
            {104,.223f,.973f, .14f,2.11f,3.02f,36,-3,-1},
            {111,.245f,.969f, .15f,2.07f,3.07f,36,-7,-2},
            {120,.253f,1.123f,.16f,2.26f,3.21f,34,-15,-2.5f},
            {123,.249f,1.364f,.18f,2.45f,3.30f,33,-19,-2},
            {126,.24f, 1.617f,.21f,2.62f,3.42f,32,-23,-1},
            {131,.206f,1.825f,.24f,2.83f,3.51f,31,-26,0}
        };
        static void View(ref Shot lens,V center,float span,float distance,float azimuth,float pitch,float roll=0){
            var q=Q.Euler(pitch,-azimuth,roll);
            lens.aim=q*V.forward;
            lens.up=q*Y;
            lens.eye=center-distance*lens.aim;
            lens.mm=20.25f*distance/span;
        }
        void ActionCamera(float f,ref Shot lens){
            if(f<34){
                float u=S(1,32,f);
                View(ref lens,new V(.07f+.022f*u,1.412f+.01f*u,-.052f),
                    .65f-.068f*u,1.355f-.129f*u,-8-4*u,8-1.8f*u,-4.7f+3*u);
                return;
            }
            float Key(int i)=>Curve(Table,f,i);
            View(ref lens,new V(Key(1),Key(2),Key(3)),Key(4),Key(5),Key(6),Key(7),Key(8));
        }
        void SeatCamera(float f,ref Shot lens){
            float t=InverseLerp(245,255,f);
            View(ref lens,new V(.055f,.998f+.076f*t,.048f),1.94f-.408f*t,
                3.27f-.564f*t,40-9*t,-8+2*t);
        }
        void FaceCamera(float f,ref Shot lens){
            float open=S(274,278.6f,f);
            float press=S(279,283,f);
            V head=rig.Point("頭");
            var focus=new V(head.x*.72f,1.502f+.43f*(head.y-1.47f)-.031f*open,.015f);
            View(ref lens,focus,.341f-.017f*S(255,266,f)+.146f*open-.009f*press,
                1.055f-.063f*S(255,265,f)+.185f*open,0,1.6f-1.4f*open);
        }
    }

    internal sealed partial class Brine
    {
        void Strike(float f,V7Performance rig,V7Performance.Shot motion){
            if(f<108)return;
            float strength=Window(f,109,123,3);
            for(int side=-1;side<=1;side+=2){
                for(int k=0;k<=26;k++){
                    float u=k/26f;
                    course[k]=rig.Wake(Min(f,120)-3.1f*u)+X*side*(.068f+.018f*Sin(6*u+f))+Y*.012f;
                }
                Ribbon(27,.022f,surf,.78f*strength,5);
                Ribbon(27,.004f,crest,.85f*strength);
            }
            if(f<120)return;
            var hit=rig.ContactPoint;
            var normal=rig.Read(120).turn*Y;
            var axis=V.Slerp(normal,Y,S(120,122,f));
            float dt=f-120,t=dt/12;
            float fire=Pulse(f,120.52f,.71f);
            Star(hit,.179f,fire*.66f,white);
            Dot(hit,.31f,crest,fire*.31f);
            Halo(hit+axis*t,.025f+t*1.04f,.025f,crest,1-t,.095f);
            Halo(hit+axis*t*.21f,.047f+t*1.5f,.009f,white,1-t);
            for(int i=0;i<240;i++){
                var r=random[i];float u=(dt-2.4f*r.x)/(8+5*r.z);
                if(u<0||u>1)continue;
                V d=Rad(i*2.4f)*(.29f+1.3f*r.y)+axis*(.56f+1.78f*r.z)+Z*.26f;
                V loc=hit+d*u-Y*(1.59f*u*u);
                Mark(loc,.004f+r.x*.012f,.009f+r.y*.036f,i%4==0?white:crest,Sin(PI*u)*.85f,1,-V.Dot(d,right)*.62f);
            }
            for(int i=0;i<7;i++){
                var r=random[i];
                float span=Min(2.1f,Max(0,motion.bowl.y-hit.y));
                for(int k=0;k<42;k++){
                    float u=k/41f;
                    V origin=V.Lerp(hit,motion.bowl-Y*span,S(122,126,f));
                    course[k]=V.Lerp(origin,motion.bowl,u)+Rad(i*2.43f+f*.24f-u*3.29f)*(.04f+.083f*u+.052f*Sin(PI*u+r.x));
                }
                Ribbon(42,i%3==0?.028f:.008f,i%3==0?surf:crest,.84f*S(120,121.4f,f),5);
            }
        }
        void Seat(float f,V7Performance rig){
            V basePt=rig.Point("tail.004")-Y*.086f;
            for(int j=0;j<7;j++){
                for(int k=0;k<48;k++){
                    float u=k/47f;
                    course[k]=basePt-Y*(basePt.y-.016f)*(1-u)+Rad(j*2.4f+f*.17f+u*5.6f)*(.12f+.22f*Pow(2*u-1,2));
                }
                Ribbon(48,j%2==0?.093f:.034f,j%2==0?surf:crest,.74f,5);
            }
            Halo(basePt,.206f,.021f,crest,.81f,.04f,f,.035f,5);
            Halo(basePt-Y*.028f,.272f,.012f,white,.46f,.05f,f);
            Dot(basePt,.44f,surf,.39f);
        }
    }
}
