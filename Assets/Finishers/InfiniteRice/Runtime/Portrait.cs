using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace InfiniteRice
{
    public sealed partial class RiceFinisher
    {
        // Timeline time is linear. Map only the two performance intervals to the
        // original rig keys. Sky and arena use integer offsets at the original rate.
        // Columns are elapsed 30 Hz ticks in the edit and one-based source frames.
        static readonly float[,] ThrowTime={
            {0,1},{33,23},{46,30},{54,34},{61,44},{72,52},{75,59},
            {78,70},{81,77},{86,87},{90,97},{92,101},{94,107},{96,111},
            {99,116},{101,120},{105,123},{111,125},{120,127},{135,131}
        };
        static readonly float[,] TasteTime={
            {249,245},{265,249},{279,255},{285,260.5f},{287,261},{295,263},
            {302,265},{309,266.5f},{313,267.5f},{321,270},{331,273},{336,275},
            {344,277},{351,279},{357,282},{360,284},{372,289}
        };
        static float SourceFrame(float frame){
            float t=frame-1;
            // Stay below the next set until the actual cut, even where
            // the easing tangent approaches zero between two display ticks.
            if(t<135)return Min(130.999f,V7Performance.Curve(ThrowTime,t));
            if(t<249)return frame-5;
            if(t<372)return Min(288.999f,V7Performance.Curve(TasteTime,t));
            return frame-84;
        }
    }

    internal sealed partial class V7Performance
    {
        readonly Transform[] sleeve=new Transform[3];
        readonly Transform[] panels=new Transform[16], bib=new Transform[8];
        V cheekLocal;
        int laugh;
        readonly int[] winks=new int[4];
        readonly int[,] digitKeys=new int[5,3];
        internal V CheekPoint=>rig["頭"].TransformPoint(cheekLocal);
        void InstallPortraitNames(){
            labels[0]="01 闭眼捧饭";labels[1]="02 睁眼收碗";labels[2]="03 沉腕起势";
            labels[3]="04 扬手抛碗";labels[4]="05 俯身卸力";labels[5]="06 屈膝蓄力";
            labels[6]="07 展臂击碗";labels[7]="08 仰望碗升空";
            labels[16]="17 侧坐摆尾";labels[17]="18 指尖拈米";
            labels[18]="19 闭眼细尝";labels[19]="20 向前一点";
        }
        void BindPortrait(){
            cheekLocal=rig["頭"].InverseTransformPoint(camera[0].cheek+actor.position);
            for(int i=0;i<3;i++)sleeve[i]=rig["手捩"+(i+1)+".R"];
            for(int i=0;i<panels.Length;i++)panels[i]=rig["Skirt_C"+i.ToString("00")+"_R00"];
            for(int i=0;i<bib.Length;i++)bib[i]=rig["apron_C0"+i+"_R00"];
            laugh=skin.sharedMesh.GetBlendShapeIndex("笑い");
            string[] names={"ウィンク","ウィンク右","ウィンク2","ウィンク2右"};
            for(int i=0;i<4;i++)winks[i]=skin.sharedMesh.GetBlendShapeIndex(names[i]);
            for(int j=0;j<5;j++)for(int k=0;k<3;k++){
                string name=Digits[j]+"０１２３"[k+(j==4?0:1)]+".R";
                digitKeys[j,k]=System.Array.FindIndex(bones,b=>b.t.name==name);
            }
        }
        void Expression(float f){
            if(f>=131&&f<245||f>=289)return;
            void Set(int id,float w){skin.SetBlendShapeWeight(id,Clamp(w,0,100));}
            foreach(int i in winks)Set(i,0);
            if(f<131){
                float open=Ease(30.2f,32.9f,f);
                float strain=Ease(87,96,f)*(1-Ease(113,118,f));
                Set(laugh,100*(1-open)+94*Ease(117,121,f)*(1-Ease(125,130,f)));
                Set(blink,53*Pulse(f,55,3.8f)+98*strain);
                Set(brow,14*Pulse(f,34,3)+18*strain);
                Set(mouth,5+10*Pulse(f,36,5)+14*Pulse(f,78,5)+17*Pulse(f,120,4));
                Set(grin,42-22*strain+13*Pulse(f,29,7));
                Set(pout,0);
            }else{
                float savor=Ease(263.7f,265.4f,f)*(1-Ease(274.4f,276,f));
                float bite=Ease(262.3f,265.6f,f)*(1-Ease(266.1f,267.2f,f));
                Set(blink,92*Pulse(f,248,1.1f));
                Set(laugh,100*savor);
                Set(mouth,48*bite);
                Set(grin,24+19*savor-37*bite+8*Ease(280,284,f));
                Set(pout,9*Pulse(f,267.5f,1.15f));
                Set(brow,9*Pulse(f,265,3)+11*Pulse(f,281,3));
            }
        }

        void StageBody(float f){
            if(f>=131&&f<245||f>=289)return;
            var head=rig["頭"];
            if(f<131){
                // Keep eye contact during the front-facing gather, then follow
                // the toss. The original lower body and the loaded fluke stay free.
                float square=Ease(30,35,f)*(1-Ease(78,96,f));
                head.rotation=Q.Slerp(head.rotation,Q.Euler(-2-4*Pulse(f,56,4),-2-23*Ease(60,77,f),-3*Pulse(f,40,6))*headBind,square);
                // Let the fabric travel ahead of the knee on the compression.
                float cloth=Ease(74,86,f)*(1-Ease(109,119,f));
                if(cloth>0){
                    for(int i=0;i<panels.Length;i++){
                        float angle=i*PI/8;
                        float weight=Ease(-.08f,.83f,Cos(angle));
                        var q=Q.Euler(16*weight*cloth,0,9*weight*Sin(angle)*cloth);
                        panels[i].rotation=q*panels[i].rotation;
                    }
                    foreach(var flap in bib)flap.rotation=Q.Euler(17*cloth,0,0)*flap.rotation;
                }
                if(f<84)return;
                float dip=Pulse(f,103,10), fan=Ease(109,120.7f,f), relax=Ease(124,131,f);
                var chest=rig["上半身2"];
                chest.rotation=Q.Euler(-13*dip+5*fan,-9*fan,3*dip)*chest.rotation;
                head.rotation=Q.Slerp(head.rotation,Q.Euler(20-8*relax,-17,1)*headBind,fan*.74f);
                for(int i=0;i<2;i++){
                    int sign=i==0?1:-1;
                    var arm=limbs[i,0];var hand=limbs[i,2];
                    V dir=new V(sign*(.44f+.06f*fan),.018f+.072f*Pulse(f,122,3.2f)-.191f*relax-.083f*sign,-.116f);
                    var turn=Q.FromToRotation(hand.position-arm.position,dir)*hand.rotation;
                    Reach(i,arm.position+dir,turn,new V(sign*.2f,-1,.46f),fan*.93f);
                }
                return;
            }
            float seated=1-Ease(253,257,f);
            SeatFeet(f);
            for(int i=2;i<7;i++){
                var t=links[i];
                t.rotation=Q.Euler(0,4*Cos(f*.57f-i*.72f)*seated,7*Sin(f*.63f-i*.72f)*seated)*t.rotation;
            }
            float taste=Pulse(f,265.95f,2.35f), nod=Pulse(f,272,2.3f);
            var nodPose=Q.Euler(1.2f+12*taste-6*nod-3*Ease(280,283,f),-2.5f*Pulse(f,260,3),
                1.3f*Sin((f-256)*.29f));
            head.rotation=Q.Slerp(head.rotation,nodPose*headBind,Ease(249,255,f));
        }
        // Blend only the digit tracks. The shoulder and elbow are solved from
        // the hand goal so the index can pivot from upright to lens-facing.
        void FingerPose(int frame,float weight){
            for(int j=0;j<5;j++)for(int k=0;k<3;k++){
                int i=digitKeys[j,k];
                if(i<0)continue;
                var b=bones[i];
                Q key=keys[(frame-1)*2*bones.Length+i].q;
                b.t.localRotation=Q.Slerp(b.t.localRotation,Q.Inverse(b.parent)*key*b.parent*b.q,weight);
            }
        }
        // Track the rigid metacarpals. A curl of the index must never turn the wrist.
        // Source frame, wrist-to-knuckles axis, palm normal. Keep the palm facing
        // the lips through the release, then turn through the thumb side once.
        static readonly float[,] PalmPath={
            {246, -.32f,-.22f,-.92f,   .20f,-.97f, .18f},
            {248, -.17f,-.35f,-.91f,   .60f,-.79f, .15f},
            {249, -.05f,-.18f,-.97f,   .92f,-.41f, .13f},
            {250,  .16f, .29f,-.93f,   .98f,-.04f, .22f},
            {251.7f,.26f,.82f,-.51f,   .80f,-.07f, .57f},
            {253,  .24f, .97f,-.19f,   .81f,-.17f, .56f},
            {255,  .48f, .87f,-.09f,   .55f,-.29f, .77f},
            {260,  .44f, .89f, .06f,   .45f,-.30f, .84f},
            {263,  .46f, .88f, .09f,   .39f,-.34f, .87f},
            {266,  .49f, .86f, .13f,   .36f,-.38f, .87f},
            {268,  .42f, .91f, .13f,   .40f,-.36f, .82f},
            {270,  .22f, .96f,-.04f,   .70f,-.23f, .69f},
            {272,  .11f, .97f,-.20f,   .82f,-.12f, .57f},
            {273.3f,.08f, .98f,-.17f,   .85f,-.10f, .52f},
            {274.84f,.03f,.99f,-.05f,  1.00f,-.04f, .01f},
            {275.72f,.03f,.99f, .04f,   .76f, .01f,-.69f},
            {276.46f,.07f,.99f, .11f,   .25f, .09f,-.95f},
            {277,  .09f, .98f, .14f,  -.03f, .14f,-.99f}
        };
        static readonly float[,] Scoop={
            {246, -.319f,.960f, .115f},
            {248, -.303f,.983f, .001f},
            {249, -.282f,1.031f,-.085f},
            {250, -.253f,1.107f,-.158f},
            {252, -.209f,1.242f,-.214f},
            {255, -.163f,1.321f,-.169f}
        };
        // Independent MCP and PIP bends for the index, then for the free fingers.
        static readonly float[,] BendKeys={
            {246, 28, 49, 45, 88},
            {250, 24, 43, 36, 65},
            {255, 28, 44, 26, 43},
            {260, 25, 40, 24, 41},
            {263, 24, 40, 24, 42},
            {266, 28, 49, 27, 48},
            {267.5f,24,43, 35, 64},
            {269, 23, 42, 56,114},
            {271, 46, 99, 77,155},
            {273.6f,47,106,78,155},
            {275, 28, 66, 78,152},
            {276.7f,8,10, 86,155}
        };
        static V Row(float[,] path,float f,int col=1)=>
            new V(Curve(path,f,col),Curve(path,f,col+1),Curve(path,f,col+2));
        void TasteHand(float f){
            if(f<=246)return;
            float drive=Ease(246,248.4f,f)*(1-Ease(275.5f,277,f));
            var hand=limbs[1,2];
            V axis=(fingers[1,1,0].position-hand.position).normalized;
            V across=fingers[1,0,0].position-fingers[1,3,0].position;
            V palm=V.Cross(axis,across).normalized;
            V radial=V.Cross(palm,axis);
            V aim=Row(PalmPath,f).normalized;
            var desired=Q.LookRotation(aim,V.Cross(Row(PalmPath,f,4),aim));
            var q=desired*Q.Inverse(Q.LookRotation(axis,across));

            // The index releases last. Fold the remaining fingertips behind
            // the rice before relaxing the grip clear of the chin.
            float close=Ease(267.2f,270.8f,f);
            for(int j=0;j<4;j++){
                for(int k=0;k<2;k++){
                    float flex=Curve(BendKeys,f-.065f*j,(j==0?1:3)+k);
                    flex+=Max(0,j-1)*Lerp(1.5f,2,close);
                    var digit=fingers[1,j,k];
                    V bone=fingers[1,j,k+1].position-digit.position;
                    V curl=axis*Cos(flex*Deg2Rad)+palm*Sin(flex*Deg2Rad);
                    float inward=j==0?-.008f:Lerp(.072f*j+.044f*(j-1),.023f+.096f*(j-1),close);
                    if(j==3)inward+=.105f*(1-Ease(273.6f,276.7f,f));
                    var bend=Q.FromToRotation(bone,curl+radial*inward);
                    digit.rotation=Q.Slerp(Q.identity,bend,drive)*digit.rotation;
                }
                // Hold the last joint in a gentle arc through the bite.
                int key=digitKeys[j,2];
                if(key>=0){
                    var distal=fingers[1,j,2];
                    var straight=distal.parent.rotation*bones[key].q;
                    float dip=Lerp(5+j*1.4f,j==0?4:42,close);
                    distal.rotation=Q.Slerp(distal.rotation,Q.AngleAxis(-dip,radial)*straight,drive);
                }
            }
            float hookTip=Ease(268.1f,271.9f,f)*(1-Ease(273.8f,276,f));
            var tipJoint=fingers[1,0,2];
            tipJoint.rotation=Q.AngleAxis(-22*hookTip,radial)*tipJoint.rotation;
            var thumb=fingers[1,4,0];
            float openThumb=Ease(273.6f,276.6f,f);
            V tuck=V.Lerp(fingers[1,0,1].position+palm*.015f,
                fingers[1,1,0].position+radial*Lerp(.027f,.036f,openThumb)
                +palm*Lerp(.035f,.024f,openThumb),close);
            var hook=Q.FromToRotation(fingers[1,4,2].position-thumb.position,tuck-thumb.position);
            thumb.rotation=Q.Slerp(Q.identity,hook,.91f*drive)*thumb.rotation;

            float pull=Ease(260.9f,264.8f,f);
            V bite=V.Lerp(CheekPoint,MouthPoint+V.back*.004f,pull)+V.back*.012f*Sin(PI*pull);
            bite+=new V(-.023f,-.049f,-.041f)*(1-Ease(253,260.5f,f));
            bite+=new V(-.002f,.0055f,.003f)*Ease(265,266.8f,f);
            // Leave the lip on the camera side before the fingers curl.
            bite+=V.back*(.0055f*Ease(266.35f,267.9f,f));
            V toLip=bite-q*(GrainOnTip-hand.position);
            V goal=V.Lerp(Row(Scoop,f),toLip,Ease(251.8f,255,f));
            float withdraw=Ease(267.68f,271.65f,f);
            V rest=new V(-.106f,1.30f,-.119f)+V.up*(.004f*Pulse(f,272.5f,1.1f));
            V open=new V(-.119f,1.412f,-.143f);
            V away=V.Lerp(rest,open,Ease(273.45f,276.95f,f));
            away.x-=.021f*Sin(PI*Ease(273.5f,277,f));
            goal=V.Lerp(goal,away,withdraw)+V.back*(.017f*Sin(PI*withdraw));
            V pole=V.Lerp(new V(-.6f,-.84f,.73f),new V(-.38f,-1,.04f),Ease(246,254,f));
            Reach(1,goal,q*hand.rotation,pole,drive);
            DressWrist(f);
        }
        void DirectHand(float f){
            if(f<275.5f){
                TasteHand(f);
                return;
            }
            // Keep the index independent of the three folded fingers. Add
            // pressure as the arm extends, then let the grip settle on the hold.
            var hand=limbs[1,2];
            float show=Ease(272.4f,276.9f,f);
            float reach=Ease(276,279.1f,f);
            float point=Ease(278.9f,282.15f,f);
            float ease=Ease(282.1f,289,f);
            float press=Ease(278.4f,282.3f,f)-.20f*Ease(282.3f,286.2f,f);
            FingerPose(286,1);
            V across=fingers[1,0,0].position-fingers[1,3,0].position;
            V axis=(fingers[1,1,0].position-hand.position).normalized;
            V palm=V.Cross(axis,across).normalized;
            V radial=V.Cross(palm,axis);
            var index=fingers[1,0,0];
            index.rotation=Q.AngleAxis(-6*point,radial)*index.rotation;
            for(int j=1;j<4;j++){
                float squeeze=Ease(278.4f+.11f*j,282.3f+.09f*j,f)-.42f*Ease(282.3f,286.2f,f);
                float inward=j==1?.013f:j==2?.135f:.306f;
                for(int k=0;k<2;k++){
                    var pivot=fingers[1,j,k];
                    V bone=fingers[1,j,k+1].position-pivot.position;
                    float flex=(k==0?65+3*j+9*squeeze:148+3*j+11*squeeze)*Deg2Rad;
                    V aim=axis*Cos(flex)+palm*Sin(flex)+radial*inward;
                    pivot.rotation=Q.FromToRotation(bone,aim)*pivot.rotation;
                }
                int key=digitKeys[j,2];
                if(key<0)continue;
                var distal=fingers[1,j,2];
                float dip=47+2*j+5*squeeze;
                distal.rotation=Q.AngleAxis(-dip,radial)*distal.parent.rotation*bones[key].q;
            }
            // Open the thumb alongside the index on the reveal. Oppose it
            // against the curled middle finger only during the forward thrust.
            var thumb=fingers[1,4,0];
            V tuck=fingers[1,1,0].position+radial*Lerp(.036f,.014f,press)
                +palm*Lerp(.024f,.053f,press);
            Q curl=Q.FromToRotation(fingers[1,4,2].position-thumb.position,tuck-thumb.position);
            thumb.rotation=Q.Slerp(Q.identity,curl,.93f)*thumb.rotation;

            V retreat=MouthPoint+new V(-.078f,-.059f,-.043f);
            V up=new V(-.105f+.066f*reach,1.574f+.065f*reach,-.117f-.098f*reach);
            V down=new V(-.008f,1.437f+.004f*ease,-.549f+.030f*ease);
            V tip=V.Lerp(V.Lerp(retreat,up,show),down,point);
            tip.y+=.022f*Sin(PI*point);
            tip.z-=.075f*Sin(PI*point);

            var pinch=Q.LookRotation(new V(.65f,.55f,.37f),new V(.37f,.01f,-.89f));
            var raised=Q.LookRotation(new V(.056f,1,-.035f),V.right);
            var push=Q.LookRotation(new V(-.018f,.21f,-1),new V(1,.11f,0));
            var gesture=Q.Slerp(Q.Slerp(pinch,raised,show),push,point);
            V along=fingers[1,0,2].position-index.position;
            var q=gesture*Q.Inverse(Q.LookRotation(along,across));
            V goal=tip-q*(Tip-hand.position);
            Reach(1,goal,q*hand.rotation,new V(-.34f,-1,.17f));
            if(f<277)TasteHand(f);else DressWrist(f);
        }
        // Split the palm roll over the skinned forearm. Preserve the solved
        // wrist transform so that the index and the grain stay in contact.
        static readonly float[,] SleeveRoll={
            {246,0},{247,-12},{248,-39},{249,-58},{250,-77},{251.6f,-100},
            {255,-122},{260,-125},{265,-123},{268,-116},{271,-98},{273,-89},
            {274,-65},{275,-26},{276,17},{277,50},
            {279,48},{281,32},{282.45f,29},{284.7f,47},{286.5f,51},{289,50}
        };
        void DressWrist(float f){
            float roll=Curve(SleeveRoll,f);
            var hand=limbs[1,2];
            var axis=(hand.position-limbs[1,1].position).normalized;
            var saved=hand.rotation;
            var parent=hand.parent;
            parent.rotation=Q.AngleAxis(roll,hand.position-parent.position)*parent.rotation;
            hand.rotation=saved;
            for(int i=0;i<3;i++){
                var t=sleeve[i];
                t.rotation=Q.AngleAxis(roll*(i+1)*.25f,axis)*t.rotation;
            }
        }

    }
}
