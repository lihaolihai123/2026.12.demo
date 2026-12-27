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
        static void Defend(ref Pose p,MotionId id,float t)
        {
            bool slip=id==Duck,low=id==LowCover||slip,parry=id==Parry;
            float brace=Hold(t,0,low?.31f:.196f,.46f,.91f);
            float cover=Hold(t,.026f,low?.36f:.24f,.57f,1);
            float shoulder=Hold(t,.01f,.19f,.54f,.9f);
            float pass=Pulse(t,.089f,.361f,.71f);
            float exit=Pulse(t,.52f,.78f,1);
            p.dip+=(low?.235f:.039f)*brace-.009f*exit;
            p.forward+=(slip?.044f:-.047f)*brace+.026f*exit;
            p.shift+=(slip?-.067f:.031f)*brace;
            p.pelvis+=(parry?16:-7)*brace; p.open+=(slip?-19:parry?19:7)*cover;
            p.lean+=(slip?22:low?13:5)*cover; p.tilt-=13*cover-4*exit;
            p.look-=10*shoulder; p.cant-=6*cover; p.nod+=(low?-9:5)*shoulder;
            p.near=p.near.To(new HandGoal(.224f,slip?.173f:.258f,-.154f,67,1,.24f,1.5f,.05f,.041f),shoulder);
            p.far=p.far.To(new HandGoal(.31f,slip?.123f:.273f,.06f,52,1,.31f,1.5f,.065f,.041f),cover);
            if(parry){
                p.far=p.far.To(new HandGoal(.486f,.23f,.075f,62,.17f,.41f,1.8f,.049f),pass);
                p.far.side+=.18f*Pulse(t,.235f,.48f,.75f)-.089f*Pulse(t,.05f,.233f,.41f);
                p.far=OpenHand(p.far,cover,.163f);
            }
            p.focus+=.47f*shoulder;
            Follow(ref p,.42f*pass-.34f*exit,-.52f*cover,.4f*exit);
        }

        // Local third punch. Drop the lead hand under the previous cross,
        // drive it upward and keep the rear hand beside the cheek.
        public static void RisingJab(ref Pose p,float t)
        {
            var jab=Info(Jab);
            float beat=jab.accent/jab.duration;
            float load=Pulse(t,0,beat*.49f,beat);
            float scoop=Pulse(t,beat*.08f,beat*.57f,beat);
            float drive=Hold(t,beat*.45f,beat,beat+.05f,.78f);
            p.far=p.far.To(new HandGoal(.288f,-.091f,.125f,9,1,.34f,.6f,.05f),scoop);
            p.far=p.far.To(new HandGoal(.653f,.236f,.026f,34,1,.21f,.9f,.081f,.054f,-.09f),drive);
            p.near.reach-=.038f*drive; p.near.up+=.018f*drive;
            p.dip+=.077f*load-.019f*drive;
            p.pelvis+=7*drive-11*load; p.open+=9*drive-17*load;
            p.lean+=8*load-6*drive; p.tilt-=9*drive;
            p.nod-=6*drive; p.back.pitch+=7*drive; p.ribbons-=12*drive;
        }

        static void Strike(ref Pose p,MotionId id,float t)
        {
            float beat=Info(id).accent/Info(id).duration;
            bool jab=id==Jab,palm=id==Palm,elbow=id==Elbow;
            bool lead=jab||palm;
            float coil=Pulse(t,0,beat*(jab?.28f:.417f),beat);
            float weight=Pulse(t,0,beat*.86f,.89f);
            float turn=Pulse(t,beat*.085f,beat*.96f,.78f);
            float shot=Throw(t,beat*.216f,beat)*(1-S(t,beat+.05f,.824f));
            float follow=Pulse(t,beat*.76f,beat+.134f,1);
            float stop=Pulse(t,.51f,.789f,1);
            float torque=lead?14:elbow?-74:-62;
            p.forward+=(lead?.097f:.118f)*weight-.039f*coil-.018f*stop;
            p.shift+=(lead?.022f:-.042f)*weight;
            p.dip+=.041f*coil+(elbow?.065f:.028f)*follow+.013f*stop;
            p.pelvis+=torque*(weight*.55f-coil*.24f);
            p.open+=torque*(turn-.27f*coil)-4*stop;
            p.tilt+=(lead?5:-9)*turn-3*follow;
            p.lean+=(elbow?14:8)*turn-4*coil-2*stop;
            p.look-=13*turn; p.nod+=4*follow-2*weight;
            p.back.pitch+=(lead?16:32)*weight;
            p.back.turn-=(lead?14:36)*weight;
            p.focus+=.42f*turn; p.mouth+=.23f*follow;
            if(lead){
                p.far=p.far.To(new HandGoal(.707f,palm?.21f:.184f,.036f,palm?59:4,1,.335f,
                    palm?1.6f:.088f,.076f,.041f,-.11f),shot);
                p.far.up-=.045f*follow;
                p.near=p.near.To(new HandGoal(.21f,.234f,-.183f,67,1,.34f,1.46f,.05f),turn);
                if(palm){
                    p.far=OpenHand(p.far,Hold(t,.037f,.247f,.536f,.86f),.123f);
                    p.far.reach-=.17f*coil;
                    p.far.up-=.083f*coil;
                }
            }else{
                p.near=p.near.To(new HandGoal(.146f,.117f,-.28f,43,1,.48f,1,.02f,.013f),coil);
                HandGoal strike=elbow
                    ?new HandGoal(.252f,.177f,.046f,3,1,1.75f,.4f,.092f,.047f,.65f)
                    :new HandGoal(.685f,.162f,-.034f,7,1,.56f,.093f,.094f,.045f,.177f);
                p.near=p.near.To(strike,shot);
                p.near.side-=.045f*Pulse(t,.073f,.185f,beat);
                p.near.up-=.029f*follow;
                p.far=p.far.To(new HandGoal(.192f,.196f,.198f,67,1,.25f,1.6f,.032f),turn);
            }
            Follow(ref p,.65f*weight-.85f*follow+.24f*stop,-torque*.011f*turn,
                torque*.013f*(coil-follow+.57f*stop));
        }
    }
}
