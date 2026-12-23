using UnityEngine;
using static UnityEngine.Mathf;
using static MotionKinematics.Timing;

namespace MotionKinematics
{
    // Distances are in metres on the fight plane (forward, up, depth).
    // The seat, the two shoe heels and the supporting palm each have their
    // own trajectory. Time 1 is a shared, seekable rest between clips.
    public struct GroundPath
    {
        public float weight,reach,clearance,pelvis,spine,chin,twist,turn,roll,settle;
        public float leadX,rearX,leadLift,rearLift,leadPitch,rearPitch;
        public float armWeight,brace,loose,eyes,effort,flinch,lag,tip;
        public Vector3 front,side;
        static readonly Curve hipX=new((0,-.024f),(.109f,-.073f),(.305f,-.197f),(.51f,-.32f),
            (.655f,-.372f),(.824f,-.383f),(1.218f,-.383f),(1.361f,-.331f),(1.511f,-.184f),
            (1.692f,-.038f),(1.798f,.016f),(2,-.024f));
        static readonly Curve height=new((0,.866f),(.085f,.804f),(.225f,.867f),(.382f,.682f),
            (.482f,.371f),(.548f,.15f),(.601f,.184f),(.697f,.15f),(.852f,.144f),
            (1.153f,.144f),(1.323f,.163f),(1.432f,.198f),(1.522f,.386f),(1.672f,.66f),
            (1.829f,.888f),(2,.866f));
        static readonly Curve pelvisArc=new((0,0),(.155f,7),(.37f,28),(.548f,51),(.687f,87),
            (.742f,84),(.88f,88),(1.153f,88),(1.35f,68),(1.45f,48),(1.531f,25),(1.704f,0),(2,0));
        static readonly Curve thorax=new((0,0),(.154f,24),(.3f,19),(.497f,33),(.595f,59),
            (.674f,91),(.748f,83),(.876f,89),(1.063f,89),(1.174f,76),(1.31f,32),
            (1.474f,-24),(1.587f,-39),(1.762f,-6),(1.844f,3),(2,0));
        static readonly Curve head=new((0,0),(.075f,28),(.21f,33),(.378f,1),(.548f,16),
            (.681f,67),(.744f,89),(.823f,77),(.953f,83),(1.034f,83),(1.128f,49),(1.28f,11),
            (1.435f,-24),(1.553f,-19),(1.704f,2),(1.833f,-6),(2,0));
        static readonly Curve frontHeel=new((0,.17f),(.133f,.17f),(.273f,.298f),(.456f,.317f),
            (.666f,.394f),(.878f,.409f),(1.224f,.409f),(1.431f,.331f),(1.593f,.175f),(2,.175f));
        static readonly Curve rearHeel=new((0,-.19f),(.26f,-.19f),(.388f,-.074f),(.549f,.232f),
            (.682f,.369f),(.883f,.397f),(1.084f,.397f),(1.247f,.259f),(1.383f,.226f),
            (1.466f,.178f),(1.553f,.022f),(1.679f,-.19f),(2,-.19f));
        static readonly Curve leadFoot=new((0,0),(.192f,-13),(.418f,-27),(.574f,-64),(.719f,-51),
            (.895f,-65),(1.244f,-65),(1.467f,-7),(1.57f,0),(2,0));
        static readonly Curve rearFoot=new((0,0),(.262f,11),(.387f,35),(.548f,-33),(.68f,-73),
            (.885f,-59),(1.091f,-59),(1.337f,-10),(1.547f,11),(1.703f,0),(2,0));

        // The outside arm absorbs the fall, rests alongside the hip and then
        // posts behind the body. It stops translating while taking the load.
        static readonly Curve palmX=new((0,.13f),(.181f,-.14f),(.345f,-.427f),(.513f,-.645f),
            (.631f,-.677f),(.774f,-.51f),(.949f,-.433f),(1.081f,-.433f),
            (1.212f,-.537f),(1.408f,-.537f),(1.53f,-.29f),(1.729f,.138f),(2,.17f));
        static readonly Curve palmY=new((0,1.34f),(.157f,1.17f),(.286f,1.03f),(.423f,.64f),
            (.584f,.074f),(.653f,.117f),(.759f,.07f),(.902f,.075f),(1.071f,.075f),
            (1.158f,.12f),(1.211f,.049f),(1.366f,.049f),(1.412f,.086f),(1.534f,.319f),(1.695f,.863f),
            (1.82f,1.24f),(2,1.34f));
        static readonly Curve farX=new((0,.31f),(.161f,.251f),(.313f,.016f),(.548f,-.318f),
            (.719f,-.467f),(.933f,-.34f),(1.069f,-.34f),(1.237f,-.391f),(1.406f,-.085f),
            (1.527f,.314f),(1.681f,.436f),(1.871f,.267f),(2,.32f));
        static readonly Curve farY=new((0,1.29f),(.26f,1.47f),(.39f,1.07f),(.57f,.656f),
            (.69f,.378f),(.837f,.137f),(.94f,.102f),(1.066f,.102f),(1.194f,.367f),
            (1.339f,.847f),(1.502f,1.03f),(1.691f,1.204f),(1.84f,1.346f),(2,1.28f));

        // Interpolate a target only between active contacts. A zero-weight
        // pose has no world-space anchor, so it must never pull a planted
        // hand or foot towards the coordinate origin during a crossfade.
        public static GroundPath Blend(GroundPath a,GroundPath b,float t)
        {
            float w=Lerp(a.weight,b.weight,t);
            float arm=Lerp(a.armWeight,b.armWeight,t);
            if(w<=0 && arm<=0)return default;
            float legMix=w>0?Clamp01(t*b.weight/w):0;
            float handMix=arm>0?Clamp01(t*b.armWeight/arm):0;
            return new GroundPath{
                weight=w,armWeight=arm,
                reach=Lerp(a.reach,b.reach,legMix),clearance=Lerp(a.clearance,b.clearance,legMix),
                leadX=Lerp(a.leadX,b.leadX,legMix),rearX=Lerp(a.rearX,b.rearX,legMix),
                leadLift=Lerp(a.leadLift,b.leadLift,legMix),rearLift=Lerp(a.rearLift,b.rearLift,legMix),
                leadPitch=Lerp(a.leadPitch,b.leadPitch,legMix),rearPitch=Lerp(a.rearPitch,b.rearPitch,legMix),
                front=Vector3.Lerp(a.front,b.front,handMix),side=Vector3.Lerp(a.side,b.side,handMix),
                brace=Lerp(a.brace,b.brace,handMix),flinch=Lerp(a.flinch,b.flinch,handMix),
                effort=Lerp(a.effort,b.effort,t),settle=Lerp(a.settle,b.settle,t),lag=Lerp(a.lag,b.lag,t)
            };
        }

        public static GroundPath At(float phase,bool rising,bool fish)
        {
            float t=rising?1+phase:phase;
            // The shorter fighter tumbles sooner, pauses to gather her legs,
            // then pushes out of the squat. Cloude leads with her shoulder.
            if(fish)t+=.039f*Pulse(t,.066f,.45f,.97f)-.042f*Pulse(t,1.02f,1.27f,1.547f)
                       +.028f*Pulse(t,1.507f,1.708f,2);
            float lie=Hold(t,.485f,.835f,1.117f,1.541f);
            float air=Pulse(t,.072f,.283f,.568f);
            float rise=Pulse(t,1.125f,1.44f,1.71f);
            float carry=Hold(t,.15f,.44f,1.48f,1.872f);
            float load=Hold(t,1.12f,1.213f,1.369f,1.466f);
            float fold=Pulse(t,1.25f,1.466f,1.637f);
            float back=pelvisArc.At(t)+(fish?4:17)*fold+(fish?8:22)*Pulse(t,.355f,.504f,.609f);
            var f=new GroundPath{
                weight=Hold(t,0,.17f,1.762f,2),pelvis=back,
                reach=hipX.At(t)+(fish?-.022f*lie:-.023f*rise)-.041f*fold,
                clearance=height.At(t)+(fish?-.042f:.028f)*(1-carry)+(fish?.013f:.004f)*lie+(fish?.019f:.068f)*fold,
                spine=thorax.At(t)+(fish?5*air-5*rise:11*fold),chin=head.At(t)+(fish?0:9*fold),
                twist=(fish?24:16)*lie+21*air+(fish?30:38)*rise,
                turn=(fish?37:50)*lie+23*air+(fish?22:15)*rise,
                roll=-(fish?10:14)*lie-14*rise+11*air,
                leadX=frontHeel.At(t)+(fish?-.022f:.014f)*lie,
                rearX=rearHeel.At(t)+(fish?-.009f:.029f)*lie,
                leadLift=.086f*air+.106f*Pulse(t,.442f,.563f,.751f),
                rearLift=.139f*Pulse(t,.345f,.594f,.774f)+.012f*Pulse(t,1.185f,1.378f,1.509f),
                leadPitch=leadFoot.At(t),rearPitch=rearFoot.At(t),
                armWeight=Hold(t,.01f,.242f,1.575f,1.94f),
                side=new Vector3(palmX.At(t),palmY.At(t),Lerp(-.303f-.102f*air-.077f*lie+.026f*rise-.058f*Pulse(t,.41f,.536f,.677f),-.238f,load)-.204f*Pulse(t,1.361f,1.546f,1.765f)),
                front=new Vector3(farX.At(t)+(fish?.085f*rise:0),farY.At(t)-(fish?.12f*rise:0),
                    .226f+(fish?.203f:.131f)*lie+.113f*air+(fish?.177f:.291f)*rise+.099f*Pulse(t,.373f,.527f,.709f)),
                brace=load,loose=Hold(t,.081f,.422f,1.522f,1.829f),
                eyes=Hold(t,.038f,.141f,.281f,.48f)+Hold(t,.502f,.62f,1.021f,1.19f),
                effort=rise,settle=lie,flinch=air,tip=t,
                lag=Pulse(t,.302f,.585f,.762f)-Pulse(t,.65f,.805f,1)-Pulse(t,1.199f,1.485f,1.76f)
            };
            return f;
        }
    }
}
