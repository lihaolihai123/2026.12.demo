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
        void SeatCamera(float f,ref Shot lens){
            lens.eye=Q.AngleAxis(14,Y)*(lens.eye+new V(.13f,.085f,.02f));
            lens.aim=(new V(.116f,.945f,.02f)-lens.eye).normalized;
            lens.mm*=.82f;
        }
        void ActionCamera(float f,ref Shot lens){
            lens.eye.y+=.0306f;
            if(f<34){
                lens.mm*=.925f-.065f*S(15,33,f);
                lens.aim=(lens.aim+.008f*Y).normalized;
            }
            if(f>=34&&f<52){
                lens.mm*=.81f;
                lens.aim=(lens.aim+Y*(.008f-.025f*S(35,50,f))).normalized;
            }
            if(f<70)return;
            float n=f*2-1;
            float turn=37f*(1-S(156,196,n));
            Q orbit=Q.AngleAxis(turn,Y);
            lens.eye=orbit*lens.eye;
            lens.aim=orbit*lens.aim;
            lens.up=orbit*lens.up;
            lens.mm*=1-.044f*Pulse(n,167,14);
            if(n>=232){
                float w=S(232,244,n);
                float track=S(243,260,n);
                var follow=rig.Read(f).bowl+Y*.0306f;
                var lockOn=V.Lerp(new V(-.035f,1.148f,.52f),follow-Y*.21f,track);
                lens.aim=V.Slerp(lens.aim,(lockOn-lens.eye).normalized,w);
                lens.mm*=1-.23f*Pulse(n,249,5.5f)-.075f*Pulse(n,239,5);
            }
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
