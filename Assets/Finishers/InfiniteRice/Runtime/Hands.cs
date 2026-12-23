using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace InfiniteRice
{
    internal sealed partial class V7Performance
    {
        static float Ease(float a,float b,float f)=>SmoothStep(0,1,InverseLerp(a,b,f));
        static V Path(float t,float length,V a,V da,V b,V db){
            t=Clamp01(t/length);
            return V.LerpUnclamped(a,b,t*t*(3-2*t))+length*t*(1-t)*(da*(1-t)-db*t);
        }
        // Keep the elbow plane independent of the straight-arm singularity.
        void Reach(int side,V goal,Q orientation,V pole,float influence=1f){
            var arm=limbs[side,0];var elbow=limbs[side,1];var wrist=limbs[side,2];
            V u=elbow.position-arm.position,v=wrist.position-elbow.position;
            V target=V.Lerp(u+v,goal-arm.position,influence);
            V axis=target.normalized;
            float reach=u.magnitude+v.magnitude, d=target.magnitude;
            float soft=reach-.013f;
            if(d>soft)d=soft+.012f*(1-Exp(-(d-soft)/.012f));
            d=Max(d,Abs(u.magnitude-v.magnitude)+.002f);
            float t=(d*d+u.sqrMagnitude-v.sqrMagnitude)/(2*d);
            V wanted=V.ProjectOnPlane(pole,axis).normalized;
            if(influence<1)wanted=V.Slerp(V.ProjectOnPlane(u,axis).normalized,wanted,influence);
            V mid=axis*t+wanted*Sqrt(Max(0,u.sqrMagnitude-t*t));
            var keep=Q.Slerp(wrist.rotation,orientation,influence);
            arm.rotation=Q.FromToRotation(u,mid)*arm.rotation;
            elbow.rotation=Q.FromToRotation(wrist.position-elbow.position,axis*d-mid)*elbow.rotation;
            wrist.rotation=keep;
        }
        static float Underside(float r){
            if(r<.081f)return 0;
            if(r<.121f)return Lerp(.012f,.037f,InverseLerp(.081f,.121f,r));
            if(r<.15f)return Lerp(.037f,.063f,InverseLerp(.121f,.15f,r));
            if(r<.175f)return Lerp(.063f,.096f,InverseLerp(.15f,.175f,r));
            return Lerp(.096f,.139f,InverseLerp(.175f,.19f,r));
        }
        // Left palm takes the weight, right hand steadies the rim.
        void Carry(float f){
            var shot=Read(Min(77,f));
            var turn=shot.turn;
            var inv=Q.Inverse(turn);
            V center=shot.bowl+actor.position;
            const float scale=.77f;
            float tighten=Ease(33,40,f)-Ease(57,64,f)+.7f*Pulse(f,72,4);
            float drive=Ease(64,75,f);
            for(int i=0;i<2;i++){
                bool support=i==0;
                var wrist=limbs[i,2];
                int sign=support?1:-1;
                float after=Max(0,f-77);
                float release=Ease(75.6f+i*.36f,79.4f+i*.5f,f);
                V loc=support?new V(.161f-.009f*tighten,-.0325f+.004f*drive,.058f+.012f*drive):
                    new V(-.192f-.0044f*tighten,.029f+.004f*tighten,.019f-.007f*drive);
                V contact=center+turn*(loc*scale);
                Q facing;
                if(support){
                    V along=fingers[i,1,0].position-wrist.position;
                    V across=fingers[i,0,0].position-fingers[i,3,0].position;
                    var hold=Q.LookRotation(new V(-.64f,.15f-.038f*drive,-.81f),
                        new V(.9f,.32f+.12f*tighten,-.43f));
                    // Turn the palm through a raised intermediate pose. A direct slerp
                    // to the moving recovery key changes hemispheres at the apex.
                    Q palm=turn*hold;
                    if(after>0){
                        Q open=Q.LookRotation(new V(.68f,.87f,-.36f),new V(-.30f,.79f,-.12f));
                        Q finish=Q.LookRotation(new V(.945f,.35f,.16f),new V(.14f,.22f,-.98f));
                        float spin=Ease(77,84.2f,f);
                        palm=Q.Slerp(Q.Slerp(palm,open,spin),Q.Slerp(open,finish,spin),spin);
                    }
                    facing=palm*Q.Inverse(Q.LookRotation(along,across))*wrist.rotation;
                }else{
                    facing=turn*Q.Euler(0,-8.5f,24f-2*tighten)*inv*wrist.rotation;
                }
                float recover=Ease(90.7f,94.5f,f);
                V pole=new V(sign*.64f,-1,.065f+drive*.27f);
                if(after>0){
                    V first=support?new V(.375f,1.488f,.241f):new V(.33f,1.496f,-.072f);
                    V slope=support?new V(.006f,-.005f,.002f):new V(-.026f,-.006f,-.049f);
                    V initial=support?new V(.012f,.084f,.055f):new V(.027f,.088f,.025f);
                    float apex=support?4.9f:4.4f;
                    V mid=support?new V(.459f,1.337f,.128f):new V(.021f,1.215f,-.457f);
                    V arc=support?new V(.008f,-.049f,-.04f):new V(-.12f,-.085f,-.012f);
                    V end=support?new V(.394f,1.106f,.024f):new V(-.342f,.990f,-.288f);
                    V drift=support?new V(-.004f,-.024f,-.027f):new V(.002f,-.018f,-.012f);
                    float sweep=support?9.25f:9.1f;
                    if(after<apex)contact=Path(after,apex,contact,initial,first,slope);
                    else if(after<sweep)contact=Path(after-apex,sweep-apex,first,slope,mid,arc);
                    else contact=Path(after-sweep,14.3f-sweep,mid,arc,end,drift)+drift*Max(0,after-14.3f);
                    facing=Q.Slerp(facing,wrist.rotation,support?Ease(82.1f,86,f):Ease(77,81.9f,f));
                    pole=V.Slerp(pole,new V(sign*.21f,-1f,.29f),Ease(77,82,f));
                }
                Reach(i,contact,facing,pole,1-recover);
                if(release>=1)continue;
                for(int j=0;j<5;j++){
                    for(int k=0;k<3;k++){
                        var pivot=fingers[i,j,k];
                        var end=k<2?fingers[i,j,k+1].position:pivot.position+(pivot.position-fingers[i,j,1].position)*.81f;
                        V b=inv*(end-center)/scale;
                        V radial=new V(b.x,0,b.z);
                        V reach=end-pivot.position;
                        V correction;
                        if(support&&j!=4){
                            float gap=(k==2?.0102f:.0145f)+.002f*(3-j)-.001f*tighten;
                            float desired=Underside(radial.magnitude)-gap;
                            correction=V.up*Clamp(desired-b.y,-.045f,.039f);
                        }else{
                            float gap=Radius(b.y)+(j==4?.022f:j==3?.021f:j==2?.018f:j==1?.0165f:k==2?.010f:.014f);
                            if(!support&&j<4)gap+=.0024f*drive;
                            float adjust=Clamp(gap-radial.magnitude,j==4?0:-.019f,.047f);
                            correction=radial.normalized*adjust;
                        }
                        var q=Q.FromToRotation(reach,reach+turn*correction*scale);
                        float angle=support?29:j==4?32:j==3?27:j==2?23:17;
                        float relax=Ease(75.85f+i*.19f+.15f*j,79.05f+i*.26f+.08f*j,f);
                        pivot.rotation=Q.Slerp(Q.identity,Q.RotateTowards(Q.identity,q,angle),1-relax)*pivot.rotation;
                    }
                }
            }
        }
        // Cache the seven right-arm tracks once, including the forearm twist drivers.
        readonly int[] armTracks=new int[7];
        int armTrackCount;
        void CacheArmTracks(){
            for(int i=0;i<bones.Length;i++){
                switch(bones[i].t.name){
                    case "腕.R": case "ひじ.R": case "手首.R": case "手捩.R":
                    case "手捩1.R": case "手捩2.R": case "手捩3.R":armTracks[armTrackCount++]=i;break;
                }
            }
        }
        // Blend the right arm between two stable keys before solving the lift.
        void SetArmKeys(float t){
            if(armTrackCount==0)CacheArmTracks();
            for(int j=0;j<armTrackCount;j++){
                int i=armTracks[j];
                var b=bones[i];
                var q=Q.Slerp(keys[488*bones.Length+i].q,keys[508*bones.Length+i].q,t);
                b.t.localRotation=Q.Inverse(b.parent)*q*b.parent*b.q;
            }
        }
        V RightPole=>limbs[1,1].position-limbs[1,0].position;
        void Lift(float f){
            var wrist=limbs[1,2];
            float t=Ease(245,255,f),arc=Sin(PI*t);
            SetArmKeys(0);
            V start=wrist.position;
            Q turn=wrist.rotation;
            SetArmKeys(1);
            V target=Path(f-245,10,start,V.zero,wrist.position,new V(.036f,.024f,.033f))
                +new V(-.025f,.022f,-.059f)*arc;
            // Keep the elbow behind the wrist when a nearly straight arm starts to fold.
            V pole=V.Slerp(new V(-.15f,-.2f,.17f),RightPole,t);
            turn=Q.Slerp(turn,wrist.rotation,t);
            SetArmKeys(t);
            Reach(1,target,turn,pole);
        }
        internal V MouthPoint=>Point("頭")+rig["頭"].rotation*Q.Inverse(headBind)*new V(0,.009f,-.076f);
        internal V GrainOnTip=>Tip+(Tip-limbs[1,2].position).normalized*.0075f;
        // Apply after the additive expression keys so the lips actually meet.
        internal void Swallow(float f){
            float open=1-Ease(265.6f,267.25f,f)*(1-Ease(268,270.8f,f));
            skin.SetBlendShapeWeight(mouth,skin.GetBlendShapeWeight(mouth)*open);
            skin.SetBlendShapeWeight(grin,skin.GetBlendShapeWeight(grin)*open);
            skin.SetBlendShapeWeight(pout,skin.GetBlendShapeWeight(pout)*open);
        }
        void SoftenWrist(float weight){
            var wrist=limbs[1,2];
            V index=Tip-wrist.position;
            V forearm=wrist.position-limbs[1,1].position;
            float excess=Max(0,V.Angle(index,forearm)-53f);
            float correction=excess-11*(1-Exp(-excess/11));
            wrist.rotation=Q.RotateTowards(Q.identity,Q.FromToRotation(index,forearm),weight*Max(0,correction))*wrist.rotation;
        }
        void AnimateHands(float f){
            if(f<94.5f)Carry(f);
            if(f<245||f>=289)return;
            if(f<255)Lift(f);
            var wrist=limbs[1,2];
            V across=(fingers[1,0,0].position-fingers[1,3,0].position).normalized;
            V normal=V.Cross(across,(fingers[1,1,0].position-wrist.position).normalized);
            for(int j=0;j<4;j++){
                float time=f-.19f*j;
                float close=1-Ease(247,255,time)-.78f*Pulse(time,257,3.65f)+.4f*Pulse(time,261,1.95f)-.44f*Pulse(time,266,2.85f)
                    +.83f*Pulse(time,277.5f,3)-.24f*Pulse(time,281,2)+.60f*Pulse(time,283.75f,2.1f);
                float spread=(.48f*Pulse(time,255,3)+Pulse(time,281.7f,2.4f))*(j-1.5f)*2;
                spread+=Ease(281,284.5f,time)*(j==0?-2.2f:(j-1)*3.4f);
                for(int k=0;k<3;k++){
                    var digit=fingers[1,j,k];
                    float pressure=close+.25f*Pulse(time-.19f*k,261.2f,1.35f);
                    var bend=Q.AngleAxis(-(1+2.95f*j)*pressure*(k==1?1.35f:k==2?.68f:1),across);
                    if(k==0)bend=Q.AngleAxis(spread,normal)*bend;
                    digit.rotation=bend*digit.rotation;
                }
            }
            var thumb=fingers[1,4,0];
            thumb.rotation=Q.AngleAxis(8*Pulse(f,252,4)-7*Pulse(f,261,3)+11*Pulse(f,282,2.2f),across)*thumb.rotation;
            if(f>=255&&f<272){
                float pull=Ease(261.6f,265,f);
                var target=V.Lerp(Read(f).cheek+actor.position,MouthPoint+V.back*.004f,pull)
                    +V.back*.015f*Sin(PI*pull);
                float touch=Ease(257.65f,260.5f,f)*(1-Ease(265.6f,269.5f,f));
                Reach(1,wrist.position+touch*(target-GrainOnTip),wrist.rotation,RightPole);
                float look=Ease(255,258.5f,f)*(1-Ease(263,267,f));
                var gaze=Q.Euler(-4*look,5*look,0);
                foreach(var side in Signs){
                    var eye=rig[side>0?"目.L":"目.R"];
                    eye.rotation=gaze*eye.rotation;
                }
                skin.SetBlendShapeWeight(mouth,Clamp(skin.GetBlendShapeWeight(mouth)+12*Pulse(f,265,1.6f),0,100));
            }
            if(f>=275){
                float swing=Pulse(f,281.35f,1.9f);
                float settle=Pulse(f,284,2.7f);
                float roll=Ease(280.6f,284.2f,f);
                var orient=Q.AngleAxis(-11*roll,wrist.position-limbs[1,1].position)
                    *Q.Euler(-3*settle,0,5*swing-2*settle)*wrist.rotation;
                Reach(1,wrist.position+V.left*.07f*swing,orient,RightPole);
            }
            if(f<259||f>267&&f<277)SoftenWrist(1-Ease(275,277,f));
        }
    }

    public sealed partial class RiceFinisher
    {
        void Taste(float a){
            if(a>265.6f&&a<270.8f)rig.Swallow(a);
            Enable(cheek,a<266.65f);
            if(a>=266.65f)return;
            V chip=rig.Read(a).cheek+fish.localPosition;
            var carried=V.Lerp(chip,rig.GrainOnTip,S(260.5f,261,a));
            cheek.position=V.Lerp(carried,rig.MouthPoint+V.forward*.012f,S(265,266.6f,a));
            cheek.rotation=Q.Euler(35,-29,17+31*S(260,266,a));
            cheek.localScale=V.one*1.12f*(1-S(266,266.65f,a));
        }
        void FaceCamera(float f,ref V7Performance.Shot lens){
            if(f>=275){
                lens.mm*=.88f+.1f*S(280,285,f);
                lens.aim=(lens.aim+V.up*.039f*(1-S(279,283,f))).normalized;
            }
        }
    }
}
