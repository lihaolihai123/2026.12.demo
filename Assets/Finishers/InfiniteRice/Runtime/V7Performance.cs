using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;
using Q = UnityEngine.Quaternion;

namespace InfiniteRice
{
    // Blender XYZ -> Unity XZY. World motion is evaluated in three camera-relative sets.
    internal sealed class V7Performance
    {
        internal struct Shot
        {
            public V eye, aim, up, bowl, cheek;
            public Q turn;
            public float mm, size;
        }
        struct Key { public Q q; public V p; public float scale; }
        struct Bone
        {
            public Transform t;
            public V p, s;
            public Q q, parent;
            public Matrix4x4 worldToLocal;
        }
        readonly struct Follow
        {
            public readonly Transform joint;
            public readonly Q rest;
            public readonly float seed, gain, side;
            public readonly bool hem;
            public Follow(Transform t,float a,float g,bool cloth)
            {
                joint=t; rest=t.localRotation;seed=a; gain=g;hem=cloth;
                side=t.name.Contains(".R")?-1:1;
            }
        }
        readonly List<Follow> fall = new();
        readonly Shot[] camera;
        readonly Key[] keys;
        readonly Bone[] bones;
        internal readonly int[] starts;
        internal readonly string[] labels;
        readonly float[] faces;
        readonly int[] shape;
        internal readonly SkinnedMeshRenderer skin;
        readonly EFStudio.EFHeadFrame lightFrame;
        readonly Transform actor;
        internal readonly Dictionary<string,Transform> rig=new();
        readonly int blink, brow, mouth, grin, pout;
        public V Point(string name)=>rig[name].position;
        public V Tip=>Point("人指３.R")+(Point("人指３.R")-Point("人指２.R"))*.87f;
        internal static float Pulse(float f,float center,float width)
        {
            float x=(f-center)/width;
            return Exp(-x*x);
        }
        public V7Performance(TextAsset source,Transform fish)
        {
            actor=fish;
            skin=fish.GetComponentInChildren<SkinnedMeshRenderer>(true);
            lightFrame=fish.GetComponent<EFStudio.EFHeadFrame>();
            skin.updateWhenOffscreen=true;
            foreach(var j in skin.rootBone.GetComponentsInChildren<Transform>(true))rig[j.name]=j;
            using var r=new BinaryReader(new MemoryStream(source.bytes));
            string Text()=>Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
            V Vec()=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            Q Rotation()=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            if(r.ReadInt32()!=0x52373033)throw new InvalidDataException("Wrong motion file");
            camera=new Shot[r.ReadInt32()];
            starts=new int[r.ReadInt32()];labels=new string[starts.Length];
            for(int i=0;i<starts.Length;i++){starts[i]=r.ReadInt32();labels[i]=Text();}
            bones=new Bone[r.ReadInt32()];
            var driven=new HashSet<Transform>();
            for(int i=0;i<bones.Length;i++){
                var name=Text();
                if(!rig.TryGetValue(name,out var j))throw new InvalidDataException("Missing BigFish07 bone "+name);
                driven.Add(j);
                bones[i]=new Bone{t=j,p=j.localPosition,s=j.localScale,q=j.localRotation,
                    parent=Q.Inverse(actor.rotation)*j.parent.rotation,
                    worldToLocal=j.parent.worldToLocalMatrix*actor.localToWorldMatrix};
            }
            int Index(string name)=>skin.sharedMesh.GetBlendShapeIndex(name);
            shape=new int[r.ReadInt32()];
            for(int i=0;i<shape.Length;i++){
                string name=Text(); shape[i]=Index(name);
                if(shape[i]<0)throw new InvalidDataException("Missing expression "+name);
            }
            blink=Index("まばたき");brow=Index("上");grin=Index("にっこり");mouth=Index("あ");pout=Index("う");
            for(int i=0;i<camera.Length;i++)
                camera[i]=new Shot{eye=Vec(),aim=Vec(),up=Vec(),mm=r.ReadSingle(),bowl=Vec(),turn=Rotation(),size=r.ReadSingle(),cheek=Vec()};
            keys=new Key[bones.Length*camera.Length];
            for(int i=0;i<keys.Length;i++)keys[i]=new Key{q=Rotation(),p=Vec(),scale=r.ReadSingle()};
            faces=new float[shape.Length*camera.Length];
            for(int i=0;i<faces.Length;i++)faces[i]=r.ReadSingle();
            int id=0;
            foreach(var kv in rig){
                var t=kv.Value;
                if(driven.Contains(t))continue;
                string n=kv.Key;
                bool cloth=n.StartsWith("Skirt_")||n.StartsWith("apron_");
                bool hair=n.StartsWith("backHair_")||n.StartsWith("sideHair_")||n.StartsWith("frontHair_");
                if(!hair&&!cloth&&!n.Contains("ribbon_"))continue;
                float h=actor.InverseTransformPoint(t.position).y;
                float gain=cloth?.43f:hair?(n.StartsWith("front")?.26f:1.07f):.91f;
                fall.Add(new Follow(t,1.8f-h*2+.17f*Sin(id++*.89f),gain,cloth));
            }
        }
        static int Pair(float frame,out float u)
        {
            float s=Clamp(2*(frame-1),0,755);
            // PlayableDirector time is double, source frames are floats. Preserve a hard cut.
            if(Abs(s-Round(s))<.00025f)s=Round(s);
            int i=Min(754,(int)s);
            u=s-i;return i;
        }
        public Shot Read(float frame)
        {
            int i=Pair(frame,out float u);
            if((i&1)!=0)foreach(var start in starts)if((start<87||start>123)&&i+1==2*(start-1)){u=0;break;}
            Shot a=camera[i], b=camera[i+1];
            return new Shot{eye=V.Lerp(a.eye,b.eye,u),aim=V.Slerp(a.aim,b.aim,u),up=V.Slerp(a.up,b.up,u),
                mm=Lerp(a.mm,b.mm,u),bowl=V.Lerp(a.bowl,b.bowl,u),turn=Q.Slerp(a.turn,b.turn,u),
                size=Lerp(a.size,b.size,u),cheek=V.Lerp(a.cheek,b.cheek,u)};
        }
        // The fingers follow the turned silhouette in vessel coordinates.
        static readonly string[] Digits={"人指","中指","薬指","小指","親指"};
        readonly Transform[,,] fingers=new Transform[2,5,3];
        readonly Transform[,] limbs=new Transform[2,3];
        readonly Q[,] thumbs=new Q[2,2];
        static float Radius(float y){
            if(y<.019f)return Lerp(.065f,.084f,InverseLerp(.002f,.019f,y));
            if(y<.044f)return Lerp(.084f,.131f,InverseLerp(.019f,.044f,y));
            if(y<.071f)return Lerp(.131f,.158f,InverseLerp(.044f,.071f,y));
            if(y<.103f)return Lerp(.158f,.179f,InverseLerp(.071f,.103f,y));
            return Lerp(.179f,.194f,InverseLerp(.103f,.143f,y));
        }
        void Grip(float f){
            var p=Read(Min(77,f));p.bowl+=actor.position;
            Q inverse=Q.Inverse(p.turn);
            float weight=1-SmoothStep(0,1,InverseLerp(77,81,f));
            for(int i=0;i<2;i++){
                int sign=i==0?1:-1;
                var arm=limbs[i,0];var elbow=limbs[i,1];var hand=limbs[i,2];
                var oldTurn=hand.rotation;
                V upper=elbow.position-arm.position,lower=hand.position-elbow.position;
                V desired=p.bowl+p.turn*(new V(sign*.1895f,.027f,.019f)*p.size);
                var line=V.Lerp(hand.position,desired,weight)-arm.position;
                var axis=line.normalized;
                float d=Min(upper.magnitude+lower.magnitude-.0001f,line.magnitude);
                float t=(d*d+upper.sqrMagnitude-lower.sqrMagnitude)/(2*d);
                var middle=axis*t+V.ProjectOnPlane(upper,axis).normalized*Sqrt(Max(0,upper.sqrMagnitude-t*t));
                arm.rotation=Q.FromToRotation(upper,middle)*arm.rotation;
                elbow.rotation=Q.FromToRotation(hand.position-elbow.position,axis*d-middle)*elbow.rotation;
                hand.rotation=p.turn*Q.Euler(0,sign*8.5f*weight,-sign*24*weight)*inverse*oldTurn;
                for(int j=0;j<5;j++){
                    for(int k=0;k<3;k++){
                        Transform pivot=fingers[i,j,k];
                        var end=k<2?fingers[i,j,k+1].position:pivot.position+(pivot.position-fingers[i,j,1].position)*.81f;
                        V b=inverse*(end-p.bowl)/p.size;
                        V radial=new V(b.x,0,b.z);
                        float gap=Radius(b.y)+(j==4?.022f:j==3?.021f:j==2?.018f:j==1?.0165f:k==2?.010f:.014f);
                        float adjust=Clamp(gap-radial.magnitude,j==4?0:-.019f,.047f);
                        var reach=end-pivot.position;
                        var q=Q.FromToRotation(reach,reach+p.turn*radial.normalized*(adjust*p.size));
                        pivot.rotation=Q.Slerp(Q.identity,Q.RotateTowards(Q.identity,q,j==4?32:j==3?27:j==2?23:17),weight)*pivot.rotation;
                    }
                }
            }
        }
        public void Pose(float f)
        {
            int frame=Pair(f,out float u);
            for(int i=0;i<bones.Length;i++){
                var b=bones[i];int k=frame*bones.Length+i;
                var a=keys[k];var next=keys[k+bones.Length];
                b.t.SetLocalPositionAndRotation(b.p+b.worldToLocal.MultiplyVector(V.Lerp(a.p,next.p,u)),
                    Q.Inverse(b.parent)*Q.Slerp(a.q,next.q,u)*b.parent*b.q);
                b.t.localScale=b.s*Lerp(a.scale,next.scale,u);
            }
            for(int i=0;i<shape.Length;i++){
                int k=frame*shape.Length+i;
                skin.SetBlendShapeWeight(shape[i],100*Lerp(faces[k],faces[k+shape.Length],u));
            }
            // Facial beats between authored keys. A little anticipation on the ears,
            // a swallow before the point, and a travelling wave down the loose ends.
            for(int i=0;i<2;i++){
                fingers[i,4,0].localRotation=thumbs[i,0];fingers[i,4,2].localRotation=thumbs[i,1];
            }
            if(f<81)Grip(f);
            float surprise=Pulse(f,36,4), dip=Pulse(f,109,8), chew=Pulse(f,268,2.5f);
            void Add(int index,float amount)=>skin.SetBlendShapeWeight(index,Clamp(skin.GetBlendShapeWeight(index)+amount,0,100));
            Add(brow,33*surprise+16*Pulse(f,282,5)); Add(grin,11*Pulse(f,62,6)+9*chew);
            Add(pout,16*chew);Add(mouth,9*Pulse(f,266,1.3f));Add(blink,8*dip);
            float breath=.7f*Sin(f*.121f);
            foreach(var j in fall){
                float t=f-1.72f*j.seed;
                float wind=.56f*Sin(.19f*t+2*j.seed)+.48f*Sin(.092f*t+j.seed)+1.27f*Pulse(t,79,5)
                      +1.35f*Pulse(t,111,4)-3.25f*Pulse(t,121,5)+1.18f*Pulse(t,282,4);
                j.joint.localRotation=j.rest*Q.Euler(j.gain*wind,.45f*j.side*j.gain*(wind+breath),j.hem?0:.52f*j.gain*Sin(.16f*t));
            }
            foreach(var side in Signs){
                var ear=rig[side>0?"ear.L.001":"ear.R.001"];
                ear.localRotation*=Q.Euler(0,side*(-10*surprise+5*chew),2*breath);
            }
            if(f>=255&&f<272){
                // Bring the fingertip to the curved cheek, then to the lower lip.
                var hand=rig["手首.R"];
                var tip=Tip;
                var face=rig["頭"];
                var local=Q.Inverse(actor.rotation)*face.rotation*Q.Inverse(headBind);
                var touch=face.position+actor.rotation*(local*new V(-.047f,.0274f,-.063f));
                var lip=face.position+actor.rotation*(local*new V(-.006f,.010f,-.084f));
                float w=SmoothStep(0,1,InverseLerp(261.6f,265,f));
                V target=V.Lerp(touch,lip,w);
                float hold=SmoothStep(0,1,InverseLerp(257,261,f))*(1-SmoothStep(0,1,InverseLerp(265,268,f)));
                hand.rotation=Q.Slerp(Q.identity,Q.FromToRotation(tip-hand.position,target-hand.position),hold)*hand.rotation;
            }
            lightFrame.Apply();
        }
        static readonly int[] Signs={-1,1};
        Q headBind;
        public void RememberHead(){
            headBind=Q.Inverse(actor.rotation)*rig["頭"].rotation;
            for(int i=0;i<2;i++){
                string side=i==0?".L":".R";
                thumbs[i,0]=rig["親指０"+side].localRotation;thumbs[i,1]=rig["親指２"+side].localRotation;
                limbs[i,0]=rig["腕"+side];limbs[i,1]=rig["ひじ"+side];limbs[i,2]=rig["手首"+side];
                for(int j=0;j<5;j++)for(int k=0;k<3;k++)
                    fingers[i,j,k]=rig[Digits[j]+"０１２３"[k+(j==4?0:1)]+side];
            }
        }
    }
}
