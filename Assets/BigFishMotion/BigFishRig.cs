using MotionKinematics;
using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using Q = UnityEngine.Quaternion;
using V = UnityEngine.Vector3;

namespace BigFish.Motion
{
    // One instance per pristine BigFish07 clone. The host owns translation and the
    // horizontal facing. Sampling never advances a clock, writes input or moves the host.
    public sealed class BigFishRig
    {
        static readonly string[] Fingers={"人指","中指","薬指","小指"};
        readonly Transform model;
        readonly SkinnedMeshRenderer skin;
        sealed class Joint
        {
            public Transform t;
            public Q bind, local;
            public V rest, pos;
        }
        readonly Dictionary<string,Joint> bones = new();
        readonly List<Joint> all = new();
        readonly List<(Joint j, float power, float side, int type)> strands = new();
        readonly Joint[,] skirt = new Joint[16,14], bib = new Joint[8,5];
        readonly Joint[] tail = new Joint[7];
        readonly int blink, smile, mouth, pout, grin, brow;
        Q heading, recline;
        GroundPath floor;
        float parity;
        readonly V[] thigh = new V[2];
        readonly V[] shank = new V[2];
        int face;
        Q pivot;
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
        public BigFishRig(Transform root)
        {
            model=root;
            skin=root.GetComponentInChildren<SkinnedMeshRenderer>();
            if(!skin || !skin.sharedMesh) throw new ArgumentException("Expected an instance of EFStudio/BigFish07");
            SoleOffset=-model.InverseTransformPoint(skin.rootBone.position).y;
            var mesh=skin.sharedMesh;
            blink=mesh.GetBlendShapeIndex("まばたき");
            smile=mesh.GetBlendShapeIndex("笑い");
            mouth=mesh.GetBlendShapeIndex("あ");
            pout=mesh.GetBlendShapeIndex("う");
            brow=mesh.GetBlendShapeIndex("上");
            grin=mesh.GetBlendShapeIndex("にっこり");
            foreach(Transform t in skin.rootBone.GetComponentsInChildren<Transform>(true))
            {
                var j=new Joint{t=t,bind=Q.Inverse(root.rotation)*t.rotation,local=t.localRotation,
                                rest=root.InverseTransformPoint(t.position),pos=t.localPosition};
                bones.Add(t.name,j);
                all.Add(j);
                var n=t.name;
                int k=n.StartsWith("backHair_")?1:n.StartsWith("frontHair_")?2:
                     n.StartsWith("sideHair_")?3:n.StartsWith("ahoge")?4:
                     n.Contains("ribbon_")?5:0;
                if(k==0)continue;
                float a=Clamp01((1.53f-j.rest.y)/.55f);
                float s=n.Contains(".L")?1:n.Contains(".R")?-1:0;
                strands.Add((j,a,s,k));
            }
            for(int c=0;c<16;c++) for(int i=0;i<14;i++)skirt[c,i]=J($"Skirt_C{c:00}_R{i:00}");
            for(int c=0;c<8;c++) for(int i=0;i<5;i++)bib[c,i]=J($"apron_C{c:00}_R{i:00}");
            for(int i=0;i<7;i++)tail[i]=J($"tail.{i+1:000}");
        }

        public void Restore()
        {
            foreach(var j in all){j.t.localRotation=j.local;j.t.localPosition=j.pos;}
            foreach(int index in new[]{blink,smile,mouth,pout,grin,brow}) if(index>=0)skin.SetBlendShapeWeight(index,0);
        }

        public void Sample(MotionId id,float phase,float clock,int facing=1)
        {
            var p=Choreography.Read(id,Clamp01(phase),clock);
            Apply(p,facing);
        }

        public void Apply(FishPose p, int facing)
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
            pivot=R(0,p.turn);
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
            Fluke(p);
            Hair(p,head);
            if(p.contact>0) Ground();
            void Shape(int i,float v){if(i>=0)skin.SetBlendShapeWeight(i,100*Clamp01(v));}
            Shape(blink,p.blink*(1-p.smile)); Shape(smile,p.smile);
            Shape(mouth,p.mouth);Shape(pout,p.pout);Shape(grin,p.grin);Shape(brow,p.brow);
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
                float clearShin=.267f+.101f*SmoothStep(0,1,InverseLerp(.234f,.328f,knee));
                float envelope=Lerp(knee+.129f,clearShin,SmoothStep(0,1,InverseLerp(.72f,1,u)));
                float limit=Lerp(.072f,envelope,Pow(front,.61f))+layer;
                if(layer>0)limit-=.026f*u;
                float delta=Min(0,limit-Y(j));
                // A compressed front panel still has to clear the shin.
                float bridge=SmoothStep(0,1,InverseLerp(.21f,.62f,front));
                float pad=bridge*SmoothStep(0,1,InverseLerp(.2f,.51f,u));
                delta=Lerp(delta,limit-Y(j),pad);
                j.t.position+=model.TransformVector(heading*(Q.Inverse(recline)*
                    P(0,delta,side*.015f*u)*amount));
                lifted.Add(j);
            }
            void Lift(Joint j,float margin)
            {
                float lift=margin-SoleOffset-model.InverseTransformPoint(j.t.position).y;
                if(lift<=0)return;
                j.t.position+=model.TransformVector(V.up*lift);
                lifted.Add(j);
            }
            foreach(var strand in strands)Lift(strand.j,strand.type==1?.079f:strand.type==5?.087f:.025f);
            for(int c=0;c<16;c++)
                for(int i=0;i<14;i++){
                    Drape(skirt[c,i],i/13f,c*PI/8,0);
                    float rear=Max(0,-Cos(c*PI/8));
                    Lift(skirt[c,i],.056f-.03f*rear*floor.settle);
                }
            for(int c=0;c<8;c++)
                for(int i=0;i<5;i++){
                    Drape(bib[c,i],i*.15f,(c-3.5f)*.234f,.019f);
                    Lift(bib[c,i],.039f);
                }
            foreach(var joint in tail)Lift(joint,.167f);
            for(int s=-1;s<=1;s+=2){
                Lift(J("ear"+L(s)+".002"),.042f);
                Lift(J("ear"+L(s)+".003"),.064f);
                Lift(J("tail_a"+L(s)+".001"),.122f);
                Lift(J("tail_a"+L(s)+".002"),.163f);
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
            // Distances are measured on the BigFish07 sole in the bind pose.
            float radians=f.pitch*Deg2Rad;
            float clearance=(radians>0?.135f:-.057f)*Sin(radians)-.130f*(1-Cos(radians));
            V dest=pivot*P(f.reach,foot.rest.y+Max(f.up,clearance),s*f.width);
            V pole=pivot*P(1,.02f,s*f.outward);
            V start=At(hip);
            // The high kick unfolds with the ankle travelling out first.
            // Prevent the compressed knee from rolling up into the rib cage.
            if(f.up>.22f){
                V limit=start+P(.409f,-.048f,.034f*s);
                V off=dest-limit; off.y=0;
                float y=limit.y-Sqrt(Max(0,b.sqrMagnitude-off.sqrMagnitude));
                dest.y-=Max(0,dest.y-y)*SmoothStep(0,1,InverseLerp(.22f,.48f,f.up));
            }
            // Near a high kick the ankle ray can pass through the forward knee
            // pole. Follow the sagittal plane before that projection loses its sign.
            float pitch=s==1?floor.leadPitch:floor.rearPitch;
            if(floor.weight>0){
                float x=s==1?floor.leadX:floor.rearX;
                float h=s==1?floor.leadLift:floor.rearLift;
                float angle=pitch*Deg2Rad;
                h+=foot.rest.y+(pitch>0?.135f:-.057f)*Sin(angle)-.130f*(1-Cos(angle));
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
            var shoe=pivot*R(f.pitch,f.turn);
            shoe=Q.Slerp(shoe,Q.Inverse(recline)*R(pitch,f.turn),floor.weight);
            Pose(foot,shoe);
        }

        void Arm(int s,HandGoal h,Q rib)
        {
            string lr=L(s);
            var clavicle=J("肩"+lr);
            var arm=J("腕"+lr);var elbow=J("ひじ"+lr);var wrist=J("手首"+lr);
            V a=elbow.rest-arm.rest,b=wrist.rest-elbow.rest;
            V target=At(J("上半身2"))+pivot*P(h.reach,h.up,h.side);
            Pose(clavicle,Q.FromToRotation(rib*(arm.rest-clavicle.rest),rib*(arm.rest-clavicle.rest)
                +P(h.drive,h.shrug))*rib);
            V origin=At(arm);
            // Keep the elbow behind the wrist as the hands pass the hip. A fixed
            // downward pole becomes parallel to the upper arm during a dash.
            float tucked=SmoothStep(0,1,InverseLerp(.225f,-.095f,h.reach));
            V pole=pivot*P(-.35f-.83f*tucked,-1+.68f*tucked,s*(h.flare+.18f*tucked));
            float release=floor.armWeight;
            if(release>0){
                V goal=s==1?floor.front:floor.side;
                target=V.Lerp(target,Q.Inverse(recline)*P(goal.x,goal.y-SoleOffset,goal.z),release);
                V bend=P(-.73f+.42f*floor.settle,.06f-.64f*floor.flinch,s*(.73f+.4f*floor.settle));
                pole=V.Lerp(pole,Q.Inverse(recline)*bend,release);
            }
            V mid=Solve(origin,target,pole,a.magnitude,b.magnitude,out V end,.052f);
            V ba=mid-origin,bb=end-mid;
            V hinge=V.Cross(ba,bb);
            V bindHinge=V.Cross(a,V.back);
            Q armDelta=Map(a,bindHinge,ba,hinge);
            Q foreDelta=Map(b,bindHinge,bb,hinge);
            Pose(arm,armDelta);
            Pose(elbow,foreDelta);
            V dir=pivot*P(Cos(h.angle*Deg2Rad),Sin(h.angle*Deg2Rad),h.inward);
            V thumb=pivot*P(-Sin(h.angle*Deg2Rad)*h.thumb,Cos(h.angle*Deg2Rad)*h.thumb,-s);
            V hand=J("中指１"+lr).rest-wrist.rest;
            // In a backswing, continue along the forearm and turn the palm in.
            // Keep a relaxed bend without forcing the wrist past its natural arc.
            dir=V.Slerp(dir.normalized,bb.normalized,.77f*tucked);
            thumb=V.Slerp(thumb.normalized,foreDelta*V.back,.81f*tucked);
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
                V sideAxis=foreDelta*V.back;
                dir=V.Slerp(dir,fingers,release);
                thumb=V.Slerp(thumb,V.Slerp(sideAxis,radialAxis,flat),release);
            }
            Q aim=Q.AngleAxis(h.roll*face*(1-release),dir)*Map(hand,V.back,dir,thumb);
            Q twistEnd=Q.FromToRotation(aim*b,bb)*aim;
            for(int i=1;i<=3;i++) Pose("手捩"+i+lr,Q.Slerp(foreDelta,twistEnd,i*.25f));
            Pose("手捩"+lr,twistEnd);
            Pose(wrist,aim);
            // Abduction around the palm normal and three separate flexion joints.
            // Curl starts at the big knuckle, then rolls along the finger.
            float v=Clamp01(h.curl);
            V d=hand.normalized;
            V axis=V.Cross(d,V.back).normalized;
            V palm=V.Cross(V.back,d)*s*face;
            float relax=1-SmoothStep(0,1,InverseLerp(.58f,.97f,v));
            for(int index=0;index<4;index++)
            {
                string digit=Fingers[index];
                float f=Clamp01(v+h.fingers[index]);
                float knuckle=f*(index switch {0=>89,1=>87,2=>87,_=>84});
                float middle=91*Clamp01(f*(.72f+.33f*f)+h.tip*relax);
                float tip=30*Clamp01(.67f*f+.36f*f*f+1.13f*h.tip*relax);
                float fan=index switch {0=>10,1=>2,2=>-5,_=>-16};
                float converge=index switch {0=>-8,1=>2,2=>13,_=>20};
                Q spread=Q.AngleAxis(fan*h.fan*relax,axis)
                    *Q.AngleAxis(converge*fist*s*face,d);
                Q turn(float angle)=>aim*spread*Q.AngleAxis(s*face*angle,V.back);
                // Move the metacarpal pad with the curl to keep the first
                // phalanx clear of the palm. Rebuild from rest on every seek.
                Joint baseJoint=J(digit+"１"+lr);
                float pad=index switch {0=>.0092f,1=>.0073f,2=>.0098f,_=>.0125f};
                V offset=(d*(index==2?.005f:index==1?.0045f:.003f)+palm*pad)*f;
                // Let the knuckles bunch as the last two digits fold in.
                float gather=index switch {0=>-.0007f,1=>0,2=>.0016f,_=>.007f};
                offset+=V.back*(gather*fist);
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
            // Roll the thumb pad over the index and middle fingers once the
            // fingertips have tucked in. Rebuild from bind for every sample.
            thumb0.t.position=thumb0.t.parent.TransformPoint(thumb0.pos)
                +model.TransformVector(heading*aim*((d-palm+V.back)*(.001f*lockIn)));
            V first=(.63f+.15f*lockIn)*d+.9f*palm-.94f*V.forward;
            V second=(.81f-.13f*lockIn)*d+(.87f+.13f*lockIn)*palm+(.20f+.79f*lockIn)*V.forward;
            Pose(thumb0,Flex(a0,first,.08f,.75f));
            Pose(thumb1,Flex(a1,second,.52f,1));
            Pose(thumb2,Flex(a1,.62f*d-.37f*palm+V.forward,.70f,1));
        }
        // Each spoke follows both legs with a soft angular falloff. The apron
        // samples the same front arc, with an additional standoff from the fabric.
        void Hem(FishPose p, Q pelvis)
        {
            Q inv=Q.Inverse(pelvis);
            V l=inv*thigh[1],r=inv*thigh[0],ls=inv*shank[1],rs=inv*shank[0];
            float Bend(V v) => Clamp(Atan2(-v.z,-v.y)*Rad2Deg,-75,106);
            float frontL=Bend(l),frontR=Bend(r),rearL=Bend(ls),rearR=Bend(rs);
            void Panel(Joint[,] ring,int c,int n,float angle,bool outer)
            {
                float f=Cos(angle),x=Sin(angle)*face;
                float wl=SmoothStep(0,1,InverseLerp(-.84f,.84f,x));
                float ft=Lerp(frontR,frontL,wl),bk=Lerp(rearR,rearL,wl);
                float peak=Max(frontR,frontL);
                float high=SmoothStep(0,1,InverseLerp(47,83,peak));
                float sideBias=Clamp((frontL-frontR)*.004f,-.28f,.28f);
                float weight=SmoothStep(0,1,InverseLerp(-.68f,.35f,f+x*sideBias));
                float desired=Max(0,Lerp(ft,peak,.43f+high*.49f)-8f);
                float fold=Min(85,desired*1.045f);
                float back=Min(0,Min(bk*.48f,ft)+12);
                float tuck=SmoothStep(0,1,InverseLerp(.086f,.21f,p.back.up))*
                           SmoothStep(0,1,InverseLerp(-.126f,-.235f,p.back.reach));
                float fan=5.3f+p.flare+Max(0,p.dip-.065f)*22+11*tuck*Max(0,-f);
                float wave=Sin(p.clock*PI+angle*face*parity)*1.25f;
                V origin=ring[c,0].t.parent.TransformPoint(ring[c,0].pos);
                float lift=SmoothStep(0,1,InverseLerp(44,85,peak))*weight;
                float widen=SmoothStep(0,1,InverseLerp(21,65,peak));
                // Both thighs share the front waistband during the double
                // kick. Give the upper row room before the hem unfolds.
                float both=SmoothStep(0,1,InverseLerp(.17f,.414f,Min(p.lead.up,p.back.up)));
                ring[c,0].t.position=origin+model.rotation*heading*pelvis*P(
                    (.052f+.037f*both)*lift+(outer?.018f:0)*high,
                    (.054f+.022f*(1-floor.weight)+.016f*both)*lift*(outer?1.19f:1),
                    (.061f*widen+.007f*floor.settle)*x);
                for(int i=0;i<n;i++)
                {
                    float u=i/(n-1f);
                    float depth=outer?u*.59f:u;
                    float follow=1-(.58f-.34f*high)*SmoothStep(0,1,depth);
                    float wind=p.cloth*(.23f+depth);
                    float flare=(fan+wave*depth)*(1-.4f*depth);
                    float kick=weight*fold*follow;
                    float crouch=SmoothStep(0,1,InverseLerp(-.28f,-.446f,p.back.reach));
                    float pitch=kick+wind+f*flare*(1-.81f*high)+Max(-f,0)*back*(.48f+.46f*depth);
                    pitch+=Max(0,f)*(floor.settle*8+floor.lag*4+
                        SmoothStep(0,1,InverseLerp(.29f,.418f,p.lead.reach))*(1-high)*8);
                    float side=x*(flare+4+weight*high*3+fold*.15f+23*floor.effort+4*floor.lag)+p.sway*depth;
                    if(outer)pitch-=1.6f+4*depth+kick*.147f+13*floor.settle*depth+floor.effort;
                    float crease=SmoothStep(0,1,InverseLerp(.38f,.84f,depth));
                    pitch+=floor.effort*Max(0,f)*(5-24*crease);
                    pitch+=4*weight*high;
                    pitch-=Max(0,-f)*(tuck*11+17*crouch);
                    pitch+=high*weight*(4+10*crease)*(1-floor.weight);
                    Pose(ring[c,i],pelvis*R(0,p.spin*depth*(.7f+.3f*depth),side)*R(-pitch,0));
                }
            }
            for(int c=0;c<16;c++)Panel(skirt,c,14,c*PI/8,false);
            for(int c=0;c<8;c++)Panel(bib,c,5,(c-3.5f)*.234f,true);
        }

        void Fluke(FishPose p)
        {
            for(int i=0;i<7;i++){
                float a=i/6f;
                float v=Sin(p.clock*PI-1.7f*a);
                float angle=9+v*(6+10*a)+p.tail*(.60f+.4f*a)+7*a*Sin(p.clock*PI*.5f)
                    +p.crest*(1.5f*a-0.52f);
                float yaw=p.pelvis*(1-a)*.54f+parity*((10+5*a)*Sin(p.clock*PI*.5f-a*1.7f)+26*a*a)
                       +p.sweep*(.38f+.62f*a)+p.lag*(.29f+.71f*a);
                float flat=i switch {0=>23,1=>32,2=>41,3=>26,4=>0,5=>-54,_=>-65};
                Pose(tail[i],R(Lerp(angle,flat,p.straight),Lerp(yaw,-9-11*a,p.straight),
                    parity*(26*a+8*Sin(p.clock*PI-a*1.9f))+p.straight*27*a));
            }
            var end=Q.Inverse(model.rotation*heading)*tail[6].t.rotation*Q.Inverse(tail[6].bind);
            for(int s=-1;s<=1;s+=2){
                var q=end*R(7*Sin(p.clock*PI-2.2f),s*10+parity*31,s*3+parity*7);
                Pose("tail_a"+L(s)+".001",q);
                Pose("tail_a"+L(s)+".002",q*R(7*Sin(p.clock*PI-2.7f),s*4,s*4));
            }
        }

        void Hair(FishPose p,Q head)
        {
            foreach(var it in strands)
            {
                var j=it.j;float a=it.power,s=it.side*face;
                float wave=Sin(p.clock*PI+j.rest.x*face*parity*6-a*2.4f);
                if(it.type==1)
                {
                    float release=SmoothStep(.18f,.9f,a);
                    float pitch=Lerp(p.nod,4+p.hair,release)+1.8f*wave+3;
                    float yaw=Lerp(p.look,p.open*.57f,release)+p.spin*a*.45f+p.carry*a+p.drag*a*a;
                    float tilt=Lerp(p.cant,3*s,release)+p.sway*a+wave*3*parity;
                    Pose(j,R(pitch,yaw,tilt));
                }
                else if(it.type==5){
                    var local=j.local;
                    j.t.localRotation=local*Q.Euler(.75f*wave+.08f*p.cloth,1.7f*wave,0);
                }
                else Pose(j,head*R(wave*(it.type==4?5:1.4f),s*wave,1.3f*wave*parity));
            }
        }
    }
}
