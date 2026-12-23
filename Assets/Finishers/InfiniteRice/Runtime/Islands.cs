using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static InfiniteRice.Sculpt;

namespace InfiniteRice
{
    internal static class Islands
    {
        static readonly Color Pale=C(0xfff3dc), Sand=C(0xeec99a), Blue=C(0x30799c), Jade=C(0x128278);
        static void Spire(Sculpt m,V p,float h,float r){
            m.Turn(p,Pale,Stone,24,(r*1.62f,0),(r*1.62f,.048f*h),(r*1.47f,.054f*h),(r*1.36f,.16f*h),
                (r*1.32f,.18f*h),(r*1.18f,.185f*h),(r*1.18f,.21f*h),(r*.98f,.22f*h),(r*.86f,h*.87f),
                (r*1.18f,h*.90f),(r*1.24f,h*.94f),(r*1.54f,h*.95f),(r*1.54f,h*.997f),(0,h));
            m.Turn(p,Blue,Glaze,24,(r*1.375f,.065f*h),(r*1.38f,.135f*h));
            for(int i=0;i<12;i++){
                var d=Rad(Tau*i/12);
                m.Tube(p+d*r*.956f+Y*h*.224f,p+d*r*.824f+Y*h*.869f,r*.079f,r*.064f,Ivory,Stone,6);
            }
            foreach(var f in new[]{(.055f,1.48f),(.17f,1.35f),(.225f,1f),(.867f,.94f),(.94f,1.3f)})
                m.Ring(p+Y*h*f.Item1,r*f.Item2,r*.056f,Gold,Gilt,24,5);
        }
        static void Blossom(Sculpt b,Seed rnd,V p,V normal,float r){
            V x=V.Cross(normal,Y).normalized,y=V.Cross(normal,x);
            Color c=Color.Lerp(C(0xe28aca),Pale,rnd.One());
            for(int i=0;i<5;i++){
                float a=Tau*i/5;
                var d=x*Sin(a)+y*Cos(a);
                V t=V.Cross(d,normal)*.35f*r;
                var edge=p+d*r*.59f+normal*.18f*r;
                V lip=p+d*r*.89f+normal*.34f*r;
                V inner=p+d*.56f*r+normal*.105f*r;
                V tip=p+d*r+normal*.39f*r;
                V n=(normal-d*.28f).normalized;
                b.Quad(p,edge+t,lip+t*.76f,inner,c,Petal,n-t*8);
                b.Quad(p,inner,lip-t*.76f,edge-t,c*.97f,Petal,n+t*8);
                b.Quad(inner,lip+t*.76f,tip,lip-t*.76f,Color.Lerp(c,Pale,.25f),Petal,normal-d*.56f);
            }
            b.Ell(p+normal*.0035f,V.one*r*.223f,Gold,Gilt,5,3);
        }
        static void Garden(Sculpt m,Seed rnd,V p,V y,V dir,float extent,int count){
            for(int i=0;i<count;i++){
                float t=rnd.One(),sc=rnd.Range(.55f,1.45f);
                V h=p+dir*(t*extent)+rnd.Axis()*.134f*sc;
                V d=(rnd.Axis()+y*.25f).normalized;
                V side=V.Cross(d,rnd.Axis()).normalized*.054f*sc;
                V axis=d*.152f*sc;
                V ridge=V.Cross(side,d).normalized;
                if(ridge.y<0)ridge=-ridge;
                Color c=Color.Lerp(C(0x15675b),C(0xb4d43e),rnd.One());
                V tip=h+axis-Y*.038f;
                var low=h+axis*.246f;
                var front=h+axis*.52f-Y*.006f;
                var top=h+axis*.78f-Y*.018f;
                var mid=front+ridge*.015f;
                var lowmid=low+ridge*.009f;
                var topmid=top+ridge*.011f;
                for(int sign=-1;sign<=1;sign+=2){
                    V u=side*sign,n=ridge+u*5f;
                    Color col=sign<0?c*.91f:c;
                    m.Quad(h,low+u*.84f,front+u,lowmid,col*.91f,Leaf,n);
                    m.Quad(lowmid,front+u,top+u*.68f,mid,col,Leaf,n);
                    m.Quad(mid,top+u*.68f,tip,topmid,col*1.04f,Leaf,n);
                }
                if(i%7==0){
                    V blossom=h+axis*.72f+Y*.082f;
                    m.Tube(h,blossom,.0033f,.0019f,Jade,Leaf,4);
                    Blossom(m,rnd,blossom,(rnd.Axis()-dir*.4f).normalized,rnd.Range(.049f,.092f));
                }
            }
        }
        static void Arch(Sculpt b,V p,V x,V z,float r,float h,float thickness,bool vines,Seed rnd){
            int count=13;
            V at=p+Y*h;
            for(int i=0;i<count;i++){
                float a=PI*i/count+.003f,c=PI*(i+1)/count-.003f;
                bool key=i==count/2;
                b.Wedge(at,x,Y,z,a,c,r-thickness*(key?.67f:.48f),r+thickness*(key?.88f:.53f),
                   thickness*(key?.62f:.5f),Color.Lerp(Sand,Pale,.45f+.45f*rnd.One()),Stone,4);
            }
            for(int side=-1;side<=1;side+=2){
                b.Wedge(at+z*side*thickness*.515f,x,Y,z,0,PI,r-.30f*thickness,r-.244f*thickness,.012f,Gold,Gilt,52);
                b.Wedge(at+z*side*thickness*.515f,x,Y,z,0,PI,r+.28f*thickness,r+.324f*thickness,.01f,Blue,Glaze,52);
                V k=at+z*side*thickness*.645f+Y*(r+thickness*.04f);
                b.Ring(k,.28f*thickness,.03f*thickness,Gold,Gilt,24,5,x,Y);
                b.Ell(k,V.one*thickness*.21f,Blue,Glaze);
            }
            if(!vines)return;
            for(int i=0;i<6;i++){
                float a=PI*(i+rnd.One())/6;
                V root=at+(Y*Sin(a)+x*Cos(a))*(r+.44f*thickness)-z*thickness*.48f;
                V end=root;
                float len=rnd.Range(.36f,1.23f);
                for(int j=0;j<9;j++){
                    V to=end-Y*(len/9)+x*(.021f*Sin(i+j));
                    b.Tube(end,to,.014f,.011f,Jade,Leaf,5);
                    Garden(b,rnd,end,Y,-Y,.14f,5);end=to;
                }
            }
            for(int j=0;j<28;j++){
                float a=PI*j/28;
                V d=Y*Sin(a)+x*Cos(a);
                Garden(b,rnd,at+d*(r+.48f*thickness)-z*.062f,d,-z,.11f,21);
            }
        }
        public static Sculpt Terrace(){
            var m=new Sculpt();var rnd=new Seed(8713);
            m.Turn(V.zero,Sand,Stone,96,(5.5f,-1.9f),(5.64f,-.38f),(5.84f,-.29f),(5.85f,-.014f),(0,-.014f));
            for(int i=-10;i<10;i++)for(int j=-10;j<10;j++){
                var center=new V((i+.5f)*.56f,-.021f,(j+.5f)*.56f);
                if(center.sqrMagnitude>29)continue;
                m.Slab(center,X*.279f,Y*.021f,Z*.279f,Color.Lerp(C(0xb8c0c3),C(0xf6ebd4),rnd.Range(.23f,1)));
            }
            m.Turn(V.zero,Blue,Glaze,128,(1.68f,.003f),(1.82f,.003f));
            m.Turn(V.zero,Pale,Stone,128,(4.62f,.003f),(5.86f,.003f));
            foreach(float r in new[]{1.658f,1.68f,1.713f,1.8f,1.84f,1.93f,4.58f,4.672f,4.84f,5.1f,5.82f})
                m.Ring(Y*.004f,r,r>4?.016f:.006f,Gold,Gilt,136);
            const int k=10;
            for(int i=0;i<k;i++){
                float a=Tau*(i+.5f)/k;
                V d=Rad(a),t=Sculpt.Tan(a);
                var x=d*5.18f;
                float r=Sin(PI/k)*5.18f;
                var at=x*Cos(PI/k);
                // The west bay is open to the sea, clear of the toss and strike.
                float endAngle=i==5?207*Deg2Rad:a+PI/k;
                Spire(m,Rad(endAngle)*5.18f,2.39f,.194f);
                if(i==5){
                    float half=13.5f*Deg2Rad,mid=endAngle-half;
                    Arch(m,Rad(mid)*Cos(half)*5.18f,Sculpt.Tan(mid),Rad(mid),Sin(half)*5.18f,2.39f,.34f,true,rnd);
                }else if(i!=6)Arch(m,at,t,d,r,2.39f,.34f,true,rnd);
                for(int n=-3;n<4;n++){
                    V b=at+t*(r*n/3.75f);
                    float h=.62f;
                    m.Turn(b,Pale,Stone,12,(.107f,0),(.107f,.072f),(.085f,.102f),(.05f,.32f),
                       (.071f,.4f),(.098f,.485f),(.054f,.553f),(.092f,h));
                    m.Ring(b+.453f*Y,.098f,.009f,Gold,Gilt,12);
                }
                m.Slab(at+Y*.075f,t*r,Y*.075f,d*.139f,Sand);
                m.Slab(at+Y*.643f,t*r,Y*.048f,d*.143f,Pale);
                m.Slab(at+Y*.608f,t*r,Y*.012f,d*.15f,Gold,Gilt);
                Garden(m,rnd,at-t*.87f*r+Y*.186f-d*.142f,Y,t,.56f,91);
                Garden(m,rnd,at+t*.87f*r+Y*.124f-d*.142f,Y,-t,.63f,115);
                Garden(m,rnd,at+t*.84f*r+Y*.773f-d*.07f,Y,-t,.54f,78);
            }
            for(int j=0;j<138;j++){
                float a=Tau*rnd.One(); V u=Rad(a),w=Sculpt.Tan(a);
                V p=u*1.747f+Y*.006f;
                m.Quad(p+u*.029f,p+w*.016f,p-u*.029f,p-w*.016f,Gold,Gilt,Y);
                if(j<96){
                    p=u*rnd.Range(.68f,4.4f)+Y*.009f;
                    m.Ell(p,new V(.021f,.0024f,.012f),Color.Lerp(Pale,C(0xff91b4),rnd.One()),Petal,6,3,Q.Euler(0,a*130f,0));
                }
            }
            return m;
        }
        public static Sculpt Distant(){
            var m=new Sculpt(); var rnd=new Seed(634);
            // Layered reefs, limestone stacks, maritime pines and a few white signal towers.
            for(int i=0;i<29;i++){
                float a=(i+.36f)*Tau/29+rnd.Range(-.04f,.04f);
                var d=Rad(a);
                float dist=rnd.Range(62,129), size=rnd.Range(3.8f,12.7f);
                V center=d*dist-Y*3.35f;
                for(int k=0;k<13;k++){
                    float decay=1-.57f*k/13f;
                    float h=rnd.Range(.41f,1.56f)*size*decay;
                    V p=center+Rad(k*2.4f)*size*.91f*Sqrt(k/13f);
                    int start=m.Count;
                    int seg=16; float offset=rnd.Range(-.35f,.35f);
                    for(int row=0;row<7;row++){
                        for(int j=0;j<seg;j++){
                            float angle=j*Tau/seg;
                            float rr=1+.15f*Sin(4*angle+k)+.09f*Sin(7*angle+i)+.061f*Sin(2*angle+row*.81f);
                            rr*=size*(row==6?.01f:row>=5?.278f:.517f-.036f*row);
                            float y=row==0?-.85f:row==6?h*1.02f:h*(row*.212f-.094f+.049f*Sin(2*angle+k)+rnd.Range(-.018f,.018f));
                            V pt=p+Rad(angle)*rr+Y*y+X*offset*y;
                            V normal=(Rad(angle+Sin(angle*6)*.21f)+Y*(row>4?.91f:.28f)).normalized;
                            bool turf=row>=5;
                            m.Add(pt,normal,turf?Color.Lerp(C(0x2e735d),C(0x7eae43),rnd.One()):
                                Color.Lerp(C(0x445677),C(0xbebdb5),.28f+rnd.One()*.53f),turf?Leaf:Rock);
                        }
                        if(row>0)m.Link(start+(row-1)*seg,start+row*seg,seg);
                    }
                    V top=p+Y*h+X*offset*h;
                    for(int j=0;j<13;j++){
                        float b=rnd.One()*Tau;
                        var trunk=top+Rad(b)*rnd.Range(.09f,.28f)*size-Y*h*.093f;
                        float tree=rnd.Range(.56f,1.92f);
                        m.Turn(trunk,Color.Lerp(C(0x125d54),C(0x95c945),rnd.One()),Leaf,5,(.09f,-.56f),
                           (.39f*tree,tree*.17f),(.18f*tree,tree*.39f),(.30f*tree,tree*.45f),(.012f,tree));
                    }
                    if(k==0&&i%3==0){
                        Spire(m,top,4.1f,.62f);
                        m.Turn(top,C(0x3977be),Glaze,16,(1.27f,4.05f),(1.2f,4.39f),(.96f,4.84f),(.09f,5.21f));
                        m.Tube(top+Y*4.8f,top+Y*6,.092f,.012f,Gold,Gilt);
                    }
                }
            }
            for(int k=0;k<12;k++){
                float a=Tau*(k+.32f)/12;
                // Keep the channel directly behind the face clear of sails.
                if(k==5||k==6)a=k==5?2.30f:3.91f;
                V basePt=Rad(a)*rnd.Range(38,53)-Y*2.96f; V d=Sculpt.Tan(a);
                m.Tube(basePt-d*1.71f,basePt+d*1.71f,.31f,.19f,Blue,Glaze,6);
                m.Tube(basePt,basePt+Y*3.51f,.038f,.011f,Gold,Stone,4);
                for(int side=-1;side<=1;side+=2){
                    V top=basePt+Y*(side>0?3.46f:2.7f);
                    V end=basePt+d*side*1.37f+Y*.58f;
                    m.Quad(basePt+Y*.45f,end,V.Lerp(end,top,.55f)+d*side*.16f,top,side>0?C(0xa1c2cd):C(0x8bb4bf),Petal,-Rad(a));
                }
            }
            return m;
        }

        // Keep the foundation static. The bands of paving above it can lift in sequence.
        public static Sculpt Arena(){
            var m=new Sculpt(); var rnd=new Seed(5643);
            m.Turn(V.zero,C(0x576579),Rock,112,(12.7f,-4.7f),(13.62f,-.67f),(13.60f,-.315f),(3.876f,-.315f),(3.86f,-.62f),(0,-.62f));
            for(int k=0;k<119;k++){
                V p=Rad(k*Tau/119)*rnd.Range(13,13.95f)-Y*2.7f;
                m.Ell(p,new V(1.42f,rnd.Range(1.1f,2.465f),1.3f),Color.Lerp(C(0x354b65),Sand,rnd.One()),Rock,6,4);
            }
            return m;
        }
        internal sealed class Paving {
            readonly struct Tile {
                public readonly int start,end;
                public readonly V pivot,axis,outward;
                public readonly float force,delay,rock;
                readonly float low,high;
                public Tile(int first,int last,V center,Seed rnd,Sculpt m){
                    start=first;end=last;pivot=center;
                    var d=outward=center.normalized;
                    axis=(V.Cross(d,Y)+d*rnd.Range(-.51f,.51f)).normalized;
                    force=rnd.Range(.23f,1.04f)*SmoothStep(0,1,InverseLerp(2.9f,5,center.magnitude));
                    delay=(center.magnitude-3)*.70f+rnd.Range(0,2.39f);
                    rock=rnd.Range(-.98f,1);
                    low=high=0;
                    for(int k=start;k<end;k++){
                        if(m.v[k].y>-.314f)continue;
                        float offset=V.Cross(axis,m.v[k]-center).y;
                        low=Min(low,offset);high=Max(high,offset);
                    }
                }
                public void Sample(float frame,out V move,out Q turn){
                    if(pivot.sqrMagnitude<3.86f*3.86f){
                        move=Y*Bearing(frame);turn=Q.identity;return;
                    }
                    bool underBowl=pivot.sqrMagnitude<6.3f*6.3f;
                    float t=Max(0,frame-334-delay);
                    float flight=10+7*force;
                    float hit=Sin(PI*Clamp01(t/flight));
                    float step=SmoothStep(0,1,t*.12f);
                    float rebound=.16f*Sin(PI*Clamp01((t-flight)*.134f))*force;
                    float tilt=rock*force*(15*step+31*hit)*(underBowl?.58f:1);
                    turn=Q.AngleAxis(tilt,axis);
                    // Place the lowest corner on the foundation after the bounce.
                    float sine=Sin(tilt*Deg2Rad);
                    float seat=.315f*(Cos(tilt*Deg2Rad)-1)-Min(low*sine,high*sine);
                    move=outward*force*(.31f*step+.26f*hit)+
                        Y*(seat+force*(hit*(underBowl?.30f:.74f)+rebound));
                }
            }
            readonly System.Collections.Generic.List<Tile> tiles=new();
            readonly V[] initial,normals,points,directions;
            readonly V[] anchors;
            readonly Q[] rotations;
            // The first two rings are the load-bearing surface under the bowl.
            internal static float Bearing(float frame){
                float t=Max(0,frame-334);
                return -.17f*(1-Exp(-1.35f*t))-.05f*Exp(-.4f*t)*Sin(1.65f*t);
            }
            internal void Anchor(int i,out V p,out Q q){
                // Staggered landings on the three bands inside the planted rim.
                int k=97+i*79%128;
                p=anchors[k];q=rotations[k];
            }
            // Sample the fractured slab at launch time, independent of playback direction.
            internal V Launch(V direction,bool outer,float at,float height){
                float a=Atan2(direction.z,direction.x)*32/Tau;
                int sector=(32+RoundToInt(a-(outer?1.5f:1.25f)))%32;
                Tile tile=tiles[(outer?65:33)+sector];
                tile.Sample(at,out V move,out Q turn);
                V center=direction*(outer?6.78f:5.81f)+Y*height;
                return tile.pivot+move+turn*(center-tile.pivot);
            }
            bool displaced;
            public Mesh Surface{get;}
            public Paving(){
            var m=new Sculpt();var rnd=new Seed(7733);var buds=new Seed(4089);
            int j=0;float inner=0;
            foreach(float outer in new[]{1.5f,3.86f,4.18f,6.3f,7.25f,8.4f,10.1f,11.87f,13.58f}){
                int count=j==0?1:16*(1+j/3);
                for(int i=0;i<count;i++){
                    float a=(i+j*.25f)*Tau/count, b=a+Tau/count-.002f;
                    int start=m.Count,k=Max(3,144/count);
                    var baseC=j==2||j==4?Blue:Color.Lerp(Sand,Ivory,rnd.Range(.09f,1));
                    m.Wedge(-Y*.158f,X,Z,Y,a,b,inner,outer,.157f,baseC,Disc,k);
                    m.Wedge(Y*.006f,X,Z,Y,a,b,outer-.067f,outer-.006f,.008f,Gold,Gilt,k);
                    m.Wedge(Y*.003f,X,Z,Y,a,b,outer-.119f,outer-.092f,.005f,Blue,Glaze,k);
                    V d=Rad((a+b+PI)*.5f),u=V.Cross(d,Y);
                    if(j==8&&i%3==0){
                        V root=d*12.54f-u*.16f;
                        m.Ell(root,new V(.36f,.089f,.36f),Jade,Leaf,8,4);
                        Garden(m,buds,root+Y*.047f,Y,u,.44f,68);
                    }
                    if(j==3){
                        V c=d*5.54f+Y*.013f;
                        float len=i%2==0?1.19f:.62f;
                        m.Quad(c+u*.183f,c+d*.56f,c-u*.183f,c-d*len,Blue,Glaze,Y);
                        m.Quad(c+u*.083f+Y*.008f,c+d*.34f+Y*.008f,c-u*.083f+Y*.008f,c-d*.61f*len+Y*.008f,Gold,Gilt,Y);
                    }
                    tiles.Add(new Tile(start,m.Count,d*(inner+outer)*.5f,rnd,m));
                }
                inner=outer+.016f;j++;
            }
            // Identify the whole surface, including inlays, for the warning shadow.
            for(int k=0;k<m.Count;k++)m.uv[k]=new Vector2(m.uv[k].x,-77);
            anchors=new V[tiles.Count];rotations=new Q[tiles.Count];
            initial=m.v.ToArray();normals=m.n.ToArray();
            points=new V[m.Count];directions=new V[m.Count];
            Surface=m.Make("Inlaid limestone · 273 stones");Surface.MarkDynamic();
            Surface.bounds=new Bounds(V.zero,new V(33,7,33));
            }
            public void Evaluate(float frame){
                if(frame<=334&&!displaced)return;
                displaced=frame>334;
                int index=0;
                foreach(var tile in tiles){
                    tile.Sample(frame,out V move,out Q turn);
                    anchors[index]=tile.pivot+move;rotations[index++]=turn;
                    V offset=tile.pivot+move-turn*tile.pivot;
                    for(int k=tile.start;k<tile.end;k++){
                        points[k]=turn*initial[k]+offset;
                        directions[k]=turn*normals[k];
                    }
                }
                Surface.SetVertices(points);Surface.SetNormals(directions);
            }
        }
        public static Sculpt Arcade(){
            var m=new Sculpt();
            var rnd=new Seed(6393);
            for(int k=-1;k<=1;k+=2)Spire(m,X*k*1.619f,2.49f,.323f);
            Arch(m,V.zero,X,Z,1.61f,2.49f,.61f,false,rnd);
            Garden(m,rnd,new V(-1.33f,3.5f,.14f),Y,X,1.02f,120);
            return m;
        }
    }
}
