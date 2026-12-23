using UnityEngine;
using static UnityEngine.Mathf;
using static BigFish.Motion.MotionId;

namespace BigFish.Motion
{
    public static partial class Choreography
    {
        // The host is free to replace the flight path. Only the preview applies
        // Height. Toe release and the first returning foot share these landmarks.
        public static float FlightHeight(MotionId id,float t)
        {
            float peak=id switch {Hop=>.586f,Breach=>.622f,AirPaw=>.51f,AirKick=>.45f,_=>0f};
            bool kick=id==AirPaw||id==AirKick;
            float u=kick?InverseLerp(.153f,.836f,t):InverseLerp(.172f,.799f,t);
            return 4*u*(1-u)*peak;
        }

        static readonly Track LiftCentre=new((0,0),(.052f,.057f),(.092f,.112f),
            (.125f,.072f),(.165f,-.036f),(.195f,-.051f),(.31f,.007f),(.47f,.039f),
            (.587f,.03f),(.706f,-.008f),(.777f,-.036f),(.804f,-.003f),
            (.869f,.139f),(.91f,.098f),(.968f,-.004f),(1,0));
        static readonly Track Spring=new((0,0),(.092f,16),(.156f,4),(.24f,-9),
            (.42f,-2),(.552f,7),(.645f,4),(.76f,-1),(.876f,20),(.965f,-1),(1,0));
        static readonly Track HeadArc=new((0,0),(.064f,3),(.155f,-14),(.309f,-21),
            (.506f,-5),(.646f,7),(.765f,4),(.873f,11),(.956f,-2),(1,0));
        static readonly Track FinArc=new((0,0),(.11f,19),(.177f,-14),(.25f,-33),
            (.39f,-13),(.626f,7),(.786f,23),(.87f,9),(.928f,-12),(1,0));
        static readonly Track ClothLift=new((0,0),(.128f,3),(.23f,-2.7f),(.476f,4),
            (.73f,12),(.831f,17),(.9f,2),(.968f,-.4f),(1,0));
        static readonly Track LeadLift=new((0,0),(.137f,0),(.171f,.026f),
            (.25f,.117f),(.39f,.237f),(.493f,.248f),(.684f,.124f),
            (.752f,.065f),(.799f,.007f),(.839f,0),(1,0));
        static readonly Track HeelLift=new((0,0),(.09f,0),(.152f,.047f),
            (.24f,.159f),(.352f,.208f),(.516f,.227f),(.602f,.204f),
            (.702f,.159f),(.789f,.081f),(.833f,.018f),(.862f,0),(1,0));

        static FishPose Leap(MotionId id,float t,float clock)
        {
            var p=Read(Breathe,t,clock);
            bool upper=id==Breach;
            float crouch=Beat(t,0,.094f,.174f);
            float extend=Beat(t,.105f,.244f,.519f);
            float flight=Arc(t,.132f,.38f,.529f,.817f);
            float tuck=Beat(t,.215f,.455f,.72f);
            float settle=Beat(t,.793f,.873f,.985f);
            float sweep=Beat(t,.406f,.638f,.877f);
            float pull=Beat(t,.168f,.309f,.60f);
            float hold=Arc(t,.135f,.304f,.354f,.64f);
            float reach=upper?hold:pull;
            float hover=Arc(t,.045f,.20f,.727f,.94f);
            p.dip+=LiftCentre.At(t)+.021f*(upper?crouch:0);
            p.forward+=-.049f*crouch+.024f*extend+.038f*tuck-.037f*settle;
            p.shift+=.015f*extend-.026f*tuck+.014f*sweep;
            p.bank+=3.1f*crouch-5.5f*tuck+3.6f*sweep;
            p.open+=-10*crouch+(upper?-61:-17)*reach+6*tuck-9*settle+8*sweep;
            p.pelvis+=-10*crouch-(upper?22:12)*flight-9*settle+2.6f*sweep;
            p.lean+=Spring.At(t)-(upper?11*hold:0);
            p.tilt+=4*crouch+(upper?-14:8)*reach+6*tuck-7*sweep+3*settle;
            p.nod+=HeadArc.At(t)-(upper?4*hold:0);
            p.cant+=9*reach-4*sweep+3*settle;
            p.look-=11*extend+8*hold-5*sweep+9*settle;
            p.gaze=-3*extend+4*sweep;p.brow=.35f*extend+.12f*sweep;
            p.grin*=1-hover;
            p.pout+=.19f*crouch+.18f*settle;
            p.mouth+=(upper?.51f:.26f)*reach+.17f*tuck;
            p.blink=Max(p.blink*(1-hover),Arc(t,.807f,.845f,.854f,.917f));
            p.tail+=FinArc.At(t);p.crest+=18*crouch-19*extend-7*pull+17*sweep-12*settle;
            p.sweep+=15*tuck-21*sweep;
            p.hair+=-4*extend+9*sweep+16*settle;
            p.carry+=9*tuck-12*sweep;p.drag-=6*extend-10*settle;
            p.flare+=ClothLift.At(t);p.cloth+=3*crouch-3*extend+4*sweep+2*settle;
            p.spin+=10*flight-13*sweep+4*settle;
            p.sway+=4*extend-6*sweep+4*settle;
            p.lead.up=LeadLift.At(t);
            p.back.up=HeelLift.At(t);
            float toe=Beat(t,.126f,.19f,.31f);
            float flick=Beat(t,.11f,.186f,.294f);
            p.lead.pitch=16*toe+27*flight+8*Beat(t,.61f,.751f,.828f);
            p.back.pitch=23*flick+43*Arc(t,.151f,.339f,.517f,.861f);
            p.lead.reach+=.022f*toe+.108f*tuck-.035f*sweep;
            p.lead.width+=.023f*tuck;
            p.back.reach-=.095f*extend+.084f*Beat(t,.254f,.511f,.782f);
            p.back.width+=.017f*flight;
            p.lead.turn-=6*tuck;p.back.turn+=14*tuck;

            var front=p.far;var near=p.near;
            float wind=Beat(t,0,.11f,.225f);
            float floatOut=Beat(t,.315f,.565f,.843f);
            float down=Beat(t,.591f,.753f,.974f);
            float rebound=Beat(t,.798f,.878f,1f);
            near=near.To(new(.076f,.009f,-.226f,-38,.62f,.55f),wind);
            front=front.To(new(.248f,.051f,.146f,-25,.57f),wind);
            if(upper)
            {
                float fist=Arc(t,.081f,.297f,.341f,.591f);
                near=near.To(new(.235f,.607f,-.157f,71,1,.87f,.92f,.041f,.069f),fist);
                near.reach+=.118f*Beat(t,.099f,.195f,.302f);
                near.angle+=14*Beat(t,.15f,.21f,.33f);
                near.curl=Lerp(near.curl,1,Arc(t,.016f,.134f,.38f,.56f));
                near.roll-=26*hold;
                front=front.To(new(.021f,-.032f,.429f,-37,.26f),hold);
            }
            else
            {
                // Let the lead arm clear the cheek first. The other elbow trails
                // takeoff, then opens out to balance the folded rear leg.
                front=front.To(new(.295f,.43f,.26f,49,.25f,1.05f,.91f,.01f,.032f),
                    Beat(t,.087f,.31f,.58f));
                near=near.To(new(-.098f,.255f,-.365f,27,.23f,.85f,.85f,0,.028f),
                    Beat(t,.132f,.37f,.654f));
                near.side-=.09f*extend;
                near.fingers+=new Vector4(-.08f,-.05f,.05f,.13f)*pull;
            }
            float open=upper?Beat(t,.409f,.602f,.848f):floatOut;
            front=front.To(new(.364f,.258f,.282f,8,.113f,.8f,.79f),open);
            front.fingers+=new Vector4(-.07f,-.036f,.045f,.125f)*open;
            near=near.To(new(-.113f,.128f,-.422f,-24,.136f,.85f,.64f),open);
            front=front.To(new(.416f,.096f,.221f,-13,.178f),down);
            near=near.To(new(.055f,.037f,-.366f,-49,.21f),down);
            front=front.To(new(.345f,.101f,.16f,-5,.44f),rebound);
            near=near.To(new(.191f,.018f,-.227f,-22,.45f),rebound);
            near.fan+=.83f*open;front.fan+=.77f*floatOut;
            near.roll-=28*open-13*rebound;front.roll+=31*open-8*rebound;
            near.oppose-=.17f*open;front.oppose-=.12f*floatOut;
            p.near=near;p.far=front;
            return p;
        }
    }
}
