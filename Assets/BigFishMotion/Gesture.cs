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
        static void Defend(ref Pose p,MotionId id,float t)
        {
            bool slip=id==Duck,low=id!=Cover;
            float plant=Hold(t,0,low?.32f:.2f,.54f,.98f);
            float ribs=Hold(t,.025f,low?.365f:.26f,.62f,1);
            float guard=Hold(t,.005f,.21f,.61f,.91f);
            float exit=Pulse(t,.56f,.79f,1);
            p.dip+=(low?.263f:.049f)*plant-.012f*exit;
            p.forward-=(slip?.073f:.041f)*plant-.032f*exit;
            p.shift-=(slip?.077f:.021f)*plant;
            p.pelvis-=7*plant; p.open+=(slip?-23:12)*ribs;
            p.lean+=(slip?25:low?15:6)*ribs; p.tilt+=11*ribs-5*exit;
            p.look-=9*guard; p.cant+=8*ribs; p.nod+=(low?-7:5)*guard;
            p.near=p.near.To(new HandGoal(.187f,slip?.14f:.278f,-.177f,72,1,.21f,1.6f,.045f,.04f),guard);
            p.far=p.far.To(new HandGoal(.304f,slip?.106f:.245f,.076f,57,1,.23f,1.2f,.059f,.031f),ribs);
            p.brow+=.41f*guard; p.pout+=.24f*plant;
            Follow(ref p,.59f*Pulse(t,.09f,.35f,.71f)-.36f*exit,.57f*ribs,-exit*.6f);
        }

        // Local third punch. Keep the lead jab's contact beat, replace its
        // straight path with an outside arc driven by the hips and tail.
        public static void LeadHook(ref Pose p,float t)
        {
            var jab=Info(Paw);
            float beat=jab.accent/jab.duration;
            float load=Pulse(t,0,beat*.46f,beat);
            float arc=Pulse(t,beat*.12f,beat*.69f,beat+.04f);
            float drive=Hold(t,beat*.28f,beat,beat+.05f,.81f);
            p.far=p.far.To(new HandGoal(.358f,.087f,.321f,18,1,1.16f,.7f,.031f),arc);
            p.far=p.far.To(new HandGoal(.593f,.162f,-.022f,9,1,1.19f,.34f,.082f,.039f,-.17f),drive);
            p.near.up+=.032f*drive;
            p.dip+=.054f*load; p.shift+=.025f*load;
            p.pelvis+=11*drive-7*load; p.open+=16*drive-13*load;
            p.lean+=5*drive; p.tilt+=7*drive;
            p.back.pitch+=9*drive; p.sweep-=23*drive; p.tail+=18*load;
        }

        static void Strike(ref Pose p,MotionId id,float t)
        {
            float beat=Info(id).accent/Info(id).duration;
            bool jab=id==Paw,hook=id==Answer,hammer=id==Hammer;
            float gather=Pulse(t,0,beat*(jab?.32f:.45f),beat);
            float step=Pulse(t,0,beat*.84f,.88f);
            float twist=Pulse(t,beat*.13f,beat*.94f,.76f);
            float hit=Throw(t,beat*(hammer?.52f:.23f),beat)*(1-S(t,beat+.045f,.85f));
            float through=Pulse(t,beat*.77f,beat+.13f,1);
            float recoil=Pulse(t,.55f,.8f,1);
            float torque=jab?13:hook?-57:-29;
            p.forward+=(jab?.083f:.105f)*step-.043f*gather-.021f*recoil;
            p.shift+=(hook?-.035f:.023f)*step;
            p.dip+=(hammer?-.026f:.04f)*gather+(.022f+(hammer?.175f:0))*through+.012f*recoil;
            p.pelvis+=torque*(step*.49f-gather*.18f);
            p.open+=torque*(twist-.33f*gather)-6*recoil;
            p.tilt+=(hook?-11:7)*twist-5*through;
            p.lean+=(hammer?26:jab?6:12)*twist-6*gather-4*recoil;
            p.look-=10*twist; p.nod+=5*through-3*step;
            p.back.pitch+=(hook?29:17)*step;
            p.back.turn-=19*step;
            p.brow+=.43f*step; p.mouth+=.35f*through; p.pout+=.34f*gather;
            if(jab){
                // Lead from the shoulder, stop on the knuckles, then let the
                // elbow fall along a shallower arc as it comes back.
                p.far=p.far.To(new HandGoal(.671f,.164f,.018f,2,1,.37f,.1f,.076f,.042f,-.07f),hit);
                p.far.up+=.039f*gather-.037f*through;
                p.near=p.near.To(new HandGoal(.186f,.226f,-.167f,68,1,.35f,1.5f),twist);
            }else if(hook){
                p.near=p.near.To(new HandGoal(.103f,.097f,-.31f,35,1,.83f,1),gather);
                p.near=p.near.To(new HandGoal(.545f,.162f,-.013f,7,1,1.27f,.22f,.074f,.035f,.21f),hit);
                p.near.side-=.086f*Pulse(t,.085f,.207f,beat);
                p.near.side+=.056f*through;
                p.far=p.far.To(new HandGoal(.22f,.201f,.16f,67,1,.3f,1.5f),twist);
            }else if(hammer){
                float overhead=Pulse(t,.006f,.218f,beat+.029f);
                p.near=p.near.To(new HandGoal(.225f,.471f,-.098f,51,1,1.15f,.9f,.043f,.066f),overhead);
                p.far=p.far.To(new HandGoal(.241f,.504f,.109f,58,1,1.1f,.86f,.05f,.06f),overhead);
                p.near=p.near.To(new HandGoal(.547f,-.136f,-.073f,-38,1,.39f,.86f,.064f),hit);
                p.far=p.far.To(new HandGoal(.531f,-.163f,.06f,-42,1,.48f,.97f,.068f),hit);
                p.near.reach+=.172f*Pulse(t,.2f,.315f,beat);
                p.far.reach+=.16f*Pulse(t,.21f,.33f,beat);
                p.blink=Max(p.blink,.88f*Pulse(t,.32f,.411f,.516f));
            }else{
                float release=Hold(t,.04f,.262f,.507f,.808f);
                p.near=p.near.To(new HandGoal(.592f,.097f,-.122f,57,.123f,.38f,2,.082f),hit);
                p.far=p.far.To(new HandGoal(.64f,.159f,.086f,52,.144f,.41f,2,.079f),hit);
                p.near=OpenHand(p.near,release,.117f);
                p.far=OpenHand(p.far,release,.109f);
                p.far.reach-=.127f*gather; p.near.up-=.159f*gather;
            }
            Follow(ref p,.62f*step-.71f*through+.16f*recoil,-torque*.013f*twist,
                torque*.016f*(gather-through+.43f*recoil));
        }
    }
}
