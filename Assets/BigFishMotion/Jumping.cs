using UnityEngine;
using static UnityEngine.Mathf;
using static MotionKinematics.Timing;
using static BigFish.Motion.MotionId;
using MotionKinematics;
using Pose=BigFish.Motion.FishPose;

namespace BigFish.Motion
{
    public static partial class Choreography
    {
        // The ankles leave one after the other. The lead sole meets the
        // ground first and the pelvis keeps moving through the landing.
        public static float FlightHeight(MotionId id,float t)=>id switch {
            Hop=>Flight(t,.173f,.793f,.668f),
            Breach=>Flight(t,.203f,.78f,.815f),
            AirPaw=>Flight(t,.176f,.791f,.744f),
            AirKick=>Flight(t,.176f,.791f,.744f),
            _=>0
        };

        static void Jump(ref Pose p,MotionId id,float t)
        {
            bool rise=id==Breach,feet=id==AirKick,hand=id==AirPaw;
            float load=Pulse(t,0,.087f,rise?.203f:.17f);
            float thrust=Pulse(t,.092f,rise?.207f:.176f,.372f);
            float swing=Pulse(t,.134f,.314f,.63f);
            float air=Hold(t,.17f,.379f,.535f,.781f);
            float trail=Hold(t,.141f,.33f,.616f,.887f);
            float extend=Pulse(t,.52f,.731f,.854f);
            float compress=Pulse(t,rise?.78f:.793f,.866f,1);
            float settle=Pulse(t,.802f,.915f,1);
            float hit=Info(id).accent/Info(id).duration;
            float strike=Throw(t,hit*.55f,hit)*(1-S(t,hit+.049f,.69f));
            p.forward+=.044f*swing-.048f*load-.039f*compress;
            p.dip+=.157f*load-.043f*thrust+.152f*compress-.009f*settle;
            p.lean+=14*load-10*thrust+12*compress+6*settle;
            p.pelvis-=9*air; p.open+=11*load-22*swing+7*compress;
            p.tilt+=6*load-6*swing-7*compress;
            p.nod+=6*load-8*swing+8*extend+6*settle; p.look-=9*swing;
            p.lead=p.lead.To(new FootGoal(.239f,.27f,.115f,28,0,.22f),air);
            p.back=p.back.To(new FootGoal(-.299f,.137f,.127f,46,18,.27f),trail);
            p.lead.pitch+=23*thrust+13*extend;
            p.back.pitch+=24*thrust;
            p.back.up+=.053f*Pulse(t,.698f,.789f,.875f);
            p.back.reach-=.059f*extend;
            p.near=p.near.To(new HandGoal(.149f,.005f,-.291f,-27,1,.54f),load);
            p.far=p.far.To(new HandGoal(.222f,.052f,.217f,-21,1,.51f),load);
            p.near=p.near.To(new HandGoal(.314f,.28f,-.226f,48,1,.56f,1,.036f,.048f),swing);
            p.far=p.far.To(new HandGoal(.417f,.222f,.136f,32,1,.58f,1.1f,.021f),air);
            p.near.up-=.111f*extend+.051f*settle; p.far.up+=.051f*extend-.081f*compress;
            p.brow+=.39f*load+.3f*extend;
            p.mouth=.17f*thrust+.18f*compress;
            if(rise){
                // The tail snaps down into takeoff. Arc the fist from the
                // waist, then lead the descent with the unweighted arm.
                float draw=Pulse(t,0,.166f,hit);
                float finish=Hold(t,.362f,.453f,.519f,.777f);
                p.near=p.near.To(new HandGoal(.127f,-.074f,-.333f,12,1,.26f),draw);
                p.near=p.near.To(new HandGoal(.29f,.628f,-.128f,76,1,.39f,1.35f,.049f,.103f),strike);
                p.near.reach+=.154f*Pulse(t,.148f,.29f,.383f);
                p.near.up+=.064f*finish;
                p.far=p.far.To(new HandGoal(-.127f,-.097f,.32f,-35,1,.72f),swing);
                p.pelvis-=4*swing; p.open-=29*swing;
                p.lean+=11*draw-16*swing+8*finish; p.nod-=23*strike;
                p.tail+=31*draw-37*swing+16*finish; p.crest+=23*finish;
                p.sweep-=27*swing;
                p.mouth+=.45f*strike;
            }else if(feet){
                p.lead=p.lead.To(new FootGoal(.844f,.791f,.121f,-73,4,.1f),strike);
                p.back=p.back.To(new FootGoal(.79f,.668f,.112f,-69,6,.17f),strike);
                // Let the heels travel outward in the chamber before the
                // toes come up, then fold the knees on the return arc.
                float arc=4*strike*(1-strike);
                p.lead.reach+=.068f*arc; p.back.reach+=.049f*arc;
                p.lead.up-=.064f*arc; p.back.up-=.041f*arc;
                p.lean-=34*strike; p.nod+=6*strike; p.pelvis-=8*strike;
                p.near=p.near.To(new HandGoal(-.164f,.019f,-.315f,-27,1,.61f),strike);
                p.far=p.far.To(new HandGoal(.206f,.203f,.144f,45,1,.4f),strike);
                p.tail-=26*strike; p.sweep+=33*strike;
            }else if(hand){
                p.open+=31*strike;
                p.far=p.far.To(new HandGoal(.61f,-.13f,.053f,-27,1,.51f,.4f,.088f),strike);
                p.near=p.near.To(new HandGoal(.183f,.175f,-.164f,56,1,.38f,1.16f),strike);
                p.lean+=23*strike; p.nod+=24*strike; p.tail+=23*strike;
            }else{
                p.cant+=9*air; p.tail-=18*air; p.sweep+=16*trail;
                p.near.up+=.137f*swing; p.far.side+=.14f*air;
            }
            p.flare+=5*extend+4*compress;
            Follow(ref p,.54f*load+.56f*swing-.71f*extend+.31f*settle,
                -.44f*air+.47f*compress,.68f*swing-.47f*extend+.2f*settle);
        }

        static void Kick(ref Pose p,MotionId id,float t)
        {
            if(id==TailSweep){
                float coil=Pulse(t,0,.149f,.335f);
                float swing=Hold(t,.155f,.357f,.516f,.799f);
                float tail=Throw(t,.235f,25f/54)*(1-S(t,.505f,.748f));
                float recover=Pulse(t,.56f,.741f,1);
                p.heading=-360*S(t,.121f,.761f);
                p.look+=34*coil-48*swing+26*recover;
                p.open+=17*coil-28*swing+21*recover;
                p.lean+=13*coil+26*swing+11*recover;
                p.dip+=.124f*coil+.091f*swing+.078f*recover;
                p.nod+=9*swing; p.tilt-=13*swing;
                p.lead=p.lead.To(new FootGoal(.115f,.122f,.149f,29,16),swing);
                p.back=p.back.To(new FootGoal(-.024f,0,.054f,25,12),swing);
                p.near=p.near.To(new HandGoal(.218f,.049f,-.303f,15,1,.68f),swing);
                p.far=p.far.To(new HandGoal(.302f,.122f,.242f,25,1,.48f),swing);
                p.straight=tail; p.tail+=29*coil+26*recover;
                p.sweep+=38*coil-32*recover;
                p.flare+=12*swing; p.pout+=.39f*swing;
                Follow(ref p,.59f*coil-.43f*recover,1.5f*swing-.69f*recover,1.36f*swing-.83f*recover);
                return;
            }
            bool high=id==FinKick;
            float beat=Info(id).accent/Info(id).duration;
            float weight=Hold(t,0,beat*.72f,.541f,.923f);
            float tuck=Hold(t,.072f,beat*.63f,.554f,.81f);
            float kick=Throw(t,beat*.527f,beat)*(1-S(t,beat+.043f,.676f));
            float back=Pulse(t,.482f,.699f,1);
            p.forward-=(high?.09f:.068f)*weight;
            p.shift-=.091f*weight;
            p.dip+=(high?.045f:.103f)*weight+.051f*back;
            p.pelvis-=17*weight; p.open+=21*tuck-8*back;
            p.lean-=(high?28:14)*kick; p.nod+=(high?7:14)*weight;
            p.tilt+=7*weight; p.look-=7*tuck;
            p.lead=p.lead.To(new FootGoal(.253f,high?.237f:.128f,.11f,22,5),tuck);
            p.lead=p.lead.To(new FootGoal(high?.821f:.633f,high?.699f:.208f,.114f,high?-76:-31,0,.16f),kick);
            p.back.turn+=22*weight;
            p.far=p.far.To(new HandGoal(.097f,.017f,.303f,-24,1,.69f),weight);
            p.near=p.near.To(new HandGoal(.29f,.209f,-.149f,56,1,.4f,1.44f),tuck);
            p.tail-=21*weight; p.sweep+=33*tuck;
            p.mouth+=.31f*kick;
            Follow(ref p,.61f*tuck-.81f*kick+.34f*back,-.55f*tuck,.61f*back);
        }
    }
}
