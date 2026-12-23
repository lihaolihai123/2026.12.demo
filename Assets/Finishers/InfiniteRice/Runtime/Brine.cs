using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static InfiniteRice.Sculpt;
using static InfiniteRice.V7Performance;

namespace InfiniteRice
{
    // The particles are pure functions of show time. No history is needed to scrub
    // in reverse, skip a shot, or sample a remote playhead after joining an event.
    internal sealed class Brine
    {
        readonly Sculpt m=new();
        readonly Mesh mesh;
        readonly Transform cam;
        readonly Vector3[] course=new Vector3[170];
        readonly Color surf=new(.065f,.62f,1.36f), crest=new(.51f,1.18f,1.52f), white=new(1.3f,1.23f,.97f), warm=new(1.6f,.77f,.188f);
        readonly Vector3[] random=new Vector3[2800];
        public Brine(Mesh output,Transform lens){
            mesh=output;mesh.MarkDynamic();mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            cam=lens;var seed=new Seed(53174);
            for(int i=0;i<random.Length;i++)random[i]=new V(seed.One(),seed.One(),seed.One());
        }
        V right,up,eye,forward;
        static float R(float t)=>Repeat(t,1);
        static float E(float t)=>Clamp01(t);
        static float S(float a,float b,float f)=>SmoothStep(0,1,InverseLerp(a,b,f));
        static float Window(float f,float a,float b,float edge=3)=>S(a,a+edge,f)*(1-S(b-edge,b,f));
        void Mark(V p,float w,float h,Color c,float alpha,int type=0,float angle=0){
            if(alpha<=.002f||w<=0||h<=0)return;
            V u=(right*Cos(angle)+up*Sin(angle))*w;
            V v=(up*Cos(angle)-right*Sin(angle))*h;
            c.a=alpha;int q=m.Count;
            m.v.Add(p-u-v);m.v.Add(p+u-v);m.v.Add(p+u+v);m.v.Add(p-u+v);
            m.n.Add(new V(-1,-1,type));m.n.Add(new V(1,-1,type));m.n.Add(new V(1,1,type));m.n.Add(new V(-1,1,type));
            for(int k=0;k<4;k++)m.color.Add(c);
            m.Face(q,q+1,q+2,q+3);
        }
        void Dot(V p,float size,Color c,float a,int type=0)=>Mark(p,size,size,c,a,type);
        void Ribbon(int count,float half,Color color,float a,int mode=4,bool taper=true){
            if(a<.001f||half<=0)return;
            V old=default;
            for(int i=0;i<count;i++){
                var point=course[i];float u=(float)i/(count-1);
                V dir=course[Min(i+1,count-1)]-course[Max(0,i-1)];
                V r=V.Cross(point-eye,dir).normalized;
                if(V.Dot(old,r)<0)r=-r;
                old=r;
                float z=taper?Sin(u*PI):1;
                float w=half*(taper?.14f+.86f*z:1);
                color.a=a*z;
                int q=m.Count;
                m.v.Add(point-r*w);m.v.Add(point+r*w);
                m.n.Add(new V(-1,u,mode));m.n.Add(new V(1,u,mode));
                m.color.Add(color);m.color.Add(color);
                if(i>0)m.Face(q-2,q-1,q+1,q);
            }
        }
        void Halo(V p,float radius,float width,Color color,float a,float tilt=0,float yaw=0,float extra=0,int mode=4){
            if(radius<=0||a<=.002f)return;
            for(int j=0;j<=100;j++){
                float phi=j*Tau/100;
                course[j]=p+radius*(Rad(phi)*(1+Sin(phi*13+yaw)*extra)+Y*(tilt*Sin(phi+yaw)+extra*Cos(phi*23)));
            }
            Ribbon(101,width,color,a,mode,false);
        }
        void Star(V p,float size,float a,Color c){Dot(p,size*2.12f,c,a*.26f);Mark(p,size,size,c,a,3,.15f);}
        void Steam(float f,V p,float sc,float strength){
            for(int i=0;i<74;i++){
                V r=random[i];
                float t=R(f*(.011f+.012f*r.z)+r.x);
                var center=p+sc*(Rad(i*2.4f+t*1.5f)*(.025f+.102f*r.y)+Y*(.234f+t*.31f)+X*(.064f*t+.03f*Sin(8*t+i)));
                Mark(center,(.043f+t*.11f)*sc,(.09f+t*.14f)*sc,white,Sin(t*PI)*.046f*strength,2,Sin(i+t*9)*.45f);
            }
        }
        void Terrace(float f,V7Performance rig,V7Performance.Shot motion){
            V p=motion.bowl;float sc=motion.size;
            if(f<87)Steam(f,p,sc,1-S(72,87,f));
            for(int i=0;i<170;i++){
                V r=random[i];
                V pos=Rad(Tau*r.x+f*.0025f)*(.46f+3.5f*r.y)+Y*(.08f+R(r.z+f*.0017f)*2.48f);
                float b=Pow(.5f+.5f*Sin(f*.105f+i),4);
                if(i%7==0)Star(pos,.031f,b*.68f,white);
                else Dot(pos,.006f+r.x*.021f,white,.51f*b);
            }
            if(f<77){
                float sparkle=Pulse(f,24,5)+Pulse(f,53,4);
                Star(p+new V(-.145f,.148f,-.12f)*sc,.044f,sparkle,white);
                for(int i=0;i<4;i++){
                    float u=R(f*.014f+i*.23f);
                    V a=p+sc*(Y*(.32f+.163f*u)+Rad(2*f*.018f+i*6.3f)*.068f);
                    Star(a,.012f,Sin(u*PI)*.45f,warm);
                }
            }
            if(f>=76&&f<131){
                float build=Window(f,91,125,12);
                for(int side=-1;side<=1;side+=2){
                    for(int i=0;i<42;i++){
                        float t=i/41f;
                        float k=t*6;int j=Min(5,(int)k);
                        V a=V.Lerp(rig.Point(Tails[j]),rig.Point(Tails[j+1]),k-j);
                        course[i]=a+(Y*Sin(t*8-f*.188f)+X*side*Cos(t*8-f*.188f))*(.057f+.025f*t)+Y*.053f;
                    }
                    Ribbon(42,.053f,surf,build*.74f,5);
                    Ribbon(42,.008f,crest,build*.72f);
                }
                V tip=rig.Point(Tails[6]);
                Dot(tip,.49f,surf,build*.36f);
                float fire=Pulse(f,120.65f,.9f);
                V hit=new V(.1228f,1.2571f,1.1934f);
                Star(hit,.285f,fire*.68f,white);
                Dot(hit,.46f,crest,fire*.42f);
                for(int i=0;i<315;i++){
                    var r=random[i];float t=(f-111-r.x*8)/18;
                    if(t<0||t>1)continue;
                    float s=r.x;
                    V from=V.Lerp(new V(.13f,.16f,.955f),hit,S(0,1,s));
                    V d=Rad(i*2.4f)*(.13f+.97f*r.y)+Y*(.48f+1.74f*r.z)+Z*(.39f+r.y*.38f);
                    V loc=from+d*t-Y*(1.19f*t*t);
                    Mark(loc,.005f+r.x*.016f,.012f+r.y*.041f,i%4==0?white:crest,Sin(PI*t)*.91f,1,-V.Dot(d,right)*.62f);
                }
                for(int l=0;l<11;l++){
                    var r=random[l];
                    for(int i=0;i<36;i++){
                        float t=i/35f;
                        float a=Lerp(-.64f,1.02f,t)+.116f*(f-120);
                        course[i]=hit+X*(r.x-.5f)*.44f+Z*(Sin(a)*(.86f+.35f*r.z))+
                            Y*(Cos(a)*(.94f+.14f*r.y)-1.02f+.74f*(a+.2f))+.036f*Rad(t*20+l);
                    }
                    Ribbon(36,l%4==0?.085f:.021f,l%2==0?surf:crest,Window(f,112,127,5)*.67f,5);
                }
                if(f>=120){
                    float t=(f-120)/12;
                    Halo(hit+Y*t,.045f+t*1.04f,.041f,crest,1-t,.095f);
                    Halo(hit+Y*t*.21f,.09f+t*1.5f,.016f,white,1-t);
                    for(int i=0;i<5;i++)Jet(p,motion,2.1f*S(120,126,f),.129f,f,i,1,.024f);
                }
            }
            if(f>=245&&f<255){
                // A seat of flowing water underneath the curved tail.
                V pool=new V(.10f,.014f,.157f);
                for(int i=0;i<3;i++){
                    float t=R(i*.3333f+.033f*f);
                    Halo(pool,.23f+.65f*t,.016f+.012f*t,crest,.64f*Sin(PI*t),.002f,i,.015f);
                }
                for(int i=0;i<105;i++){
                    var r=random[i]; float t=R(r.x+.041f*f);
                    V pos=pool+Rad(i*2.4f+.84f*t+f*.02f)*(.3f+.28f*(1-t)+.23f*r.z)+Y*t*(.35f+.52f*r.y);
                    Mark(pos,.005f+.01f*r.y,.012f+.012f*r.z,crest,.91f*Sin(t*PI),1,-.27f);
                }
                for(int i=0;i<8;i++){
                    float v=i/8f;
                    for(int k=0;k<42;k++){
                        float t=k/41f;
                        var r=Rad(1.93f+t*4.81f+f*.089f+i*.3f);
                        course[k]=new V(.125f,.084f+.68f*t,.155f)+r*(.53f-.14f*t)+Y*(.06f*v+.064f*Sin(t*8+v));
                    }
                    Ribbon(42,i%3==0?.076f:.014f,i%3==0?surf:crest,.65f,5);
                }
            }
            if(f>250){
                V h=rig.Tip;
                float b=Pulse(f,262,1.9f);
                Star(h,.031f,b*.56f,white);
                float cmd=S(276,285,f);
                Dot(h,.124f,surf,cmd*.42f);Star(h,.043f,cmd*.81f,crest);
                for(int j=0;j<2;j++){
                    float t=E((f-280-j*2)/10);
                    Halo(h,t*.32f,.005f,crest,Sin(PI*t)*.59f,.48f,.7f*j);
                }
                for(int i=0;i<56;i++){
                    V r=random[i];float u=R(r.z+f*.038f);
                    V pt=h+Rad(i*2.4f+u*2)*(.158f*u)+Y*(u*(r.x-.64f)*.38f);
                    Dot(pt,.0036f,crest,cmd*Sin(PI*u),1);
                }
            }
        }
        static readonly string[] Tails={"tail.001","tail.002","tail.003","tail.004","tail.005","tail.006","tail.007"};
        void Jet(V p,V7Performance.Shot motion,float length,float radius,float f,int strand,float a,float width){
            for(int i=0;i<48;i++){
                float t=i/47f;
                course[i]=p-Y*(.112f+t*length)+Rad(strand*2.43f+f*.17f-t*3.8f)*radius*(1.02f-.63f*t+.26f*Sin(t*7+strand));
            }
            Ribbon(48,width*(.5f+.28f*(strand%3)),strand%3==0?white:surf,a*.77f,5);
        }
        void Sky(float f,V7Performance.Shot shot){
            var p=shot.bowl;float sc=shot.size;
            float speed=1-S(167,181,f);
            if(f<183){
                for(int i=0;i<12;i++)Jet(p,shot,2.9f,.195f,f,i,speed,.031f);
                for(int i=0;i<176;i++){
                    V r=random[i];float t=R(r.z+f*.066f);
                    V a=p+Rad(Tau*r.x)*(.229f+r.y*r.y*1.22f)+Y*(t*4.18f-2.34f);
                    course[0]=a;course[1]=a-Y*.081f;course[2]=a-Y*(.115f+.55f*r.y);
                    Ribbon(3,.002f+.0056f*r.y,i%3==0?white:crest,speed*.43f);
                }
                float burst=S(166,178,f);
                for(int j=0;j<3;j++)Halo(Y*(31.76f+j*.22f),burst*(3.56f-.49f*j),.08f,white,Sin(PI*burst)*.9f,.066f,1,.02f,5);
                for(int i=0;i<159;i++){
                    V r=random[i];
                    float t=R(f*.035f+r.z);
                    var loc=Y*(p.y+.75f-2.67f*t)+Rad(i*2.4f)*(.59f+r.y*1.72f);
                    Dot(loc,.09f+r.x*.91f,f>167?white:new Color(.25f,.415f,.733f),Window(f,144,178,7)*Sin(PI*t)*.37f,2);
                }
            }
            float sw=Window(f,181,230,7);
            if(sw>0){
                for(int i=0;i<27;i++){
                    float angle=i*1.0472f+.105f*Sin(i*1.2f);
                    for(int j=0;j<85;j++){
                        float t=j/84f;
                        float rad=(.09f+t*t*(2.82f+random[i].x*2))*sc;
                        float theta=angle+t*3.48f+f*.076f;
                        course[j]=p+Rad(theta)*rad+Y*((.195f+.285f*Sin(t*5+i*.09f)-.45f*t+.032f*Sin(j*.76f+i))*sc);
                    }
                    Ribbon(85,sc*(.009f+.056f*random[i].z),i%5==0?warm:i%3==0?crest:white,.265f*sw,5);
                }
                for(int i=0;i<355;i++){
                    V r=random[i];float u=R(r.x-f*.026f);
                    float angle=(i%6)*1.0472f+u*3.48f+f*.076f;
                    V loc=p+(Rad(angle)*(.11f+u*u*3.36f)+Y*(.206f+.298f*Sin(u*4.4f)+r.y*.189f-.49f*u))*sc;
                    Dot(loc,(.018f+.225f*u*u)*sc,white,sw*.21f,2);
                }
            }
            if(f>=184){
                Steam(f,p,sc,.43f);
                float wide=S(201,222,f);
                for(int j=0;j<3;j++){
                    float spin=f*.026f+j*.57f;
                    Halo(p+Y*.116f*sc,(.237f+.031f*j)*sc,sc*(j==1?.0045f:.0011f),j==1?crest:warm,wide*.85f,.24f,spin);
                }
                for(int i=0;i<281;i++){
                    V r=random[i];float t=R(r.y-.038f*f);
                    var grain=p+sc*(Rad(Tau*r.x+t*1.53f)*(.083f+.42f*t)+Y*(.25f+.23f*t+r.z*.123f));
                    Mark(grain,.0036f*sc,.0092f*sc,i%5==0?warm:white,Sin(t*PI)*.95f,1,i+f*.08f);
                    if(i%12==0)Star(grain,.018f*sc,Sin(t*PI),white);
                }
                for(int j=0;j<2;j++){
                    int side=j==0?1:-1;
                    for(int k=0;k<3;k++){
                        for(int i=0;i<44;i++){
                            float u=i/43f;
                            course[i]=p+sc*(WhaleOffset(f-u*10,side)-X*(.034f*side)+Y*(.006f*k+.013f*Sin(u*13+k)));
                        }
                        Ribbon(44,sc*(k==0?.024f:.004f),k==0?surf:crest,Window(f,208,244,5)*.88f,5);
                    }
                }
                Star(p+sc*(Y*.147f-X*.13f-Z*.131f),.087f*sc,.77f*Pulse(f,235,5),white);
            }
        }
        public static V WhaleOffset(float f,int sign){
            float t=E((f-205-(sign<0?1.7f:0))/39);
            return new V(sign*(.081f+.287f*t),.124f+.135f*Sin(t*PI)+.019f*sign,-.089f+.073f*Sin(t*4.8f+sign));
        }
        void Land(float f,V7Performance.Shot shot){
            var p=shot.bowl;float scale=shot.size;
            if(f<335){
                for(int i=0;i<154;i++){
                    V r=random[i];float t=R(r.x-.032f*f);
                    V q=p+Y*(2.5f+t*26)+Rad(i*2.4f)*(7.1f+4.6f*r.z);
                    course[0]=q;course[1]=q+Y*1.45f;course[2]=q+Y*(2+7*r.y);
                    Ribbon(3,.018f+.047f*r.z,i%4==0?warm:crest,Sin(t*PI)*Window(f,299,337,6)*.61f);
                }
                for(int i=0;i<4;i++){
                    float t=R(f*.052f+i*.25f);
                    Halo(p+Y*(.47f+9*t),3.96f+7.11f*t,.088f,crest,Sin(PI*t)*.48f,.034f,0,.017f,5);
                }
            }
            if(f<327)return;
            float dt=f-334;
            float shock=Pulse(dt,1.6f,2.33f);
            Halo(Y*.165f,3.26f+Max(dt,0)*.74f,.33f,white,shock*2);
            if(dt>=0){
                for(int i=0;i<6;i++){
                    float t=E((dt-i*.81f)/30);
                    Halo(Y*(.32f+.37f*i)+Y*Sin(t*PI)*1.3f,3.06f+t*(24-i*.7f),i%2==0?.315f:.084f,i%2==0?crest:white,Sin(PI*Sqrt(t)),.051f,i,.017f,5);
                }
                for(int i=0;i<300;i++){
                    V r=random[i];float t=E((dt-4*r.x)/(9+22*r.y));
                    float rad=3.11f+t*(7.41f+14*r.z);
                    V vec=Rad(i*2.4f);
                    V at=vec*rad+Y*(.16f+Sin(PI*t)*(1+5.26f*r.x));
                    Mark(at,.326f+2.12f*r.y,.345f+.98f*r.z,i%4==0?crest:Ivory,Sin(PI*t)*.52f,2,i);
                    if(i%2==0){
                        for(int j=0;j<6;j++){
                            float k=Max(t-.18f*j/5,0);
                            course[j]=vec*(3.06f+k*(7.41f+14*r.z))+Y*(.17f+Sin(PI*k)*(1+5.26f*r.x));
                        }
                        Ribbon(6,.025f+.121f*r.z,i%4==0?white:surf,Sin(t*PI)*.84f);
                    }
                }
                for(int i=0;i<508;i++){
                    V r=random[i];float t=E((dt-7*r.x)/(12+29*r.y));V vec=Rad(i*2.4f);
                    V at=vec*(3+t*(11.42f+16*r.z))+Y*(.15f+Sin(PI*t)*(1+8.37f*r.x));
                    Mark(at,.037f+.067f*r.y,.04f+.12f*r.z,i%3==0?warm:crest,Sin(PI*t),1,i+t*7);
                }
                float pop=S(350,358,f);
                for(int i=0;i<225;i++){
                    V r=random[i];float t=E((f-351-8*r.x)/22);
                    V q=p+Rad(i*2.4f)*(1.5f+r.z*4.4f+t*5.22f)+Y*(9.2f+Sin(PI*t)*r.y*7.41f);
                    Mark(q,.10f+r.x*.12f,.24f+r.z*.2f,Milk,Sin(PI*t)*1.32f,1,i+t*9);
                }
                Steam(f,p,scale,pop*.86f);
                for(int j=0;j<3;j++){
                    float t=E((dt-9-j*4.8f)/33);
                    Halo(-Y*3.08f,14+t*29,.43f,crest,Sin(PI*t)*.64f,0,j,.0068f,5);
                }
            }
        }
        public void Sample(float f,V7Performance rig,V7Performance.Shot shot,int stage){
            eye=cam.position;up=cam.up;right=cam.right;forward=cam.forward;
            m.Clear();
            if(stage==0)Terrace(f,rig,shot);
            if(stage==1)Sky(f,shot);
            if(stage==2)Land(f,shot);
            mesh.Clear(false);
            mesh.SetVertices(m.v);mesh.SetNormals(m.n);mesh.SetColors(m.color);mesh.SetTriangles(m.idx,0,false);
            mesh.bounds=new Bounds(V.zero,V.one*440);
        }
    }
}
