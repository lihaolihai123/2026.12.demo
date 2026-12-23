using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace InfiniteRice
{
    // Batches are grouped by motion, not by object. Winding is double-sided; the
    // analytic normals on porcelain, rice and turned stone keep small bevels visible.
    internal sealed class Sculpt
    {
        public const int Stone=0, Gilt=1, Glaze=2, Grain=3, Leaf=4, Rock=5, Petal=6, Water=7, Light=8, Foam=9, Earth=10, Pearl=11, Disc=12;
        public const float Tau=2*PI;
        public static V Y=V.up, X=V.right, Z=V.forward;
        public static V Rad(float a)=>new(Sin(a),0,-Cos(a));
        public static V Tan(float a)=>new(Cos(a),0,Sin(a));
        public static Color C(int c)=>new Color((c>>16&255)/255f,(c>>8&255)/255f,(c&255)/255f).linear;
        public static Color Gold=C(0xffca60), Milk=C(0xfff6d6), Ivory=C(0xffebce), Aqua=C(0x56edff), Deep=C(0x0a4389);
        public readonly List<V> v=new(),n=new();
        public readonly List<Vector2> uv=new();
        public readonly List<Color> color=new();
        public readonly List<int> idx=new();
        public int Count=>v.Count;
        public int Add(V p,V norm,Color paint,int mat=0,float param=0){
            int i=v.Count;v.Add(p);n.Add(norm.normalized);color.Add(paint);uv.Add(new Vector2(mat,param));return i;
        }
        public void Tri(int a,int b,int c){idx.Add(a);idx.Add(b);idx.Add(c);}
        public void Face(int a,int b,int c,int d){Tri(a,b,c);Tri(c,d,a);}
        public void Quad(V a,V b,V c,V d,Color tint,int mat=0,V normal=default){
            if(normal==default)normal=V.Cross(b-a,d-a).normalized;
            int i=Count;Add(a,normal,tint,mat);Add(b,normal,tint,mat);Add(c,normal,tint,mat);Add(d,normal,tint,mat);Face(i,i+1,i+2,i+3);
        }
        public void Link(int a,int b,int count,bool loop=true){
            for(int i=0;i<count-(loop?0:1);i++){int j=(i+1)%count;Face(a+i,a+j,b+j,b+i);}
        }
        public void Turn(V p,Color c,int m,int slices,params (float r,float h)[] path){
            int first=Count;
            for(int j=0;j<path.Length;j++){
                var a=path[Max(j-1,0)];var b=path[Min(j+1,path.Length-1)];
                for(int i=0;i<slices;i++){
                    V r=Rad(Tau*i/slices);
                    Add(p+r*path[j].r+Y*path[j].h,r*(b.h-a.h)-Y*(b.r-a.r),c,m,path[j].h);
                }
                if(j>0)Link(first+(j-1)*slices,first+j*slices,slices);
            }
        }
        public void Ring(V p,float radius,float wire,Color c,int m=Gilt,int steps=72,int sides=6,V x=default,V y=default){
            if(x==default){x=X;y=Z;}
            int start=Count;
            for(int i=0;i<steps;i++){
                float a=Tau*i/steps;V r=x*Cos(a)+y*Sin(a);V normal=V.Cross(x,y);
                for(int j=0;j<sides;j++){
                    float b=j*Tau/sides;V l=r*Cos(b)+normal*Sin(b);
                    Add(p+r*radius+l*wire,l,c,m);
                }
                Link(start+i*sides,start+(i+1)%steps*sides,sides);
            }
        }
        public void Ell(V p,V size,Color c,int m=0,int sides=9,int bands=5,Q q=default){
            int start=Count;
            if(q==default)q=Q.identity;
            for(int j=0;j<=bands;j++){
                float a=PI*(j/(float)bands-.5f);float h=Sin(a);
                for(int i=0;i<sides;i++){
                    V d=Y*h+Rad((i+.5f*(j%2))*Tau/sides)*Cos(a);
                    V nor=new(d.x/size.x,d.y/size.y,d.z/size.z);
                    Add(p+q*V.Scale(size,d),q*nor,c,m,h);
                }
                if(j>0)Link(start+(j-1)*sides,start+j*sides,sides);
            }
        }
        public void Tube(V a,V b,float r,float end,Color tint,int m=0,int sides=7){
            V axis=(b-a).normalized;V u=V.Cross(Abs(axis.y)>.9f?Z:Y,axis).normalized;
            V t=V.Cross(axis,u);int start=Count;
            for(int j=0;j<2;j++)
                for(int i=0;i<sides;i++){
                    float ang=Tau*i/sides;V normal=u*Cos(ang)+t*Sin(ang);
                    Add((j==0?a:b)+normal*(j==0?r:end),normal,tint,m);
                }
            Link(start,start+sides,sides);
        }
        public void Slab(V p,V u,V y,V z,Color c,int kind=0){
            void Side(V w,V a,V b){
                Quad(p+w-a-b,p+w+a-b,p+w+a+b,p+w-a+b,c,kind,w);
                Quad(p-w-a-b,p-w+a-b,p-w+a+b,p-w-a+b,c,kind,-w);
            }
            Side(y,u,z);Side(z,y,u);Side(u,z,y);
        }
        public void Wedge(V p,V u,V y,V z,float a,float b,float ri,float ro,float d,Color paint,int mat,int k=5){
            V A(float t)=>u*Cos(t)+y*Sin(t);
            for(int i=0;i<k;i++){
                var l=A(Lerp(a,b,(float)i/k));var h=A(Lerp(a,b,(float)(i+1)/k));
                var m=p+l*ri;var n=p+h*ri;var j=p+l*ro;var f=p+h*ro;
                V t=z*d;
                Quad(m+t,n+t,f+t,j+t,paint,mat,z);Quad(m-t,n-t,f-t,j-t,paint,mat,-z);
                Quad(m+t,m-t,n-t,n+t,paint*.82f,mat,-(l+h));
                Quad(j+t,j-t,f-t,f+t,paint,mat,l+h);
                if(i==0)Quad(m+t,m-t,j-t,j+t,paint*.8f,mat);
                if(i==k-1)Quad(n+t,n-t,f-t,f+t,paint*.91f,mat);
            }
        }
        public Mesh Make(string title){
            var mesh=new Mesh{name=title,hideFlags=HideFlags.DontSave};
            if(Count>65534)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetColors(color);mesh.SetUVs(0,uv);
            mesh.SetTriangles(idx,0,true);return mesh;
        }
        public void Clear(){v.Clear();n.Clear();color.Clear();uv.Clear();idx.Clear();}
    }

    internal sealed class Seed
    {
        uint z;
        public Seed(uint start){z=start;}
        public float One(){z^=z<<13;z^=z>>17;z^=z<<5;return (z&0xffffff)/16777216f;}
        public float Range(float a,float b)=>a+(b-a)*One();
        public V Axis()=>new V(One()-.5f,One()-.5f,One()-.5f).normalized;
    }
}
