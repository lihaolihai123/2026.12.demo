using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static InfiniteRice.Sculpt;
using static InfiniteRice.V7Performance;

namespace InfiniteRice
{
    // The particles are pure functions of show time. No history is needed to scrub
    // in reverse, skip a shot, or sample a remote playhead after joining an event.
    internal sealed partial class Brine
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
                bool seam=!taper&&(i==0||i==count-1);
                V dir=seam?course[1]-course[count-2]:course[Min(i+1,count-1)]-course[Max(0,i-1)];
                V r=V.Cross(point-eye,dir).normalized;
                if(V.Dot(old,r)<0)r=-r;
                old=r;
                float z=taper?Sin(u*PI):1;
                float w=half*(taper?.14f+.86f*z:1);
                if(taper){
                    float depth=V.Dot(point-eye,forward);
                    w=Min(w,Max(0,depth)*.075f);
                    z*=S(.03f,.30f,depth);
                }
                color.a=a*z;
                int q=m.Count;
                m.v.Add(point-r*w);m.v.Add(point+r*w);
                float flow=taper?u:(.5f-.5f*Cos(Tau*u));
                m.n.Add(new V(-1,flow,mode));m.n.Add(new V(1,flow,mode));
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
            course[100]=course[0];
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
            if(f<87)Steam(f,p,sc,(1-S(72,87,f))*(1-.62f*S(32,36,f)));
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
                Strike(f,rig,motion);
            }
            if(f>=245&&f<255){
                // A seat of flowing water underneath the curved tail.
                V pool=new V(.10f,.014f,.157f);
                Seat(f,rig);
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
                // Face-on point. Keep the light just outside the fingertip and
                // open the existing ripples across the screen below the eyes.
                float cmd=S(280.9f,282.65f,f);
                V light=h-forward*.013f;
                Dot(light,.051f,surf,cmd*.64f);
                Star(light,.025f,cmd*.89f,crest);
                Dot(light,.013f,white,cmd*.93f);
                for(int j=0;j<3;j++){
                    float t=E((f-281.1f-j*.85f)/7.7f);
                    float radius=.008f+.193f*(1-(1-t)*(1-t));
                    Halo(light,radius,.006f-.001f*j,j==1?surf:crest,Sin(PI*t)*.53f,.24f,1.49f+j*.076f,.009f,5);
                }
                for(int i=0;i<56;i++){
                    V r=random[i];float u=R(r.z+f*.038f);
                    V pt=light+Rad(i*2.4f+u*2)*(.125f*u)+Y*(u*(r.x-.57f)*.148f);
                    Dot(pt,.0026f,crest,cmd*Sin(PI*u),1);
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
