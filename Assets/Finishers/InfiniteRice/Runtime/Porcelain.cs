using UnityEngine;
using static UnityEngine.Mathf;
using static InfiniteRice.Sculpt;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace InfiniteRice
{
    internal static class Porcelain
    {
        public static Sculpt Bowl(){
            var b=new Sculpt();
            var blue=C(0x154697);
            b.Turn(V.zero,blue,Glaze,128,(0,.010f),(.059f,.010f),(.064f,.009f),(.065f,.003f),(.066f,.001f),
                (.077f,.001f),(.079f,.003f),(.08f,.015f),(.083f,.019f),(.098f,.026f),
                (.121f,.037f),(.136f,.049f),(.15f,.063f),(.164f,.079f),(.175f,.096f),(.182f,.112f),
                (.187f,.133f),(.189f,.145f),(.189f,.149f),(.187f,.152f),(.183f,.153f),(.18f,.151f),
                (.176f,.135f),(.172f,.12f),(.14f,.073f),(0,.065f));
            foreach(var a in new[]{(.005f,.0794f,.0023f),(.015f,.0806f,.00086f),(.039f,.124f,.00195f),(.044f,.1307f,.00062f),
                (.133f,.18745f,.00106f),(.138f,.18825f,.00057f),(.148f,.188f,.00367f),(.151f,.1837f,.0015f)})
                b.Ring(Y*a.Item1,a.Item2,a.Item3,Gold,Gilt,128,8);
            // Four curved, raised whale crests and the matching undersurface seal.
            V Surf(float angle,float u,float h){
                float r=h<.063f?Lerp(.136f,.15f,InverseLerp(.049f,.063f,h)):h<.079f?Lerp(.15f,.164f,InverseLerp(.063f,.079f,h)):
                    h<.096f?Lerp(.164f,.175f,InverseLerp(.079f,.096f,h)):h<.112f?Lerp(.175f,.182f,InverseLerp(.096f,.112f,h)):Lerp(.182f,.187f,InverseLerp(.112f,.133f,h));
                return Rad(angle+u/.174f)*(r+.00208f)+Y*h;
            }
            for(int j=0;j<5;j++){
                float angle=PI*.5f*j;
                bool baseMark=j==4;
                V P(float x,float y)=>baseMark?new V(x*.83f,.0084f,(y-.092f)*.83f):Surf(angle,x,y);
                var paint=baseMark?Aqua:C(0xffe7a1);
                int mat=baseMark?Sculpt.Light:Gilt;
                V normal=baseMark?-Y:(Rad(angle)-Y*.46f).normalized;
                for(int i=0;i<36;i++){
                    V Top(float t,bool high){
                        float x=-.047f+.087f*t;
                        float mid=.093f-.012f*Sin(t*2.72f)+.011f*t;
                        float w=.028f*Sqrt(Max(0,4*t*(1-t)))*Pow(1-t,1.35f);
                        float back=.011f*SmoothStep(0,1,InverseLerp(.68f,1,t));
                        return P(x,mid+back+(high?1:-1)*(w+.002f*t));
                    }
                    float t=i/36f,u=(i+1)/36f;
                    // Conform the entire embossing to the curved vessel, including its belly.
                    V At(float a,float v){
                        V h=V.Lerp(Top(a,false),Top(a,true),v);
                        return baseMark?h:Surf(angle,-.047f+.087f*a,h.y);
                    }
                    for(int row=0;row<9;row++)b.Quad(At(t,row/9f),At(u,row/9f),At(u,(row+1)/9f),At(t,(row+1)/9f),paint,mat,normal);
                }
                for(int k=-1;k<=1;k+=2){
                    V Fin(float t,float sign)=>P(.039f+k*t*.019f,.099f+.012f*t+.003f*(1-Cos(PI*t))+sign*.006f*Sin(PI*t));
                    for(int i=0;i<11;i++){
                        float t=i/11f,u=(i+1)/11f;
                        b.Quad(Fin(t,1),Fin(t,-1),Fin(u,-1),Fin(u,1),paint,mat,normal);
                    }
                }
                b.Ell(P(-.03f,.095f)+normal*.0008f,V.one*.0032f,Deep,Glaze);
                for(int k=-1;k<=1;k++){
                    b.Ell(P(-.018f+.009f*k,.125f-.005f*Abs(k)),V.one*(k==0?.0035f:.0025f),paint,mat);
                }
                if(baseMark)continue;
                for(int r=0;r<3;r++){
                    float span=.14f-r*.015f;
                    V last=Surf(angle,.136f-span*.5f,.086f);
                    for(int l=1;l<=36;l++){
                        float t=l/36f;V now=Surf(angle,.136f+span*(t-.5f),.084f+.007f*r+.008f*Sin(2*PI*t+r*.25f));
                        b.Tube(last,now,.0008f*Sin(PI*(t-.027f)),.0008f*Sin(PI*t),r==1?Gold:C(0x5baceb),r==1?Gilt:Glaze,4);
                        last=now;
                    }
                }
            }
            b.Ring(Y*.008f,.050f,.00175f,Aqua,Sculpt.Light);
            b.Ring(Y*.008f,.054f,.00058f,Gold);
            return b;
        }
        public static Sculpt Rice(){
            var b=new Sculpt();
            b.Ell(-Y*.003f,new V(.171f,.137f,.171f),C(0xf6d6ad),Grain,64,28);
            var random=new Seed(53893);
            // Phyllotaxis distribution. Each kernel has its own orientation and toasted valley.
            const int count=2780;
            for(int i=0;i<count;i++){
                float t=(i+.5f)/count,a=i*2.3999632f+random.Range(-.01f,.01f),y=1-1.11f*t;
                V dir=Rad(a)*Sqrt(1-y*y)+Y*y;
                float d=.0041f*Sin(11*dir.x+4*dir.y)*Sin(19*dir.z)+random.Range(-.002f,.0038f);
                V p=V.Scale(dir,new V(.173f,.137f,.173f))+dir*d;
                V along=Q.AngleAxis(random.Range(-75,75),dir)*Sculpt.Tan(a);
                var rot=Q.LookRotation(along,dir)*Q.Euler(random.Range(-16,16),0,0);
                var tint=Color.Lerp(C(0xffdfa9),C(0xfffdf0),random.Range(.32f,1));
                // The impact close-up resolves the rounded ends of each kernel.
                b.Ell(p,new V(.00456f,.0044f,.0091f)*random.Range(.85f,1.23f),tint,Grain,10,6,rot);
            }
            for(int i=0;i<b.uv.Count;i++)b.uv[i]+=new Vector2(.125f,0);
            return b;
        }
        public static Sculpt Whale(){
            var m=new Sculpt();
            // Longitudinal rings define the melon, peduncle and the paired flukes.
            for(int i=0;i<=36;i++){
                float u=i/36f;
                float r=.231f*Pow(Max(0,Sin(PI*Pow(u,.63f))),.55f)*(1-.87f*u)+.004f;
                for(int j=0;j<22;j++){
                    float a=Tau*j/22;
                    V d=new V(0,Sin(a),Cos(a));
                    float t=Sin(a);
                    Color c=Color.Lerp(C(0xd8ffff),C(0x0b8fdf),SmoothStep(0,1,InverseLerp(-.46f,.17f,t)));
                    m.Add(new V(.45f-u,.145f*Sin(PI*u)-.085f*u,0)+V.Scale(d,new V(1,.9f,1))*r,
                            d+X*(.36f-u),c,Pearl,u);
                }
                if(i>0)m.Link((i-1)*22,i*22,22);
            }
            for(int s=-1;s<=1;s+=2){
                m.Ell(new V(.278f,.087f,s*.158f),new V(.02f,.021f,.012f),Milk,Sculpt.Light);
                for(int k=0;k<2;k++){
                    int first=m.Count;
                    for(int i=0;i<=18;i++){
                        float u=i/18f;
                        float w=Sin(PI*Pow(u,.79f))*(k==0?.133f:.102f)+.002f;
                        V center=k==0?new V(-.488f-.14f*u,-.067f+.106f*u*u,s*u*.32f):new V(.155f-.358f*u,.07f-.15f*u,s*(.099f+.29f*u));
                        for(int j=0;j<10;j++){
                            float a=j*Tau/10;
                            m.Add(center+w*(X*Cos(a)+Y*.19f*Sin(a)),new V(.19f*Cos(a),Sin(a),.05f),Color.Lerp(Aqua,Milk,u),Pearl,k==0?1:.4f);
                        }
                        if(i>0)m.Link(first+(i-1)*10,first+i*10,10);
                    }
                }
            }
            return m;
        }
    }
}
