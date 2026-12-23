using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static InfiniteRice.Sculpt;
using static InfiniteRice.V7Performance;

namespace InfiniteRice
{
    public sealed partial class RiceFinisher
    {
        readonly Mesh[] swimmers=new Mesh[2];
        V[] whaleBody,whaleFlex,whaleNormals,whaleShading;
        bool assignedWhales;

        void MakeRice(Material painted,Mesh whale){
            // Each whale deforms separately. The small steam whale keeps the original mesh.
            whaleBody=whale.vertices;whaleNormals=whale.normals;
            whaleFlex=new V[whaleBody.Length];whaleShading=new V[whaleBody.Length];
            assignedWhales=false;
            for(int j=0;j<2;j++){
                var body=swimmers[j]=Own(Instantiate(whale));
                body.MarkDynamic();
                body.bounds=new Bounds(V.zero,V.one*1.9f);
            }
        }

        void SkyShot(float f,ref Shot shot){
            // Keep the vessel the same size until the vortex starts feeding it.
            float old=Max(.01f,shot.size);
            float size=f<209?.77f+.83f*S(183,209,f):old;
            shot.bowl+=(shot.turn*Y)*(.147f*(old-size));
            shot.size=size;
        }

        void SkyLens(float f,ref Shot lens){
            Shot b=rig.Read(f);
            // The source holds the camera on the outgoing half-frame of a cut.
            // Film the last half-step with the outgoing rig still tracking the bowl.
            float outgoing=f<144?143:f<157?156:167;
            if(f>outgoing&&f<outgoing+1)
                lens.eye+=b.bowl-rig.Read(outgoing).bowl;
            SkyShot(f,ref b);
            V centre=b.bowl+b.turn*Y*(b.size*.146f);
            if(f<184){
                // Preserve the perspective of the launch plate in the scale change.
                lens.eye=centre+.77f*(lens.eye-centre);
                if(f>=157&&f<168){
                    float u=S(157,167,f);
                    float distance=(centre-lens.eye).magnitude*1.09f;
                    float angle=Lerp(52,63,u)*Deg2Rad;
                    V horizontal=Q.AngleAxis(-18+23*u,Y)*V.back;
                    lens.eye=centre+(horizontal*Sin(angle)-Y*Cos(angle))*distance;
                    lens.aim=(centre-lens.eye).normalized;
                    lens.up=Q.AngleAxis(8-15*u,lens.aim)*Y;
                }else if(f>=168){
                    // Rise through the cut, then settle onto the new horizon.
                    V aim=centre+Y*(.158f*(1-S(168,174,f)));
                    lens.aim=V.Slerp((aim-lens.eye).normalized,lens.aim,S(172,179,f));
                }
                return;
            }
            if(f<197){
                lens.eye=centre+(lens.eye-centre)*Lerp(.84f,1.06f,S(184,197,f));
                lens.aim=(centre-lens.eye).normalized;
                return;
            }
            // Set projected widths on both sides of the cut. Dolly away from the
            // growing vessel while keeping cloud features at their world scale.
            float span=.362f+.065f*S(197,209,f)+.070f*S(210,227,f)-.021f*S(228,234,f);
            float dist=b.size*.378f*lens.mm/(36*span);
            V toward=(lens.eye-centre).normalized;
            lens.eye=centre+toward*dist;
            float lift=.045f*(1-S(197,209,f))+.022f*(1-S(223,231,f));
            lens.aim=(centre+Y*(b.size*lift)-lens.eye).normalized;
        }

        static float RiceLoad(float v)=>S(334,340,v)-S(345,353,v);
        static float RiceRebound(float v)=>Pulse(v,355.5f,4.1f)-.34f*Pulse(v,362,3)+.09f*Pulse(v,368,3.4f);
        // Evaluate only the two contacts with the changing surface. A free grain
        // cannot inherit a second vertical acceleration while still airborne.
        static float RiceContact(float f,float radius){
            float h=Sqrt(Clamp01(1-radius*radius/(.173f*.173f)));
            float q=radius/.174f;
            float load=S(334,339,f-2.4f*h)*(1-S(345,353,f-2.1f*q));
            float wave=Pulse(f,353.8f+3.6f*q,3.4f)-.29f*Pulse(f,360+3*q,3.5f)+.08f*Pulse(f,366+2*q,3.8f);
            float press=RiceLoad(f);
            float height=1-.162f*press+.123f*RiceRebound(f);
            return .157f-.004f*press+height*h*(.137f+.014f*wave-.012f*load)-.002f;
        }
        void RiceShape(float v,Shot shot){
            float push=.106f*Pulse(v,121.8f,2.6f)+.057f*(S(122,130,v)-S(171,178,v));
            float settle=.068f*Pulse(v,180,2.4f)-.038f*Pulse(v,183.6f,1.7f);
            float press=RiceLoad(v);
            float rebound=RiceRebound(v);
            float a=1+.019f*press-.018f*rebound;
            stack.localPosition=Y*(.157f-.004f*press);
            stack.localScale=new V(a,1-push-settle-.162f*press+.123f*rebound,a);
        }

        void Swim(float f,int j,Shot b){
            int side=j==0?1:-1;
            var w=whales[j];
            float life=Brine.WhaleLife(f,side);
            Enable(w,life>.001f);
            if(life<=.001f)return;
            float phase=f*(j==0?.485f:.431f)+j*2.2f;
            w.position=b.bowl+b.size*Brine.WhaleOffset(f,side);
            w.rotation=Brine.WhaleTurn(f,side);
            w.localScale=V.one*(b.size*life*Brine.WhaleLength(f,side));
            // A travelling dorsoventral wave reaches the flukes after the torso.
            float pulse=Sin(phase-2.7f);
            for(int i=0;i<whaleBody.Length;i++){
                V rest=whaleBody[i];
                float u=Clamp01(.45f-rest.x);
                float flex=u*u;
                float ang=40*flex*Sin(phase-3.9f*u);
                var bend=Q.AngleAxis(ang,Z);
                var q=bend*(rest-X*rest.x)+X*rest.x;
                q.y+=.152f*flex*Sin(phase-3.9f*u-1.3f);
                q.z+=.056f*flex*Cos(phase-2.6f*u);
                q.y+=.056f*pulse*S(.16f,.40f,Abs(rest.z))*(1-S(.54f,.82f,u));
                whaleFlex[i]=q;whaleShading[i]=bend*whaleNormals[i];
            }
            swimmers[j].SetVertices(whaleFlex,0,whaleFlex.Length,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            swimmers[j].SetNormals(whaleShading);
        }

        void Props(float f,Shot b){
            Enable(little,f<33&&f>=4);
            if(little.gameObject.activeSelf){
                float u=InverseLerp(4,33,f);
                little.position=b.bowl+b.size*new V(.045f-.106f*u,.307f+.113f*Sin(PI*u),-.015f);
                little.localScale=V.one*.076f*Sin(u*PI);
                little.localRotation=Q.Euler(0,159,-23+55*u);
            }
            if(!assignedWhales){
                for(int j=0;j<2;j++)whales[j].GetComponent<MeshFilter>().sharedMesh=swimmers[j];
                assignedWhales=true;
            }
            for(int j=0;j<2;j++)Swim(f,j,b);
            bool rain=f>=347&&f<378;
            bool spray=f>=77&&f<242||rain;
            Enable(surf,spray);
            if(!spray)return;
            var cam=Lens.transform;
            float viewHeight=2*Mathf.Tan(Lens.fieldOfView*.5f*Deg2Rad);
            for(int i=0;i<flying.Length;i++){
                V r=seeds[i],p;
                float age,sc=b.size;
                float azimuth=i*2.399963f;
                float rise=0;
                if(f<131){
                    float birth=i<34?79+r.z*31:120+r.z*6;
                    age=Clamp01((f-birth)/20);
                    var e=rig.Read(birth);
                    p=e.bowl+e.size*(e.turn*(Rad(azimuth)*.143f+Y*.201f)+Rad(i*1.62f)*age*.57f)+Y*age*((i<34?.19f:4.68f)-age*2.4f);
                }else if(f<184){
                    float period=10+9*r.x;
                    age=Repeat(r.z+f/period,1);
                    float birth=f-age*period;
                    if(birth>177)age=1;
                    V direction=Rad(azimuth);
                    V anchor=b.turn*(direction*.147f+Y*.209f);
                    p=b.bowl+sc*(anchor+direction*(age*(.21f+.34f*r.y))-Y*(.46f*age+1.3f*age*age));
                }else if(!rain){
                    // Stop spawning before the cut. Finish each existing orbit in the pile.
                    float life=13+8*r.x;
                    age=Repeat(r.z+(f-184)/life,1);
                    float birth=f-age*life;
                    if(birth<184||birth>220)age=1;
                    float rad=.057f+.073f*r.x+(.32f+.21f*r.y)*(1-age);
                    float top=.157f+.136f*Sqrt(Clamp01(1-rad*rad/.030f));
                    p=b.bowl+sc*(Rad(azimuth+age*2.41f)*rad+Y*(top+.14f*Sin(PI*age)+.19f*(1-age)));
                }else{
                    // Grain paths begin and end *inside* the live, deforming cap.
                    float birth=347+14*r.x;
                    float life=Min(14+8*r.z,377.9f-birth);
                    age=Clamp01((f-birth)/life);
                    float start=.032f+.099f*r.z;
                    float rad=start+.021f*age;
                    float height=Lerp(RiceContact(birth,start),RiceContact(birth+life,start+.021f),age);
                    rise=4*age*(1-age);
                    V q=Rad(azimuth+.72f*age)*(rad+.063f*rise*r.x)+Y*(height+rise*(.034f+.083f*r.y));
                    p=b.bowl+b.turn*q*sc;
                }
                float depth=V.Dot(p-cam.position,cam.forward);
                float look=depth*viewHeight;
                // Fade before crossing the lens. Bound the projected length of a flying kernel.
                float limit=look*(rain?.048f:.034f)/.0174f;
                float weight=S(0,.074f,age)*(1-S(.904f,1,age))*S(.045f,.17f,depth/Max(.001f,sc));
                if(f>=131&&f<184)weight*=1-S(180,184,f);
                float size=Min(sc*(.62f+r.y*.58f),limit)*weight;
                var k=flying[i];
                Enable(k,size>.001f);
                if(size<=.001f)continue;
                k.SetLocalPositionAndRotation(p,Q.Euler(f*(5+8*r.x),i*157+f*(r.z-.5f)*13,i*31+f*(3+10*r.y)));
                k.localScale=V.one*size;
            }
        }
    }
}
