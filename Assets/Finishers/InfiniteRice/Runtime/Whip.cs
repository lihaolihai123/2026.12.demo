using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace InfiniteRice
{
    internal sealed partial class V7Performance
    {
        // Authored in output frames (60 Hz). Interpolate the *direction* of each
        // link, preserving bind lengths, stretch and roll from the rig.
        static readonly float[,] Whip={
        //   n    hip    2    3    4    5    6  fin delta
            {170, -39, -49, -52, -35,   0,  43,   0},
            {181, -35, -53, -63, -45,  -1,  42,   5},
            {195, -49, -73, -84, -61, -14,  30,   9},
            {208, -62, -81, -90, -65, -19,  22,  10},
            {214, -63, -85, -92, -67, -21,  16,   7},
            {217, -59, -86, -94, -69, -24,  12,   3},
            {220, -47, -78, -95, -76, -32,   4,  -3},
            {224, -22, -55, -85, -86, -50,  -6, -10},
            {228,   2, -19, -55, -79, -63, -20, -19},
            {232,  11,   6, -19, -51, -60, -31, -29},
            {235,   8,   6,  -7, -28, -43, -16, -21},
            {237,   1,   1,  -8, -19, -20,   2, -10},
            {238,  -3,   0,  -7, -16, -11,  12,  -3},
            {239,  -6,  -2,  -7, -12,  -2,  19,   0},
            {240,  -8,  -3,  -4,  -5,   5,   7, -13},
            {241, -10,  -4,   0,   4,   7,  -4, -24},
            {242, -12,  -5,   2,  12,   8,  -8, -30},
            {244, -17, -10,   5,  21,  18,   9, -25},
            {247, -22, -14,   4,  26,  45,  61,  -7},
            {250, -24, -15,   0,  23,  57,  88,  11},
            {253, -20, -11,  -2,  15,  46,  85,  15},
            {257, -16,  -9,  -3,  12,  31,  61,   1},
            {263, -18, -16,  -8,  10,  33,  57,  -4},
            {274, -29, -35, -30,  -4,  29,  62,   2},
            {290, -38, -50, -52, -31,  12,  51,   0}
        };
        static readonly float[,] HipRise={
            {170,-.018f},{179,-.046f},{197,-.171f},{211,-.219f},{215,-.226f},
            {218,-.222f},{222,-.201f},{228,-.122f},{232,-.054f},{239,.065f},
            {242,.106f},{246,.133f},{248,.130f},{253,.111f},{260,.014f},{267,-.095f},
            {273,-.112f},{286,-.016f}
        };
        static float Blend(float a,float b,float n)=>SmoothStep(0,1,InverseLerp(a,b,n));
        internal static float Curve(float[,] track,float n,int col=1){
            int last=track.GetLength(0)-1,i=0;
            while(i+1<last&&n>track[i+1,0])i++;
            float Slope(int l,int r)=>(track[r,col]-track[l,col])/(track[r,0]-track[l,0]);
            float Tangent(int k){
                if(k==0||k==last)return 0;
                float x=Slope(k-1,k),y=Slope(k,k+1);
                return x*y<=0?0:2*x*y/(x+y);
            }
            float t=InverseLerp(track[i,0],track[i+1,0],n), d=track[i+1,0]-track[i,0];
            return SmoothStep(track[i,col],track[i+1,col],t)
                +d*t*(1-t)*((1-t)*Tangent(i)-t*Tangent(i+1));
        }
        static readonly float[] Resistance={14,8,-9,-18,-6,18,11};
        readonly Transform[] links=new Transform[7];
        readonly Transform[,] legs=new Transform[2,3];
        readonly Q[] flat=new Q[2], turns=new Q[7];
        readonly V[] wake=new V[97];
        readonly Transform[,] blades=new Transform[2,2];
        internal V Wake(float f){
            float x=Clamp((f-108)*8,0,96);
            int i=Min(95,(int)x);
            return V.Lerp(wake[i],wake[i+1],x-i);
        }
        static readonly Q Cant=Q.AngleAxis(-17,V.forward);
        static readonly V Rise=new(.13941f,1.23149f,1.235f);
        internal V ContactPoint {
            get {
                Shot shot=Read(120);
                return shot.bowl+V.up*.0306f+shot.turn*(new V(.0093f,.0025f,-.0645f)*shot.size);
            }
        }
        void Calibrate(){
            var saved=actor.position;
            actor.position=V.up*.0306f;
            KeyPose(1);
            for(int i=0;i<2;i++){
                string s=i==0?".L":".R";
                legs[i,0]=rig["足"+s];legs[i,1]=rig["ひざ"+s];legs[i,2]=rig["足首"+s];
                flat[i]=legs[i,2].rotation;
                blades[i,0]=rig["tail_a"+s+".001"];blades[i,1]=rig["tail_a"+s+".002"];
            }
            for(int j=0;j<7;j++)links[j]=rig["tail.00"+(j+1)];
            // Build the edge history once. Scrubbing backwards must produce the
            // same wake as playing at speed. No runtime mesh reads are required.
            for(int i=0;i<wake.Length;i++){
                float f=108+i*.125f;
                KeyPose(f);Drive(2*f-1);
                wake[i]=V.Lerp(blades[0,1].position,blades[1,1].position,.39f);
            }
            actor.position=saved;
            KeyPose(1);
        }
        void Drive(float n){
            var pelvis=rig["全ての親"];
            if(n>=489){
                if(n<=519){
                    float settle=Pulse(n,496,4.3f)-.34f*Pulse(n,503,3.9f);
                    pelvis.position-=V.up*(.046f*settle);
                    for(int j=0;j<6;j++){
                        float move=Pulse(n-j*.64f,496,4.3f)-.41f*Pulse(n-j*.64f,503,3.1f);
                        var link=links[j];
                        link.rotation=Q.AngleAxis(move*(j==1?7:j==3?-13:j==4?6:0),V.forward)*link.rotation;
                    }
                    for(int j=0;j<2;j++){
                        float weight=Pulse(n-j*1.8f,500,4)-.36f*Pulse(n-j,506,2.5f);
                        legs[j,0].rotation=Q.AngleAxis((-6.5f+1.5f*weight)*(1-Blend(509,519,n)),V.right)*legs[j,0].rotation;
                        legs[j,2].rotation=Q.AngleAxis(-14*weight,V.right)*legs[j,2].rotation;
                    }
                }
                return;
            }
            V h=pelvis.position;
            h.x+=-.032f*Pulse(n,115,8)+.039f*Pulse(n,132,9)-.025f*Pulse(n,207,11)+.014f*Pulse(n,230,8);
            h.y=Lerp(h.y,Curve(HipRise,n),Blend(170,181,n));
            h.y-=.011f*Pulse(n,143,5);
            pelvis.position=h;
            var back=rig["上半身"];
            float coil=Pulse(n,211,14),reaction=Pulse(n,243.5f,3.2f);
            back.rotation=Q.Euler(-4*coil+6*reaction-3*Pulse(n,250,5),-7*coil+5*Pulse(n,229,7),3*reaction)*back.rotation;
            for(int j=0;j<2;j++)Plant(n,j);
            if(n<=170)return;
            float mix=Blend(170,181,n);
            for(int j=0;j<6;j++){
                V v=links[j+1].position-links[j].position;
                float angle=Atan2(v.y,v.z)*Rad2Deg;
                turns[j]=Q.AngleAxis((angle-Curve(Whip,n,j+1))*mix,V.right)*links[j].rotation;
            }
            turns[6]=Q.AngleAxis(-Curve(Whip,n,7)*mix,V.right)*links[6].rotation;
            // Flex reaches the narrow peduncle first. The belly keeps moving
            // into the load, then it uncoils with the blades still trailing.
            float load=Blend(239,242.3f,n)*(1-Blend(242.3f,247.5f,n));
            for(int j=0;j<7;j++)
                links[j].rotation=Q.AngleAxis(load*Resistance[j],V.right)*turns[j];
            for(int i=0;i<2;i++){
                float phase=n-i*1.31f;
                float push=Pulse(phase,241.15f,1.86f), release=Pulse(phase,246.1f,2.7f);
                float drag=Pulse(phase,226,6.5f);
                var l=blades[i,0];var r=blades[i,1];
                l.rotation=Q.Euler(12*push-9*release+7*drag,0,(i==0?-1:1)*(17*push-11*release+4*drag))*l.rotation;
                r.rotation=Q.Euler(10*Pulse(phase,242,1.98f)-9*Pulse(phase,247,2.55f),0,
                    (i==0?-1:1)*(12*Pulse(phase,242,2.1f)-12*Pulse(phase,249,2.7f)))*r.rotation;
            }
        }
        void Plant(float n,int j){
            var thigh=legs[j,0]; var knee=legs[j,1];var foot=legs[j,2];
            float s=j==0?1:-1;
            float step=Blend(109+17*j,125+17*j,n);
            float raise=Sin(PI*step),roll=Blend(224+j,233+j,n);
            float air=Blend(231+j,240+j,n)*(1-Blend(256,264,n));
            V pivot=new V(.068f*s,.13395f,.016f)+new V(.106f*s,0,.045f*s)*step;
            V front=new V(.015f*s,-.13335f,-.129f);
            Q turn=Q.AngleAxis(-17*roll-7*raise,V.right);
            V wanted=pivot+V.up*(.052f*raise+.0008f*roll+.002f*Pulse(n,263,1.7f))+front-turn*front;
            // A staggered tuck keeps the foot arcs legible in the low-angle shot.
            float tuck=Pulse(n-j*1.5f,247,6.4f)*air;
            V aim=V.Lerp(wanted,foot.position,air)+new V(0,j==1?.042f:.011f,j==1?.049f:-.033f)*tuck;
            Q face=Q.AngleAxis(-9*tuck,V.right)*Q.Slerp(turn*flat[j],foot.rotation,air);
            V v=knee.position-thigh.position,w=foot.position-knee.position;
            V axis=(aim-thigh.position).normalized;
            float length=Min(v.magnitude+w.magnitude-.0001f,(aim-thigh.position).magnitude);
            float d=(length*length+v.sqrMagnitude-w.sqrMagnitude)/(2*length);
            V pole=V.ProjectOnPlane(new V(s*Lerp(.05f,.38f-.26f*Blend(134,150,n)*(1-Blend(216,234,n)),step),0,-1),axis).normalized;
            V joint=axis*d+pole*Sqrt(Max(0,v.sqrMagnitude-d*d));
            thigh.rotation=Q.FromToRotation(v,joint)*thigh.rotation;
            knee.rotation=Q.FromToRotation(foot.position-knee.position,axis*length-joint)*knee.rotation;
            foot.rotation=face;
        }
        // Maintain the launch velocity at the fingers while keeping the apex
        // below the upper edge of the closer, uninterrupted camera move.
        static float CappedArc(float t){
            float h=5.3f*t*(1-t);
            return h/Pow(1+Pow(h/.57f,3),1f/3f);
        }
        void Flight(float f,ref Shot b){
            b.size=.77f;

            float n=2*f-1;
            if(n<153){
                // Draw the bowl in under the chin before the two handed throw.
                float gather=Blend(64,84,n)*(1-Blend(108,143,n));
                b.bowl.x=Lerp(b.bowl.x,-.004f,gather);
                b.bowl.y+=.017f*gather;
                if(n>=136){
                    float t=Clamp01((n-143)/10);
                    float loaded=Lerp(.959f,camera[152].bowl.y,.33f*t+.08f*t*t+.59f*t*t*t);
                    loaded-=.008f*Pulse(n,143,1.55f);
                    b.bowl.y=Lerp(b.bowl.y,loaded,Blend(136,143,n));
                }
                return;
            }
            // Spin about the combined centre of mass. The same curve drives the
            // fingertips, the first splash, the grain scatter and the actual prop.
            const float off=.146f*.77f;
            V start=camera[152].bowl+V.up*off;
            V finish=Rise+Cant*V.up*off;
            if(n<239){
                float t=(n-153)/86;
                V c=V.Lerp(start,finish,t)+V.up*(CappedArc(t));
                c+=new V(.045f,0,.099f)*t*Exp(-8*t);
                b.turn=Q.Slerp(Q.identity,Cant,t)*Q.AngleAxis(-360*t,V.right)*Q.Slerp(camera[152].turn,Q.Euler(0,-102,0),t);
                b.bowl=c-b.turn*V.up*off;
                return;
            }
            float dt=n-239;
            float phase=Blend(0,9.6f,dt);
            // Remain in the low-angle two-shot until the overhead cut.
            float height=dt<=5?.039f*dt+.0135f*dt*dt:
                .5325f+1.02f*(1-Exp(-.171f*(dt-5)))+.092f*(dt-5)*Blend(5,11,dt);
            // Resolve the first part of the stroke against the two load patches.
            height+=.0028f*Blend(0,.15f,dt)*(1-Blend(.30f,.66f,dt))-.009f*Blend(.5f,1,dt)*(1-Blend(1,3,dt));
            V center=finish+new V(-.07f,0,.064f)*Blend(0,9,dt)+V.up*height;
            b.turn=Q.Slerp(Cant,Q.identity,phase)*Q.AngleAxis(-180*phase,V.right)*Q.Euler(0,-102,0);
            b.bowl=center-b.turn*V.up*off;
        }
    }
}
