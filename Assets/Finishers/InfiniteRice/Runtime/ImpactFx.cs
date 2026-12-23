using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static InfiniteRice.Sculpt;

namespace InfiniteRice
{
    internal sealed partial class Brine
    {
        void Land(float f,V7Performance.Shot shot){
            V p=shot.bowl;
            if(f<334){
                float pressure=Window(f,299,334,3);
                float speed=S(301,334,f);
                for(int i=0;i<134;i++){
                    V r=random[i];
                    float t=R(r.x-f*.024f-speed*.32f);
                    V q=p+Y*(2.6f+t*23)+Rad(i*2.4f)*(7.4f+4.9f*r.z);
                    float length=(2+6*r.y)*(.71f+speed*.6f);
                    course[0]=q;course[1]=q+Y*length*.41f;course[2]=q+Y*length;
                    Ribbon(3,.018f+.035f*r.z,i%6==0?warm:crest,Sin(t*PI)*pressure*.57f);
                }
                float wake=S(300,326,f);
                Halo(p+Y*(2.01f+wake),6.53f+1.62f*wake,.098f,crest,pressure*.46f,.021f,0,.0035f,5);
                return;
            }

            float dt=f-334;
            if(dt<19){
                // The foot meets the stone at f334. The white core lasts only
                // through the initial fracture and cools into a low blue wake.
                float rad=3.17f+dt*.795f;
                float life=1-S(11,14,dt);
                float sharp=Exp(-.54f*dt);
                Halo(Y*(.086f+.16f*S(0,6,dt)),rad,.078f+.046f*sharp,
                    Color.Lerp(crest,white,sharp),life*(.71f+.16f*sharp));
                if(dt>3){
                    float tail=Window(dt,3,19,3);
                    Halo(Y*.119f,3.35f+(dt-3)*.686f,.134f,crest,tail*.34f,0,0,0,5);
                }
            }

            // Curl the spray upward behind the bowl, below the gold inlays in front.
            if(dt<38){
                for(int i=0;i<223;i++){
                    V r=random[i];
                    float t=(dt-1.4f-4.6f*r.x)/(12+18*r.y);
                    if(t<0||t>1)continue;
                    V vec=Rad(i*2.4f);
                    float rear=S(-.83f,.23f,vec.z);
                    float range=8.45f+11*r.z;
                    float jump=(.83f+5.3f*r.x)*(.22f+.78f*rear);
                    float a=Sin(t*PI)*(.45f+.55f*rear);
                    V at=vec*(3.73f+t*range)+Y*(.153f+4*t*(1-t)*jump);
                    float depth=V.Dot(at-eye,forward);
                    a*=S(.82f,3.7f,depth);
                    Mark(at,.52f+1.81f*r.y,.45f+.98f*r.z,i%4==0?crest:Ivory,a*.52f,2,i);
                    if(i%2==0&&depth>=3){
                        for(int j=0;j<7;j++){
                            float u=Max(0,t-.19f*j/6);
                            course[j]=vec*(3.73f+u*range)+Y*(.153f+4*u*(1-u)*jump);
                        }
                        Ribbon(7,.024f+.085f*r.z,i%4==0?white:surf,a*.83f);
                    }
                }
                for(int i=0;i<435;i++){
                    V r=random[236+i],vec=Rad(i*2.4f);
                    float t=(dt-1.9f-6*r.x)/(11+18*r.y);
                    if(t<0||t>1)continue;
                    float rear=S(-.93f,.31f,vec.z);
                    float rad=3.76f+t*(11.42f+14*r.z);
                    float peak=(1.55f+7.17f*r.x)*(.29f+.71f*rear);
                    V at=vec*rad+Y*(.15f+4*t*(1-t)*peak-3.31f*t*t);
                    float a=S(.87f,3.2f,V.Dot(at-eye,forward))*Window(t,0,.99f,.16f)*S(-3.1f,-2.7f,at.y);
                    Mark(at,.029f+.064f*r.y,.034f+.095f*r.z,i%6==0?warm:crest,a,1,i+t*7);
                }
            }
            if(f>350){
                Steam(f,p,shot.size,S(350,358,f)*.52f);
                for(int i=0;i<98;i+=2){
                    RiceFinisher.SeaFlight(i,out V hit,out float launch,out float duration);
                    float age=f-launch-duration;
                    if(age<0||age>10)continue;
                    float t=age*.1f;
                    Halo(hit+Y*.063f,.13f+Sqrt(t)*1.31f,.095f*(1-t),crest,.86f*(1-t));
                    for(int j=0;j<6;j++){
                        V seed=random[739+i*6+j];
                        float u=age/(4+4*seed.x);
                        if(u>1)continue;
                        V drop=hit+Rad(j*2.4f+i)*u*(.65f+seed.y)+Y*(.04f+4*u*(1-u)*(.23f+1.21f*seed.z));
                        Mark(drop,.075f,.21f,crest,1-S(.63f,1,u),1,.38f*Sin(j));
                    }
                }
            }
        }
    }
}
