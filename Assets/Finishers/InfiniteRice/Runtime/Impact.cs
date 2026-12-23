using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static InfiniteRice.Sculpt;

namespace InfiniteRice
{
    public sealed partial class RiceFinisher
    {
        // The porcelain underside is .001 local units above the origin.
        // The load-bearing stone is .001 world units below the court datum.
        void ImpactShot(float f,ref V7Performance.Shot shot){
            float t=Max(334-f,0);
            shot.turn=Q.identity;
            shot.size=39;
            shot.bowl=Y*(-.04f+t*(1.03f-.006f*t)+Islands.Paving.Bearing(f));
        }
        void ImpactLens(float f,ref V7Performance.Shot lens){
            if(f<301)return;
            if(f<309){
                lens.mm*=.91f;
                lens.aim=(lens.aim+lens.up*(.045f*S(301,308,f))).normalized;
            }
            else if(f<328){
                lens.mm*=.94f;
                lens.aim=(lens.aim+Y*.015f).normalized;
            }else if(f<334){
                lens.mm*=.95f;
                lens.aim=(lens.aim+Y*(.07f*(1-S(328,334,f)))).normalized;
            }else if(f<338)lens.mm*=.96f;
            else if(f<354){
                float pull=1-S(338,342,f);
                lens.aim=(lens.aim+Y*(.015f+.042f*pull)).normalized;
                lens.mm*=1-.038f*pull;
            }
            else if(f<363){
                lens.eye+=Y*.6f;
                lens.aim=(lens.aim+Y*.052f).normalized;
                lens.mm*=.85f;
            }else lens.mm*=.956f;
        }

        readonly Mesh[] shards=new Mesh[7];
        Mesh ChipMesh(int i,Mesh primary)=>i%shards.Length==0?primary:shards[i%shards.Length];
        void Stones(Material painted,ref Sculpt stone){
            var seed=new Seed(676);
            for(int variant=0;variant<shards.Length;variant++){
                var m=variant==0?stone:new Sculpt();
                int n=4+variant%4;
                Color face=variant%3==1?C(0x4185a7):Color.Lerp(Ivory,C(0xe6b580),seed.One());
                Color edge=C(0xc99773);
                V[] foot=new V[n],top=new V[n];
                float thickness=seed.Range(.035f,.137f);
                for(int j=0;j<n;j++){
                    V r=Rad((j+seed.Range(-.12f,.12f))*Tau/n)*seed.Range(.17f,.39f);
                    r.z*=.73f;
                    foot[j]=r-Y*.061f;
                    top[j]=r*seed.Range(.81f,1.09f)+Y*thickness;
                }
                for(int j=0;j<n;j++){
                    int k=(j+1)%n;
                    V a=foot[j],b=foot[k],c=top[k],d=top[j];
                    m.Quad(a,b,c,d,edge*seed.Range(.67f,1),Stone,a+b+Y*.122f);
                    V bevel=Y*.021f;
                    V u=c*.91f+bevel,v=d*.91f+bevel;
                    m.Quad(d,c,u,v,Ivory,Stone,a+b+Y*.54f);
                    m.Tri(m.Add(v,Y,face),m.Add(u,Y,face),m.Add(Y*(u.y),Y,face));
                    m.Tri(m.Add(b,-Y,edge),m.Add(a,-Y,edge),m.Add(-Y*.061f,-Y,edge));
                }
                for(int k=0;k<m.Count;k++)m.uv[k]=new Vector2(Stone,-99);
                if(variant!=0)shards[variant]=Shape(m,"Limestone splinter "+variant);
            }
        }

        // Use the same ballistic endpoint and clock for the splash and its source.
        internal const float SeaLevel=-3.16f;
        internal static void SeaFlight(int i,out V landing,out float launch,out float duration){
            V d=Rad(2.399963f*i);
            float distance=19.3f+(i*23%17)*.28f;
            landing=d*distance+Y*SeaLevel;
            launch=336.9f+(i*11%23)*.24f;
            duration=14+(i*7%19)*.72f;
        }

        void Breakers(float f){
            paving.Evaluate(f);
            for(int i=0;i<arcades.Length;i++){
                float a=(i-6)*Tau/22+PI;
                float weight=i%3==1?S(341+i%4,355+i%6,f):0;
                var arc=arcades[i];
                arc.localPosition=Rad(a)*(12.48f+.46f*weight)-Y*.22f*weight;
                arc.localRotation=Q.LookRotation(Rad(a),Y)*Q.Euler(78*weight,0,weight*6);
            }
            for(int i=0;i<rubble.Length;i++){
                Transform chip=rubble[i];
                V seed=debrisSeed[i];
                bool outboard=(i&1)==0;
                V target;
                float launch,flight;
                Q rest=Q.identity;
                if(outboard)SeaFlight(i,out target,out launch,out flight);
                else{
                    launch=335.1f+seed.x*5;
                    flight=12+seed.z*11;
                    paving.Anchor(i,out target,out rest);
                }
                float t=(f-launch)/flight;
                bool active=t>=0&&(!outboard||t<1.08f);
                Enable(chip,active);
                if(!active)continue;
                V dir=new V(target.x,0,target.z).normalized;
                float front=S(.18f,.94f,-dir.z);
                float scale=(.28f+seed.y*.96f)*(1-.37f*front);
                float height=outboard?3.45f+seed.z*1.55f:(1.68f+seed.x*1.2f)*(1-.26f*front);
                V origin=paving.Launch(dir,outboard,launch,-.03f*scale);
                float u=outboard?t:Clamp01(t);
                if(!outboard)target+=rest*Y*(.061f*scale-.001f);
                chip.localPosition=V.LerpUnclamped(origin,target,u)+Y*(4*height*u*(1-u));
                chip.localScale=V.one*scale;
                Q yaw=Q.AngleAxis(seed.y*360,Y);
                Q spin=yaw*Q.AngleAxis(u*(seed.x<.62f?360:720),new V(1,seed.z,seed.x-.5f));
                chip.localRotation=outboard?spin:Q.Slerp(Q.identity,rest,S(.71f,1,u))*spin;
            }
        }
    }
}
