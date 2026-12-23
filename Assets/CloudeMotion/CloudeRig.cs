using MotionKinematics;
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using Q = UnityEngine.Quaternion;
using V = UnityEngine.Vector3;

namespace Cloude.Motion
{
    // One instance per pristine Cloude07 clone. The host owns translation and the
    // horizontal facing. Sampling never advances a clock, writes input or moves the host.
    public sealed class CloudeRig
    {
        static readonly string[] Fingers={"人指","中指","薬指","小指"};
        readonly Transform model;
        readonly SkinnedMeshRenderer skin;
        readonly SkinnedMeshRenderer[] layers;
        readonly MaterialPropertyBlock properties=new();
        static readonly int ClothFloor=Shader.PropertyToID("_ClothFloor");
        bool wasGrounded;
        sealed class Joint
        {
            public Transform t;
            public Q bind, local;
            public V rest, pos;
        }
        readonly Dictionary<string,Joint> bones = new();
        readonly List<Joint> all = new();
        readonly List<(Joint j, float power, float side, int type)> strands = new();
        readonly Joint[,] skirt = new Joint[16,14];
        readonly int blink, smile, mouth, focus, grin, brow;
        Q heading, recline;
        GroundPath floor;
        float parity;
        readonly V[] thigh = new V[2];
        readonly V[] shank = new V[2];
        int face;
        string L(int sign) => sign * face > 0 ? ".L" : ".R";
        V P(float forward, float height, float far=0) => new(far*face,height,-forward);
        Q R(float pitch, float open, float roll=0) => Q.Euler(-pitch,open*face,roll*face);
        static Q Frame(V axis, V up) => Q.LookRotation(axis.normalized,up.normalized);
        static Q Map(V from,V before,V to,V after) => Frame(to,after)*Q.Inverse(Frame(from,before));
        V At(Joint j) => Q.Inverse(heading)*model.InverseTransformPoint(j.t.position);
        Joint J(string name) => bones[name];
        void Pose(Joint j,Q delta) => j.t.rotation=model.rotation*heading*delta*j.bind;
        void Pose(string name,Q q) => Pose(J(name),q);
        public float SoleOffset {get;}
        public CloudeRig(Transform root)
        {
            model=root;
            layers=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            skin=layers
                .FirstOrDefault(r=>r.sharedMesh && r.sharedMesh.GetBlendShapeIndex("まばたき")>=0);
            if(!skin || !skin.sharedMesh) throw new ArgumentException("Expected an instance of EFStudio/Cloude07");
            SoleOffset=-model.InverseTransformPoint(skin.rootBone.position).y;
            var mesh=skin.sharedMesh;
            blink=mesh.GetBlendShapeIndex("まばたき");
            smile=mesh.GetBlendShapeIndex("笑い");
            mouth=mesh.GetBlendShapeIndex("あ");
            focus=mesh.GetBlendShapeIndex("真面目");
            brow=mesh.GetBlendShapeIndex("眉上");
            grin=mesh.GetBlendShapeIndex("にこり");
            foreach(Transform t in skin.rootBone.GetComponentsInChildren<Transform>(true))
            {
                var j=new Joint{t=t,bind=Q.Inverse(root.rotation)*t.rotation,local=t.localRotation,
                                rest=root.InverseTransformPoint(t.position),pos=t.localPosition};
                bones.Add(t.name,j);
                all.Add(j);
                var n=t.name;
                int k=n.StartsWith("backHair_")?1:n.StartsWith("frontHair_")?2:
                     n.StartsWith("sideHair_")?3:n.StartsWith("ear.")?4:
                     n.StartsWith("neck_ribbon_")?5:0;
                if(k==0)continue;
                float a=Clamp01((1.56f-j.rest.y)/.88f);
                float s=n.Contains(".L")?1:n.Contains(".R")?-1:0;
                strands.Add((j,a,s,k));
            }
            for(int c=0;c<16;c++) for(int i=0;i<14;i++)skirt[c,i]=J($"Skirt_C{c:00}_R{i:00}");
        }

        // Some lower hair vertices in V7 are bound directly to the rib cage.
        // The final contact plane catches those vertices after skinning.
        void ContactPlane(bool grounded)
        {
            if(!grounded && !wasGrounded)return;
            V up=model.up;
            V floor=model.TransformPoint(V.up*(.003f-SoleOffset));
            var plane=grounded?new Vector4(up.x,up.y,up.z,-V.Dot(up,floor)):Vector4.zero;
            foreach(var layer in layers){
                layer.GetPropertyBlock(properties);
                properties.SetVector(ClothFloor,plane);
                layer.SetPropertyBlock(properties);
            }
            wasGrounded=grounded;
        }

        public void Restore()
        {
            ContactPlane(false);
            foreach(var j in all){j.t.localRotation=j.local;j.t.localPosition=j.pos;}
            foreach(int index in new[]{blink,smile,mouth,focus,grin,brow}) if(index>=0)skin.SetBlendShapeWeight(index,0);
        }

        public void Sample(MotionId id,float phase,float clock,int facing=1)
        {
            var p=Choreography.Read(id,Clamp01(phase),clock);
            Apply(p,facing);
        }

        public void Apply(CloudePose p, int facing)
        {
            // Secondary bones may have moved at the last ground contact.
            // Restore their bind offsets even when scrubbing directly to a new clip.
            foreach(var j in lifted)j.t.localPosition=j.pos;
            lifted.Clear();
            face=(facing>=0?1:-1)*(p.reversed?-1:1);
            parity=1-2*p.exchange;
            floor=p.ground;
            recline=Q.AngleAxis(p.rollBack,V.right);
            heading=R(0,p.heading+(p.reversed?180:0))*recline;
            var ankleRoot=J("全ての親");
            ankleRoot.t.position=model.TransformPoint(heading*ankleRoot.rest);
            Pose(ankleRoot,Q.identity);
            var centre=J("グルーブ");
            centre.t.position=model.TransformPoint(heading*(centre.rest+P(p.forward,-p.dip,p.shift)));
            var pelvis=R(0,p.pelvis,p.bank);
            var waist=R(p.lean*.46f,Lerp(p.pelvis,p.open,.44f),p.bank+.38f*p.tilt);
            var rib=R(p.lean,p.open,p.tilt);
            var head=R(p.nod,p.look,p.cant);
            Pose("下半身",pelvis); Pose("上半身",waist); Pose("上半身2",rib);
            if(floor.weight>0){
                // Centre and groove are not at the hip sockets. Place the
                // actual pair of sockets before solving any of the limbs.
                var mid=(At(J("足.L"))+At(J("足.R")))*.5f;
                var seat=Q.Inverse(recline)*P(floor.reach,floor.clearance-SoleOffset,p.shift);
                centre.t.position+=model.TransformVector(heading*((seat-mid)*floor.weight));
            }
            Pose("首",Q.Slerp(rib,head,.5f)); Pose("頭",head);
            for(int s=-1;s<=1;s+=2){
                Pose("目"+L(s),head*R(-1,Clamp(p.gaze-p.look*.40f,-16,16)));
                Foot(s,s==1?p.lead:p.back);
                Arm(s,s==1?p.far:p.near,rib);
            }
            Hem(p,pelvis);
            Hair(p,head);
            if(p.contact>0) Ground();
            ContactPlane(p.rollBack>25);
            void Shape(int i,float v){if(i>=0)skin.SetBlendShapeWeight(i,100*Clamp01(v));}
            Shape(blink,p.blink*(1-p.smile)); Shape(smile,p.smile);
            Shape(mouth,p.mouth);Shape(focus,p.focus);Shape(grin,p.grin);Shape(brow,p.brow);
        }

        readonly List<Joint> lifted=new();
        void Ground()
        {
            // Fold the material over the solved knees, let the two side
            // panels spread along the ground and press the back hem flat.
            float Y(Joint j)=>model.InverseTransformPoint(j.t.position).y+SoleOffset;
            float knee=Max(Y(J("ひざ.L")),Y(J("ひざ.R")));
            void Drape(Joint j,float u,float a,float layer)
            {
                float amount=floor.settle*SmoothStep(0,1,InverseLerp(0,.29f,u));
                if(amount<=0)return;
                float side=Sin(a),front=Max(0,Cos(a));
                float envelope=Lerp(knee+.122f,.178f,SmoothStep(0,1,InverseLerp(.55f,1,u)));
                float limit=Lerp(.072f,envelope,Pow(front,.61f))+layer;
                float delta=Min(0,limit-Y(j));
                j.t.position+=model.TransformVector(heading*(Q.Inverse(recline)*
                    P(0,delta,side*.014f*u)*amount));
                lifted.Add(j);
            }
            void Lift(Joint j,float margin)
            {
                float lift=margin-SoleOffset-model.InverseTransformPoint(j.t.position).y;
                if(lift<=0)return;
                j.t.position+=model.TransformVector(V.up*lift);
                lifted.Add(j);
            }
            foreach(var strand in strands)Lift(strand.j,strand.type==1?.061f:.025f);
            for(int c=0;c<16;c++)
                for(int i=0;i<14;i++){
                    Drape(skirt[c,i],i/13f,c*PI/8,0);
                    float train=Max(0,-Cos(c*PI/8));
                    if(floor.effort>0 && train>.001f && i>4){
                        // Pull the lower train behind the moving heels.
                        var j=skirt[c,i];
                        j.t.position+=model.TransformVector(heading*(Q.Inverse(recline)*
                            P(-.027f*train*floor.effort,0)));
                        lifted.Add(j);
                    }
                    Lift(skirt[c,i],Lerp(.094f,.061f,InverseLerp(7,12,i)));
                }
        }

        // Analytic two-link chain. The endpoint is clamped before the cosine
        // solve. Only rotation changes, so joints never stretch at full reach.
        static V Solve(V start, V goal, V pole,float l,float r,out V end,float softness=0)
        {
            V ray=goal-start;
            float d=Clamp(ray.magnitude,Abs(l-r)+.003f,l+r-.0002f);
            // A soft stop lets the elbow open through the last few centimetres of
            // reach without an instantaneous lock. Planted legs retain exact targets.
            if(softness>0 && d>l+r-softness)
                d=l+r-Max(.0002f,softness*Exp((l+r-softness-ray.magnitude)/softness));
            V axis=ray.normalized, bend=V.ProjectOnPlane(pole,axis).normalized;
            float a=(l*l+d*d-r*r)/(2*d);
            end=start+axis*d;
            return start+axis*a+bend*Sqrt(Max(0,l*l-a*a));
        }

        void Foot(int s,FootGoal f)
        {
            string lr=L(s);
            Joint hip=J("足"+lr),knee=J("ひざ"+lr),foot=J("足首"+lr);
            V a=knee.rest-hip.rest,b=foot.rest-knee.rest;
            // The shoe rolls off its toe before the ankle leaves the floor.
            // Distances are measured on the Cloude07 sole in the bind pose.
            float radians=f.pitch*Deg2Rad;
            float clearance=(radians>0?.173f:-.055f)*Sin(radians)-.14f*(1-Cos(radians));
            V dest=P(f.reach,foot.rest.y+Max(f.up,clearance),s*f.width);
            V pole=P(1,.02f,s*f.outward);
            V start=At(hip);
            // A high kick unfolds from a compact chamber. Lead with the foot
            // before lifting the ankle, so the thigh stays clear of the corset.
            if(f.up>.105f && f.reach>0){
                V kneeLimit=start+P(.326f,-.037f,.018f*s);
                V offset=dest-kneeLimit;offset.y=0;
                float top=kneeLimit.y-Sqrt(Max(0,b.sqrMagnitude-offset.sqrMagnitude));
                float amount=SmoothStep(0,1,InverseLerp(.105f,.173f,f.up));
                dest.y-=amount*Max(0,dest.y-Max(foot.rest.y+.101f,top));
            }
            // Near a high kick the ankle ray can pass through the forward knee
            // pole. Follow the sagittal plane before that projection loses its sign.
            float pitch=s==1?floor.leadPitch:floor.rearPitch;
            if(floor.weight>0){
                float x=s==1?floor.leadX:floor.rearX;
                float h=s==1?floor.leadLift:floor.rearLift;
                float angle=pitch*Deg2Rad;
                h+=foot.rest.y+(pitch>0?.173f:-.055f)*Sin(angle)-.14f*(1-Cos(angle));
                V planted=P(x,h,s*(.121f+.015f*floor.effort));
                dest=V.Lerp(dest,Q.Inverse(recline)*planted,floor.weight);
            }
            V ray=(dest-start).normalized;
            float high=SmoothStep(0,1,InverseLerp(.42f,.85f,V.Dot(ray,pole.normalized)));
            V normal=V.Cross(V.down,pole);
            pole=V.Lerp(pole,V.Cross(normal,ray).normalized,high);
            float reachSoftness=.051f*SmoothStep(0,1,InverseLerp(.04f,.17f,f.up));
            V mid=Solve(start,dest,pole,a.magnitude,b.magnitude,out V end,reachSoftness);
            V upper=mid-start,lower=end-mid;
            int i=s>0?1:0;
            thigh[i]=upper;shank[i]=lower;
            V transverse=V.Cross(ray,pole);
            if(transverse.sqrMagnitude<.000001f)transverse=V.right;
            Pose(hip,Map(a,V.right,upper,transverse));
            Pose(knee,Map(b,V.right,lower,transverse));
            var shoe=R(f.pitch,f.turn);
            // A heel strike takes its direction from the solved shin. The
            // boot's local down axis is the outward normal of its sole.
            if(f.heelDrive>0){
                Q push=Q.FromToRotation(V.down,lower)*R(-10,f.turn);
                shoe=Q.Slerp(shoe,push,f.heelDrive);
            }
            shoe=Q.Slerp(shoe,Q.Inverse(recline)*R(pitch,f.turn),floor.weight);
            Pose(foot,shoe);
            // Keep the native MMD ankle and toe targets on the baked shoe.
            var ik=J("足ＩＫ"+lr);
            ik.t.position=foot.t.position;
            Pose(ik,shoe);
        }

        void Arm(int s,HandGoal h,Q rib)
        {
            string lr=L(s);
            var clavicle=J("肩"+lr);
            var arm=J("腕"+lr);var elbow=J("ひじ"+lr);var wrist=J("手首"+lr);
            V a=elbow.rest-arm.rest,b=wrist.rest-elbow.rest;
            V target=At(J("上半身2"))+P(h.reach,h.up,h.side);
            Pose(clavicle,Q.FromToRotation(rib*(arm.rest-clavicle.rest),rib*(arm.rest-clavicle.rest)
                +P(h.drive,h.shrug))*rib);
            V origin=At(arm);
            // Keep the elbow behind the wrist as the hands pass the hip. A fixed
            // downward pole becomes parallel to the upper arm during a dash.
            float tucked=SmoothStep(0,1,InverseLerp(.225f,-.095f,h.reach));
            V pole=P(-.35f-.83f*tucked,-1+.68f*tucked,s*(h.flare+.18f*tucked));
            float strike=SmoothStep(0,1,InverseLerp(.65f,1.72f,h.flare));
            pole=V.Lerp(pole,P(1,.24f,s*.67f),strike);
            float release=floor.armWeight;
            if(release>0){
                V goal=s==1?floor.front:floor.side;
                target=V.Lerp(target,Q.Inverse(recline)*P(goal.x,goal.y-SoleOffset,goal.z),release);
                V bend=P(-.73f+.42f*floor.settle,.06f-.64f*floor.flinch,s*(.73f+.4f*floor.settle));
                if(s>0)bend+=P(-.64f,.25f,1.64f)*floor.effort;
                pole=V.Lerp(pole,Q.Inverse(recline)*bend,release);
            }
            V mid=Solve(origin,target,pole,a.magnitude,b.magnitude,out V end,.037f);
            // Keep the inside of each bell cuff outside the two chest locks.
            // Project the estimated ribbon of hair onto the forearm segment,
            // then open the elbow before changing the wrist goal.
            V ribPos=At(J("上半身2"));
            V outside=rib*P(0,0,s);
            // Cloude wears a longer, wider lock on her anatomical left.
            float longLock=lr==".L"?.5f*(1-face*parity):0;
            V steer=V.zero;
            for(int pass=0;pass<2;pass++){
                float gap=0;
                for(int k=0;k<5;k++){
                    float h1=k*.25f;
                    V lockPos=ribPos+rib*P(.105f+.065f*h1+.008f*longLock,
                        .228f-.215f*h1,s*(.087f+longLock*.009f));
                    V segment=end-mid;
                    float t=Clamp(V.Dot(lockPos-mid,segment)/segment.sqrMagnitude,.08f,.94f);
                    V diff=mid+t*segment-lockPos;
                    float left=.087f+.009f*t+longLock*(.004f+h1*.013f)-diff.magnitude;
                    if(left<=gap)continue;
                    gap=left;
                    steer=V.Lerp(V.Lerp(diff.normalized,outside,.43f).normalized,
                                 rib*P(.44f,0,s),longLock).normalized;
                }
                gap*=1-release;
                if(gap<=0)break;
                target+=steer*(1.18f*gap);
                pole+=outside*gap*5;
                mid=Solve(origin,target,pole,a.magnitude,b.magnitude,out end,.037f);
            }
            V ba=mid-origin,bb=end-mid;
            V hinge=V.Cross(ba,bb);
            V bindHinge=V.Cross(a,V.back);
            Q armDelta=Map(a,bindHinge,ba,hinge);
            Q foreDelta=Map(b,bindHinge,bb,hinge);
            Pose(arm,armDelta);
            Pose(elbow,foreDelta);
            V dir=P(Cos(h.angle*Deg2Rad),Sin(h.angle*Deg2Rad),h.inward);
            V thumb=P(-Sin(h.angle*Deg2Rad)*h.thumb,Cos(h.angle*Deg2Rad)*h.thumb,-s);
            V hand=J("中指１"+lr).rest-wrist.rest;
            V radial=V.ProjectOnPlane(J("人指１"+lr).rest-J("小指１"+lr).rest,hand).normalized;
            // In a backswing, continue along the forearm and turn the palm in.
            // Keep a relaxed bend without forcing the wrist past its natural arc.
            dir=V.Slerp(dir.normalized,bb.normalized,.77f*tucked);
            thumb=V.Slerp(thumb.normalized,foreDelta*radial,.81f*tucked);
            // Carry the thumb with the wrist so the wrist stays in line with
            // the ulna when the fist closes, including through a side change.
            float fist=SmoothStep(0,1,InverseLerp(.63f,.975f,h.curl));
            V aligned=V.Slerp(dir.normalized,bb.normalized,.89f*fist);
            thumb=Q.FromToRotation(dir,aligned)*thumb;
            dir=aligned;
            if(release>0){
                V down=Q.Inverse(recline)*V.down;
                float post=s<0?floor.brace:0;
                float flat=Max(post,Max(floor.settle,s<0?1-SmoothStep(0,1,InverseLerp(.11f,.315f,floor.side.y)):0));
                V line=Q.Inverse(recline)*P(1-.93f*post,-.22f,s*(.17f+.89f*post));
                V fingers=V.Slerp(bb.normalized,line.normalized,flat);
                V radialAxis=V.Cross(fingers,down)*(s*face);
                V sideAxis=foreDelta*radial;
                dir=V.Slerp(dir,fingers,release);
                thumb=V.Slerp(thumb,V.Slerp(sideAxis,radialAxis,flat),release);
            }
            Q aim=Q.AngleAxis(h.roll*face*(1-release),dir)*Map(hand,radial,dir,thumb);
            Q twistEnd=Q.FromToRotation(aim*b,bb)*aim;
            for(int i=1;i<=3;i++) Pose("手捩"+i+lr,Q.Slerp(foreDelta,twistEnd,i*.25f));
            Pose("手捩"+lr,twistEnd);
            Pose(wrist,aim);
            // Abduction around the palm normal and three separate flexion joints.
            // Curl starts at the big knuckle, then rolls along the finger.
            float v=Clamp01(h.curl);
            V d=hand.normalized;
            V axis=V.Cross(d,radial).normalized;
            V palm=V.Cross(radial,d)*s*face;
            float relax=1-SmoothStep(0,1,InverseLerp(.58f,.97f,v));
            for(int index=0;index<4;index++)
            {
                string digit=Fingers[index];
                float f=Clamp01(v+h.fingers[index]);
                float knuckle=f*(index switch {0=>91,1=>91,2=>93,_=>92});
                float middle=118*Clamp01(f*(.72f+.33f*f)+h.tip*relax);
                float tip=56*Clamp01(.67f*f+.36f*f*f+1.13f*h.tip*relax);
                float fan=index switch {0=>10,1=>2,2=>-5,_=>-16};
                float converge=index switch {0=>-6,1=>7,2=>17,_=>24};
                Q spread=Q.AngleAxis(fan*h.fan*relax,axis)
                    *Q.AngleAxis(converge*fist*s*face,d);
                Q turn(float angle)=>aim*spread*Q.AngleAxis(s*face*angle,radial);
                // Move the metacarpal pad with the curl to keep the first
                // phalanx clear of the palm. Rebuild from rest on every seek.
                Joint baseJoint=J(digit+"１"+lr);
                float pad=index switch {0=>.0051f,1=>.00192f,2=>.0007f,_=>.002f};
                V offset=(d*(index==2?.0041f:.0031f)+palm*pad)*f;
                // Let the knuckles bunch as the last two digits fold in.
                float gather=index switch {0=>.0017f,1=>0,2=>.0032f,_=>.0038f};
                offset+=radial*(gather*fist);
                baseJoint.t.position=baseJoint.t.parent.TransformPoint(baseJoint.pos)
                    +model.TransformVector(heading*aim*offset);
                Pose(baseJoint,turn(knuckle));
                Pose(digit+"２"+lr,turn(knuckle+middle));
                Pose(digit+"３"+lr,turn(knuckle+middle+tip));
            }
            var thumb0=J("親指０"+lr);var thumb1=J("親指１"+lr);var thumb2=J("親指２"+lr);
            V a0=thumb1.rest-thumb0.rest, a1=thumb2.rest-thumb1.rest;
            // The thumb pivots away from the palm before crossing the index
            // finger. On release the distal joint clears the index finger first.
            float close=Clamp01(Min(v+h.fingers.x,v+h.oppose));
            Q Flex(V from,V to,float a,float b) => aim*Q.Slerp(
                Q.AngleAxis(11*h.fan*relax,axis),Q.FromToRotation(from,to),
                SmoothStep(0,1,InverseLerp(a,b,close)));
            float lockIn=SmoothStep(0,1,InverseLerp(.88f,1,close));
            // Slide the thumb pad towards the knuckles only as the grip locks.
            // Without this translation the glove leaves a gap in side view.
            thumb0.t.position=thumb0.t.parent.TransformPoint(thumb0.pos)
                +model.TransformVector(heading*aim*((.005f*d+.002f*palm+.002f*radial)*lockIn));
            V first=(.46f+.03f*lockIn)*d+.9f*palm+.81f*radial;
            V second=(.84f-.51f*lockIn)*d+(.69f+.31f*lockIn)*palm-(.2f+.87f*lockIn)*radial;
            Pose(thumb0,Flex(a0,first,.08f,.75f));
            Pose(thumb1,Flex(a1,second,.52f,1));
            Pose(thumb2,Flex(a1,.56f*d+.34f*palm-radial,.70f,1));
        }
        // Measure leg bend in the action plane. Yawing the pelvis must not
        // make an extended leg appear shorter to the skirt solver.
        void Hem(CloudePose p,Q pelvis)
        {
            float Bend(V v)=>Clamp(Atan2(-v.z,-v.y)*Rad2Deg,-87,125);
            float l=Bend(thigh[1]),r=Bend(thigh[0]),ls=Bend(shank[1]),rs=Bend(shank[0]);
            float peak=Max(l,r),heel=Min(ls,rs),shin=Max(ls,rs);
            float raised=SmoothStep(0,1,InverseLerp(38,87,peak));
            float extended=SmoothStep(0,1,InverseLerp(9,63,shin));
            float kneel=SmoothStep(0,1,InverseLerp(.32f,.528f,p.dip));
            float bias=Clamp((l-r)*.0044f,-.215f,.215f);
            float wide=SmoothStep(0,1,InverseLerp(12,59,peak));
            for(int c=0;c<16;c++){
                float angle=c*PI/8*face-p.pelvis*Deg2Rad,f=Cos(angle),s=Sin(angle);
                float side=SmoothStep(0,1,InverseLerp(-.86f,.86f,s));
                float front=SmoothStep(0,1,InverseLerp(-.36f,.51f,f+bias*s));
                float want=Lerp(Lerp(r,l,side),peak,.59f+raised*.36f);
                float fold=Clamp(want-5+3*raised,0,97);
                float wind=Sin(p.clock*PI+c*PI/8*face*parity);
                float back=Max(0,-f);
                float drag=Min(0,Min(heel*.71f,Min(l,r))+5);
                var top=skirt[c,0];
                float lift=raised*front;
                float collar=SmoothStep(0,1,InverseLerp(52,93,peak));
                V shift=P(front*(.016f*wide+.021f*raised)-.121f*back*kneel,(.073f-.004f*kneel)*lift+.028f*kneel,
                          (.021f*wide+.034f*raised+.018f*collar)*s);
                shift+=P(.018f*front*collar,.018f*collar*front);
                top.t.position=top.t.parent.TransformPoint(top.pos)+model.rotation*heading*shift;
                for(int i=0;i<14;i++)
                {
                    float u=i/13f;
                    float flare=(4+p.flare+1.5f*wind*u)*(1-.37f*u);
                    float hinge=SmoothStep(0,1,InverseLerp(.249f,.532f,u));
                    // Shape the lower edge around the shin independently. A bent
                    // leg lets the cloth fall while a kick carries the hem out.
                    float ankle=Clamp(shin+4,-22,90);
                    float trail=Lerp(0,ankle,extended)+extended*3;
                    trail+=6*raised*(1-extended);
                    float pitch=front*Lerp(fold,trail,hinge)+back*drag*(.34f+.72f*u);
                    pitch+=p.cloth*(.22f+u)+f*flare*(1-.84f*raised);
                    float step=SmoothStep(0,1,InverseLerp(-.212f,-.37f,p.back.reach));
                    pitch-=step*back*(6+11*u);
                    pitch-=this.floor.effort*back*17*hinge;
                    float spread=s*(flare+5+fold*.162f)+p.sway*u;
                    float floor=SmoothStep(0,1,InverseLerp(.22f,.89f,u))*p.drop;
                    pitch+=f*floor*Lerp(24,11,front);
                    spread+=s*floor*21;
                    float behind=SmoothStep(0,1,InverseLerp(.12f,.82f,back));
                    pitch=Lerp(pitch,-54+8*u,kneel*behind);
                    spread=Lerp(spread,s*(28+25*u),kneel);
                    float yaw=p.pelvis+p.spin*u*(.58f+.42f*u);
                    Pose(skirt[c,i],R(0,0,spread)*R(-pitch,0)*R(0,yaw,p.bank*(1-u)));
                    // Let the front folds gather over the shin as the heel
                    // shoots out. Work up the train without moving the waist.
                    float gather=p.lead.heelDrive*front*SmoothStep(0,1,InverseLerp(.31f,.61f,u));
                    if(gather>0){
                        var panel=skirt[c,i];
                        panel.t.position+=model.TransformVector(heading*P(-.023f,.006f,.006f*s)*gather);
                        lifted.Add(panel);
                    }
                }
            }
            ribbonLift=Clamp(peak-5,2,96);
        }
        float ribbonLift;

        void Hair(CloudePose p,Q head)
        {
            foreach(var it in strands)
            {
                var j=it.j;float a=it.power,s=it.side*face;
                float wave=Sin(p.clock*PI+j.rest.x*face*parity*6-a*2.4f);
                if(it.type==1)
                {
                    float release=SmoothStep(.17f,.94f,Clamp01(a*1.53f));
                    float pitch=Lerp(p.nod,6+p.hair,release)+1.8f*wave+4;
                    float yaw=Lerp(p.look,p.open*.69f,release)+p.spin*a*.44f+p.carry*a+p.drag*a*a;
                    float tilt=Lerp(p.cant,3*s,release)+p.sway*a+wave*2.8f*parity;
                    Pose(j,R(pitch,yaw,tilt));
                }
                else if(it.type==5){
                    // Upper cravat and the three independent sashes at the waist.
                    if(j.rest.y>1.26f)j.t.localRotation=j.local*Q.Euler(1.3f*wave,1.6f*wave,0);
                    else{
                        float u=InverseLerp(1.11f,.81f,j.rest.y);
                        float active=SmoothStep(0,1,InverseLerp(27,74,ribbonLift));
                        float gather=SmoothStep(0,1,InverseLerp(.31f,.52f,p.dip));
                        float lift=8+ribbonLift*(1-.24f*u)+p.ribbons*.44f*u-13*floor.settle*u+3*active+.52f*p.flare*(1-active);
                        // The longer sash crosses the skirt on the reverse bow.
                        // Keep the extra standoff on that side of the costume.
                        float standoff=p.sashClearance*.5f*(1-face*parity);
                        if(j.t.name.EndsWith(".001"))
                            j.t.position=j.t.parent.TransformPoint(j.pos)+model.rotation*heading*
                                P(.03f*active+.0018f*p.flare*(1-active)+.052f*floor.effort+standoff,
                                  .031f*active+.0024f*Min(0,p.lean)*active+.009f*gather+.037f*floor.effort);
                        Pose(j,R(-lift,0,3*s+wave*3*parity+p.sway*.59f*u)
                            *R(0,Lerp(p.open,p.pelvis,.73f)+p.spin*.4f*u));
                    }
                }
                else if(j.t.name.StartsWith("sideHair_5_")){
                    if(j.t.name.StartsWith("sideHair_5_2."))
                        j.t.position=j.t.parent.TransformPoint(j.pos)+model.rotation*heading*
                            R(p.lean,p.open,p.tilt)*P(it.side>0?-.105f:-.024f,0,-s*(it.side>0?.129f:.068f));
                    float draw=SmoothStep(0,1,InverseLerp(1.5f,1.16f,j.rest.y));
                    Pose(j,R(0,Lerp(p.look,p.open,draw)+.18f*p.carry)
                        *R(Lerp(p.nod,p.lean,.46f)-3+1.16f*wave-6*draw,0,-s*(31-22*draw)+.4f*p.sway));
                }
                else if(it.type==4)
                    Pose(j,R(.24f*p.nod+3*wave+.19f*p.hair,p.look,.24f*p.cant+2*s+p.sway));
                else Pose(j,head*R(1.5f*wave+.079f*p.hair,s*wave,1.35f*wave*parity));
            }
        }
    }
}
