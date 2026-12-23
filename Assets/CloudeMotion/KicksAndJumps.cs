using UnityEngine;
using static UnityEngine.Mathf;
using static Cloude.Motion.MotionId;

namespace Cloude.Motion
{
    public static partial class Choreography
    {
        static readonly Track JumpDip=new((0,0),(.081f,.118f),(.155f,-.038f),(.344f,.019f),
            (.55f,.027f),(.795f,-.033f),(.871f,.124f),(.963f,.002f),(1,0));

        // Only the demonstration adds ballistic translation. Runtime physics can
        // drive the actor and sample the three phases with its own timing.
        public static float FlightHeight(MotionId id,float phase)
        {
            float peak=id switch{Hop=>.53f,Rise=>.379f,AirPalm=>.41f,AirKick=>.484f,_=>0};
            float u=InverseLerp(.155f,.795f,phase);
            return 4*u*(1-u)*peak;
        }

        static void Leap(ref CloudePose p,MotionId id,float u)
        {
            float push=Beat(u,0,.081f,.172f),up=Beat(u,.087f,.212f,.46f);
            float air=Arc(u,.155f,.374f,.546f,.795f),apex=Beat(u,.25f,.489f,.751f);
            float fall=Beat(u,.47f,.732f,.856f),land=Beat(u,.782f,.873f,1);
            bool upper=id==Rise,kick=id==AirKick;
            p.dip+=JumpDip.At(u);
            p.forward+=.05f*air-.046f*push-.036f*land;
            p.shift+=.032f*air-.022f*land;p.bank-=6*air;
            p.lean+=23*push-6*up+7*air+4*fall+19*land;
            p.tilt+=6*air-5*up-3*land;
            p.open+=10*push-15*up+9*apex+4*fall-6*land;
            p.pelvis+=11*air-8*fall;
            p.nod+=9*push-12*up+4*apex+11*fall+9*land;
            p.look-=8*up+3*land;p.cant+=5*air-4*fall;
            p.focus+=.4f*air;p.brow+=.23f*up;p.mouth+=.15f*air+.24f*land;
            p.blink=Max(p.blink,.72f*Beat(u,.802f,.855f,.914f));
            // One leg leads, the opposite ankle trails. Recover the feet before
            // touchdown and absorb the compression over the next four frames.
            float knee=Arc(u,.131f,.364f,.496f,.77f);
            float trail=Arc(u,.167f,.465f,.57f,.795f);
            p.lead=p.lead.To(new(.142f,.207f,.149f,27,-7,.18f),knee);
            p.back=p.back.To(new(-.361f,.239f,.125f,39,23,.36f),trail);
            float toe=Beat(u,.075f,.147f,.257f)+Beat(u,.695f,.791f,.876f);
            p.back.pitch+=22*toe;p.lead.pitch+=14*toe;
            p.back.up+=.075f*Beat(u,.698f,.789f,.855f);
            p.far=p.far.To(Guide(.151f,.074f,.224f,-16,.46f),push);
            p.near=p.near.To(Guide(.149f,.304f,-.145f,63,.72f,-25),up);
            p.far=p.far.To(Guide(.267f,.379f,.207f,58,.128f,-18,.019f,.019f,.6f),up);
            p.near=p.near.To(Guide(.058f,.099f,-.345f,-38,.162f,-13,0,0,.62f),air);
            p.far=p.far.To(Guide(.354f,.231f,.133f,9,.22f,-4,0,0,.53f),air);
            float spread=Beat(u,.501f,.734f,.917f);
            p.far=p.far.To(Guide(.243f,.176f,.369f,-19,.14f,7,0,0,.58f,.53f),spread);
            p.near=p.near.To(Guide(.207f,.098f,-.382f,-31,.2f,-11,0,0,.48f,-.58f),spread);
            p.far.reach-=.073f*land;p.near.up-=.075f*land;
            if(upper){
                float load=Beat(u,0,.101f,.248f),cut=Arc(u,.114f,.286f,.356f,.687f);
                p.forward+=.064f*cut;p.lean-=12*cut;p.open-=45*cut;p.pelvis-=32*cut;
                p.look-=13*cut;p.nod-=15*cut;p.tilt-=9*cut;
                p.near=p.near.To(Guide(.203f,.062f,-.218f,22,.94f,-21),load)
                    .To(Guide(.235f,.584f,-.118f,69,1,35,.049f,.065f),cut);
                p.far=p.far.To(Guide(.09f,.141f,.256f,26,.69f),cut);
                p.spin+=17*cut;p.drag+=17*air;p.mouth+=.21f*cut;
            }else if(kick){
                float snap=Arc(u,.272f,.408f,.491f,.7f);
                p.forward-=.088f*snap;p.lean-=35*snap;p.nod+=7*snap;
                p.pelvis+=12*snap;p.open+=17*snap;p.tilt+=7*snap;
                p.lead=p.lead.To(new(.817f,.685f,.12f,0,-1,.14f),snap);
                p.lead.heelDrive=Arc(u,.165f,.28f,.68f,.776f);
                p.far=p.far.To(Guide(.171f,.307f,.182f,59,.57f,-33),snap);
                p.near=p.near.To(Guide(-.096f,.112f,-.312f,-44,.15f,7,0,0,.7f),snap);
            }else if(id==AirPalm){
                float draw=Beat(u,.084f,.215f,.377f),chop=Arc(u,.221f,.399f,.441f,.683f);
                p.open+=12*draw-54*chop;p.lean+=19*chop;p.pelvis-=34*chop;
                p.near=p.near.To(Guide(.004f,.513f,-.274f,67,.16f,41,.022f,.056f,.38f),draw)
                    .To(Guide(.508f,.089f,-.108f,-19,.094f,58,.035f,-.038f,.22f,.097f),chop);
                p.far=p.far.To(Guide(.185f,.279f,.211f,41,.65f),chop);
                p.nod+=13*chop;p.tilt-=11*chop;p.look-=18*chop;
                p.drag+=11*chop;p.spin+=12*chop;
            }
            p.flare+=5*up+9*air+17*fall+8*land;
            p.hair+=7*push+5*up+14*apex+21*fall+13*land;
            p.spin-=9*apex-7*fall;p.carry+=10*up-13*apex+7*land;
            p.sway-=4*air-3*land;p.ribbons+=7*air+18*fall+12*land;
            p.cloth+=3*up-4*fall+4*land;
        }

        static readonly Track SpinYaw=new((0,0),(.073f,-14),(.17f,34),(.29f,195),
            (.38f,323),(.441f,360),(.615f,377),(.854f,357),(1,360));

        static void Kick(ref CloudePose p,MotionId id,float u)
        {
            var d=Info(id);
            float a=d.accent/d.duration;
            bool sweep=id==Sweep,spin=id==Spin,low=id==LowKick;
            float wind=Beat(u,0,a*.43f,a*.87f);
            float load=Arc(u,.024f,a*.68f,.608f,.974f);
            float chamber=Arc(u,.079f,a*.716f,.622f,.887f);
            float snap=Arc(u,a*.613f,a,a+.056f,.727f);
            float follow=Beat(u,a+.082f,.757f,.977f);
            p.forward-=(low?.072f:.114f)*load+.026f*wind;
            p.dip+=.052f*wind+(sweep?.202f:-.017f)*load+.054f*follow;
            p.shift-=.09f*load;p.bank-=5*chamber;
            p.open+=14*chamber+6*wind-(sweep?32:7)*snap;
            p.pelvis+=14*chamber-(sweep?26:3)*snap;
            p.lean+=7*wind+(sweep?11:low?-9:-23)*snap+7*follow;
            p.tilt-=9*chamber;p.look-=4*chamber;p.cant+=8*snap;
            p.nod+=(sweep?14:5)*snap+6*follow;
            p.back.turn+=23*load;p.focus+=.56f*load;p.mouth+=.23f*snap;
            p.far=p.far.To(Guide(.177f,.292f,.166f,47,.72f,-21),chamber);
            p.near=p.near.To(Guide(.076f,.125f,-.387f,-28,.162f,0,0,0,.61f,-.63f),snap);
            p.lead=p.lead.To(new(.151f,low?.104f:sweep?.072f:.184f,.131f,26,-6,.19f),chamber);
            var end=id switch{
                LowKick=>new FootGoal(.562f,.222f,.124f,-1,-6),
                Sweep=>new FootGoal(.535f,.071f,.182f,-12,-17),
                _=>new FootGoal(.705f,.655f,.132f,0,-8,.15f)
            };
            p.lead=p.lead.To(end,snap);
            // Set the heel before extending, then relax the ankle only once
            // the knee folds back in. The low toe kick and sweep stay separate.
            if(id is SideKick or Spin)
                p.lead.heelDrive=Arc(u,.1f,a*.59f,.7f,.86f);
            if(sweep){
                p.lead.width+=.19f*(Beat(u,.166f,.318f,.49f)-Beat(u,.427f,.595f,.816f));
                float sweepBack=Beat(u,.469f,.627f,.839f);
                p.lead.up*=1-.74f*sweepBack;p.dip-=.036f*sweepBack;
                p.open-=25*follow;p.spin+=11*follow;p.drop+=.6f*load;
            }
            if(spin){
                float sweepTurn=Arc(u,.071f,.291f,.432f,.825f);
                p.heading=SpinYaw.At(u);
                p.open-=33*sweepTurn;p.pelvis-=18*sweepTurn;p.look+=27*wind-22*snap;
                p.back.pitch+=24*sweepTurn;p.back.turn-=31*sweepTurn;
                p.lead.reach-=.246f*wind;p.lead.up+=.033f*sweepTurn;
                p.spin-=19*sweepTurn;p.carry-=23*sweepTurn;p.drag-=18*sweepTurn;
                p.flare+=15*sweepTurn;p.hair+=19*sweepTurn;
                // Rotate about the rear forefoot. Keep the pivot still in
                // stage space while the hips and lead leg circle it.
                float yaw=p.heading*Deg2Rad;
                float x=p.back.reach+.122f,z=-p.back.width;
                float dx=x*(Cos(yaw)-1)-z*Sin(yaw),dz=x*Sin(yaw)+z*(Cos(yaw)-1);
                p.forward+=dx;p.shift+=dz;
                p.lead.reach+=dx;p.back.reach+=dx;
                p.lead.width+=dz;p.back.width-=dz;
            }
            p.flare+=5*load+6*follow;p.hair+=11*snap+7*follow;
            p.sway+=4*chamber;p.carry+=7*wind-11*follow;
            p.spin+=6*wind-9*follow;p.ribbons+=15*follow;
        }
    }
}
