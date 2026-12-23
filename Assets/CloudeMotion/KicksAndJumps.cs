using UnityEngine;
using static UnityEngine.Mathf;
using static MotionKinematics.Timing;
using static Cloude.Motion.MotionId;
using MotionKinematics;
using Pose=Cloude.Motion.CloudePose;

namespace Cloude.Motion
{
    public static partial class Choreography
    {
        // The ankles leave one after the other. The lead sole meets the
        // ground first and the pelvis keeps moving through the landing.
        public static float FlightHeight(MotionId id,float t)=>id switch {
            Hop=>Flight(t,.173f,.793f,.556f),
            Rise=>Flight(t,.203f,.78f,.699f),
            AirPalm=>Flight(t,.176f,.791f,.676f),
            AirKick=>Flight(t,.176f,.791f,.676f),
            _=>0
        };

        static void Jump(ref Pose p,MotionId id,float t)
        {
            bool rise=id==Rise,feet=id==AirKick,hand=id==AirPalm;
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
            p.dip+=.138f*load-.043f*thrust+.152f*compress-.009f*settle;
            p.lean+=14*load-10*thrust+12*compress+6*settle;
            p.pelvis-=9*air; p.open+=11*load-22*swing+7*compress;
            p.tilt+=6*load-6*swing-7*compress;
            p.nod+=6*load-8*swing+8*extend+6*settle; p.look-=9*swing;
            p.lead=p.lead.To(new FootGoal(.266f,.229f,.127f,26,5,.18f),air);
            p.back=p.back.To(new FootGoal(-.31f,.141f,.146f,38,24,.33f),trail);
            p.lead.pitch+=23*thrust+13*extend;
            p.back.pitch+=24*thrust;
            p.back.up+=.053f*Pulse(t,.698f,.789f,.875f);
            p.back.reach-=.04f*extend;
            p.near=p.near.To(new HandGoal(.149f,.005f,-.291f,-27,1,.54f),load);
            p.far=p.far.To(new HandGoal(.222f,.052f,.217f,-21,1,.51f),load);
            p.near=p.near.To(new HandGoal(.314f,.28f,-.226f,48,1,.56f,1,.036f,.048f),swing);
            p.far=p.far.To(new HandGoal(.417f,.222f,.136f,32,1,.58f,1.1f,.021f),air);
            p.near.up-=.111f*extend+.051f*settle; p.far.up+=.051f*extend-.081f*compress;
            p.brow+=.39f*load+.3f*extend;
            p.mouth=.17f*thrust+.18f*compress;
            if(rise){
                float gather=Pulse(t,0,.158f,hit);
                p.far=p.far.To(new HandGoal(.188f,.023f,.248f,18,1,.32f),gather);
                p.far=p.far.To(new HandGoal(.343f,.604f,.072f,74,1,.53f,1.43f,.078f,.093f),strike);
                p.far.reach+=.137f*Pulse(t,.168f,.274f,.406f);
                p.near=p.near.To(new HandGoal(.15f,.149f,-.229f,59,1,.39f,1.47f),swing);
                p.pelvis+=14*swing; p.open+=35*swing-15*extend;
                p.lean+=7*gather-9*swing; p.nod-=19*strike;
                p.cant-=8*strike; p.focus+=.47f*swing;
                p.ribbons+=13*extend;
            }else if(feet){
                p.lead=p.lead.To(Heel(.86f,.806f),strike);
                p.back.reach-=.007f*air;
                p.lean-=31*strike; p.open+=23*strike; p.pelvis+=13*strike;
                p.far=p.far.To(new HandGoal(.182f,.166f,.197f,59,1,.43f,1.3f),strike);
                p.near=p.near.To(new HandGoal(-.15f,.094f,-.351f,-26,1,.77f),strike);
                p.nod+=5*strike; p.focus+=.43f*strike;
            }else if(hand){
                p.open-=28*strike;
                p.near=p.near.To(new HandGoal(.621f,-.043f,-.125f,24,1,.43f,1.6f,.089f),strike);
                p.near=OpenHand(p.near,Hold(t,.173f,.332f,.56f,.774f),.133f);
                p.far=p.far.To(new HandGoal(.159f,.149f,.21f,58,1,.38f,1.32f),strike);
                p.lean+=24*strike; p.nod+=23*strike;
            }else{
                p.cant-=7*air; p.tilt+=8*air;
                p.near.side-=.113f*swing; p.far.up+=.088f*air;
            }
            p.flare+=5*extend+4*compress;
            Follow(ref p,.54f*load+.56f*swing-.71f*extend+.31f*settle,
                -.44f*air+.47f*compress,.68f*swing-.47f*extend+.2f*settle);
        }

        static FootGoal Heel(float reach,float height)=>
            new FootGoal(reach,height,.119f,-72,5,.105f){heelDrive=1};

        static void Kick(ref Pose p,MotionId id,float t)
        {
            bool spin=id==Spin,sweep=id==Sweep,high=id==SideKick||spin;
            float beat=Info(id).accent/Info(id).duration;
            float shift=Hold(t,0,beat*.68f,.556f,.944f);
            float lift=Hold(t,.06f,beat*.641f,.565f,.855f);
            float chamber=Pulse(t,.04f,beat*.609f,beat);
            float snap=Throw(t,beat*(spin?.61f:.54f),beat)*(1-S(t,beat+.047f,.711f));
            float returnLeg=Pulse(t,beat+.03f,.641f,.89f);
            float settle=Pulse(t,.614f,.798f,1);
            p.forward-=(high?.102f:.073f)*shift;
            p.shift-=.096f*shift;
            p.dip+=(sweep?.179f:high?.022f:.081f)*shift+.04f*chamber+.047f*settle;
            p.pelvis+=(sweep?-9:18)*shift;
            p.open+=(high?26:9)*lift-11*settle;
            p.lean-=(high?28:sweep?-9:12)*snap-8*settle;
            p.tilt-=9*shift-5*settle; p.nod+=(high?7:16)*lift;
            p.look-=9*shift;
            p.back.turn+=29*shift;
            p.lead=p.lead.To(new FootGoal(.285f,high?.197f:.117f,.14f,21,9,.26f),lift);
            p.lead=p.lead.To(high?Heel(.868f,.731f):
                new FootGoal(.761f,sweep?.057f:.188f,.102f,-31,6,.124f),snap);
            p.lead.width+=.072f*returnLeg;
            p.lead.reach+=.045f*chamber;
            p.far=p.far.To(new HandGoal(.123f,.08f,.26f,43,1,.54f),shift);
            p.near=p.near.To(new HandGoal(.257f,.22f,-.183f,56,1,.36f,1.37f),lift);
            if(spin){
                float wind=Pulse(t,0,.107f,.267f);
                float rotate=S(t,.087f,beat);
                float follow=Pulse(t,.22f,.401f,.674f);
                p.heading=360*rotate;
                p.look+=31*wind-18*follow;
                p.open+=24*wind-15*follow;
                p.tilt-=9*follow;
                p.back.reach+=.122f*chamber;
                p.back.width-=.067f*chamber;
                p.back.pitch+=23*chamber;
                p.flare+=13*follow;
                p.near=p.near.To(new HandGoal(.168f,.118f,-.345f,34,1,.68f),follow);
                p.near.side-=.083f*chamber;
                p.near.reach+=.074f*wind;
                p.near.up+=.063f*wind;
                Follow(ref p,.37f*wind,-1.58f*follow+.57f*returnLeg,-1.4f*follow+.67f*settle);
            }else if(sweep){
                p.lead.width+=.113f*chamber-.119f*returnLeg;
                p.near=p.near.To(new HandGoal(.238f,.087f,-.339f,24,1,.52f),lift);
                p.near.side-=.076f*chamber;
                p.open+=14*chamber-35*returnLeg;
                p.tilt-=16*lift;
                p.far.up+=.074f*lift; p.far.side+=.105f*lift; p.far.reach+=.058f*lift;
            }
            p.focus+=.4f*lift; p.mouth+=.243f*snap;
            Follow(ref p,.53f*chamber-.57f*snap+.31f*returnLeg,-.43f*lift,.36f*settle);
        }
    }
}
