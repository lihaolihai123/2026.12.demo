using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static InfiniteRice.Sculpt;
using static InfiniteRice.V7Performance;

namespace InfiniteRice
{
    internal sealed partial class Brine
    {
        static float Breach(float f,int sign)=>E((f-(sign>0?207:211))/(sign>0?36:34));
        public static float WhaleLife(float f,int sign){
            float u=Breach(f,sign);
            return S(0,.135f,u)*(1-S(.84f,1,u));
        }
        public static float WhaleLength(float f,int sign){
            return (sign>0?.133f:.121f)-.024f*Breach(f,sign);
        }
        public static V WhaleOffset(float f,int sign){
            float u=Breach(f,sign);
            float x=sign*(.081f+.174f*u+.114f*Sin(PI*u));
            if(sign>0)x-=.122f*S(.45f,.87f,u);
            float z=sign*(.215f-.438f*u)+(sign>0?-.024f:.026f)*Sin(2*PI*u);
            float y=.052f+(sign>0?.191f:.208f)*Sin(PI*u)+.034f*u;
            return new V(x,y,z);
        }
        public static Q WhaleTurn(float f,int sign){
            V t=WhaleOffset(f+.08f,sign)-WhaleOffset(f-.08f,sign);
            if(t.sqrMagnitude<1e-10f)return Q.identity;
            V side=V.Cross(t,Y).normalized;
            V dorsal=V.Cross(side,t).normalized;
            float roll=16*Sin(Tau*Breach(f,sign)+sign);
            return Q.LookRotation(side,dorsal)*Q.AngleAxis(roll,X);
        }

        // Split strips into visible runs before making camera-facing geometry.
        // A strip passing behind the near plane otherwise opens into a full-screen wedge.
        readonly V[] skyLine=new V[96];
        void SkyTrail(int count,float width,Color tint,float opacity,float scale){
            if(opacity<.002f)return;
            int n=0;float peak=1;
            for(int i=0;i<=count;i++){
                V p=i<count?skyLine[i]:default;
                float depth=i<count?V.Dot(p-eye,forward)/scale:0;
                bool visible=depth>.27f;
                if(i>0&&i+1<count&&visible){
                    V a=V.Cross(p-eye,p-skyLine[i-1]);
                    V b=V.Cross(p-eye,skyLine[i+1]-p);
                    if(V.Dot(a,b)<0)visible=false;
                }
                if(visible){
                    peak=Min(peak,S(.15f,.31f,depth));
                    course[n++]=p;
                }else{
                    if(n>=4)Ribbon(n,width,tint,opacity*peak,5);
                    peak=1;n=0;
                }
            }
        }

        void Sky(float f,Shot shot){
            V p=shot.bowl;float sc=Max(.01f,shot.size);
            if(f<183){
                float speed=1-S(166,181,f);
                float flare=S(152,157,f)*(1-S(168,175,f));
                float tunnel=f>=157&&f<168?1:0;
                // The wake follows the bowl. In the low-angle view two trailing
                // sheets peel to the outside of the rim, leaving the mound exposed.
                V lateral=V.ProjectOnPlane(right,Y).normalized;
                V broad=V.Cross(Y,lateral);
                for(int j=0;j<12;j++){
                    float sign=j%2==0?1:-1;
                    for(int k=0;k<48;k++){
                        float t=k/47f;
                        float theta=j*2.43f+f*.157f-t*3.8f;
                        V cork=Rad(theta)*(.18f*(1.02f-.63f*t+.20f*Sin(t*7+j)));
                        V curtain=sign*lateral*(.19f+t*.48f+.02f*Sin(theta))+
                            broad*(.019f*(j-6)+.081f*Sin(theta+.4f));
                        V offset=V.Lerp(cork,curtain,flare);
                        V path=offset-Y*(.131f+t*2.91f);
                        // Split the plume at the sides of the lip rather than
                        // dragging its lower edge across the visible face.
                        if(tunnel>0){
                            float w=.178f+.52f*t+.019f*Sin(theta);
                            float fall=.021f*(j-6)+.072f*Sin(theta+.4f);
                            path=-Y*.125f+right*(sign*w)+up*fall-forward*(t*2.9f);
                        }
                        skyLine[k]=p+sc*path;
                    }
                    SkyTrail(48,sc*(.009f+.004f*(j%3)),j%3==0?crest:surf,speed*(.68f-.27f*tunnel),sc);
                }
                for(int i=0;i<176;i++){
                    V r=random[i];float t=R(r.z+f*(.045f+.024f*r.y));
                    V a=p+sc*(Rad(Tau*r.x)*(.268f+r.y*r.y*1.27f)+Y*(2.14f-t*4.18f));
                    // Ambient streaks and incoming cloud droplets travel DOWN in vessel space.
                    float depth=V.Dot(a-eye,forward)/sc;
                    if(depth<.18f)continue;
                    course[0]=a;course[1]=a+Y*.081f*sc;course[2]=a+Y*((.115f+.55f*r.y)*sc);
                    Ribbon(3,sc*(.0015f+.0032f*r.y),i%3==0?white:crest,speed*.46f*Sin(t*PI)*S(.18f,.35f,depth));
                }
                float burst=S(166,178,f);
                for(int j=0;j<3;j++)Halo(Y*(31.76f+j*.22f),burst*(3.56f-.49f*j),Min(.053f,.18f*burst),white,Sin(PI*burst)*.52f,.04f,1,.012f,4);
                for(int i=0;i<159;i++){
                    V r=random[i];float t=R(f*.035f+r.z);
                    V loc=Y*(p.y+.75f-2.67f*t)+Rad(i*2.4f)*(.64f+r.y*1.72f);
                    float dep=V.Dot(loc-eye,forward);
                    if(dep<.25f)continue;
                    Color ice=Color.Lerp(new Color(.16f,.31f,.59f),white,S(166,173,f));
                    Dot(loc,Min(dep*.38f,.09f+r.x*.85f),ice,Window(f,144,178,7)*Sin(PI*t)*.285f,2);
                }
            }
            float sw=Window(f,181,230,7);
            if(sw>0){
                for(int i=0;i<23;i++){
                    float angle=i*1.0472f+.105f*Sin(i*1.2f);
                    for(int j=0;j<85;j++){
                        float t=j/84f;
                        float rad=(.099f+t*t*(2.82f+random[i].x*2))*sc;
                        float theta=angle+t*3.48f+f*.076f;
                        skyLine[j]=p+Rad(theta)*rad+Y*((.20f+.26f*Sin(t*5+i*.09f)-.45f*t+.019f*Sin(j*.28f+i))*sc);
                    }
                    SkyTrail(85,sc*(.007f+.034f*random[i].z),i%5==0?warm:i%3==0?crest:white,.208f*sw,sc);
                }
                for(int i=0;i<355;i++){
                    V r=random[i];float u=R(r.x-f*.026f);
                    float angle=(i%6)*1.0472f+u*3.48f+f*.076f;
                    V loc=p+(Rad(angle)*(.11f+u*u*3.36f)+Y*(.206f+.298f*Sin(u*4.4f)+r.y*.189f-.49f*u))*sc;
                    float dep=V.Dot(loc-eye,forward);
                    if(dep<.18f*sc)continue;
                    Dot(loc,Min(dep*.19f,(.018f+.225f*u*u)*sc),white,sw*.21f*Sin(PI*u),2);
                }
            }
            if(f<184)return;
            Steam(f,p,sc,.34f);
            float wide=S(201,222,f);
            for(int j=0;j<3;j++){
                float spin=f*.026f+j*.57f;
                Halo(p+Y*.116f*sc,(.237f+.031f*j)*sc,sc*(j==1?.0034f:.0011f),j==1?crest:warm,wide*.69f,.19f,spin);
            }
            for(int i=0;i<93;i++){
                V r=random[i];float t=R(r.y-.038f*f);
                var grain=p+sc*(Rad(Tau*r.x+t*1.53f)*(.083f+.42f*t)+Y*(.25f+.23f*t+r.z*.123f));
                float dep=V.Dot(grain-eye,forward);
                float intensity=Sin(t*PI)*S(.15f,.47f,dep/sc);
                if(intensity<=.002f)continue;
                Dot(grain,.0034f*sc,i%5==0?warm:white,intensity*.62f);
                if(i%11==0)Star(grain,.013f*sc,intensity*.84f,white);
            }
            for(int side=-1;side<=1;side+=2){
                float life=WhaleLife(f,side);
                if(life<.001f)continue;
                for(int k=0;k<3;k++){
                    for(int i=0;i<44;i++){
                        float u=i/43f;float past=f-u*6.6f;
                        Q turn=WhaleTurn(past,side);
                        V tail=turn*new V(-.51f,-.054f,.098f*(k-1));
                        V pos=WhaleOffset(past,side)+WhaleLength(past,side)*tail*WhaleLife(past,side);
                        skyLine[i]=p+sc*(pos+Y*(.004f*k+.007f*Sin(u*12+k+f*.38f)));
                    }
                    SkyTrail(44,sc*(k==0?.013f:.0034f),k==0?surf:crest,life*.81f,sc);
                }
            }
            Star(p+sc*(Y*.147f-X*.13f-Z*.131f),.071f*sc,.68f*Pulse(f,235,5),white);
        }
    }
}
