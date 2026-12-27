using System.Collections.Generic;
using UnityEngine;

namespace Cd.Duel
{
    public sealed partial class SheetRig
    {
        ClothCage cloth;
        MotionSheet.Sway oldSwing, swing;

        // The proxy follows the actual skirt rows and the sparse pivots on each
        // lock. Skinning keeps the fine pleats, lace, embroidery and loose ends.
        sealed class ClothCage
        {
            readonly int count, dress;
            readonly Bone[] pivot;
            readonly Quaternion[] rotation, appliedPose, parentFrame;
            readonly Vector3[] tangent, rest, guide, trial, solo, start, offset, direction;
            readonly float[] radius, mass, length;
            readonly int[] chain, row, parent;
            readonly ParticleContacts contact;
            readonly Seam[] seams;
            readonly int[] ring = new int[64];
            readonly float[] angles, bendCos, guideReach;
            Vector3 at;
            bool ready;

            readonly struct Seam
            {
                internal readonly int a,b;
                internal readonly float min, max;
                internal Seam(int i, int j, float w) { a=i; b=j; min=w*.81f; max=w*1.17f; }
            }

            public ClothCage(SheetRig rig)
            {
                dress = rig.panels.Count;
                count = dress + rig.locks.Count;
                pivot = new Bone[count]; tangent = new Vector3[count];
                appliedPose = new Quaternion[count];
                parentFrame = new Quaternion[count];
                rotation = new Quaternion[count]; rest = new Vector3[count];
                guide = new Vector3[count]; trial = new Vector3[count]; solo = new Vector3[count];
                radius = new float[count]; mass = new float[count]; length = new float[count];
                chain = new int[count]; row = new int[count]; parent = new int[count];
                contact = new ParticleContacts(count);
                angles = new float[dress];
                bendCos = new float[count];
                guideReach = new float[count];
                start=new Vector3[count]; offset=new Vector3[count];
                // All Aim calls finish before Solve, which consumes each origin
                // exactly once. Reuse those slots for the segment vectors Fit needs.
                direction=start;
                var indices = new Dictionary<Transform,int>();
                var roots = new Dictionary<Transform,int>();
                System.Array.Fill(ring,-1);
                for (int i=0; i<count; i++)
                {
                    bool hair = i>=dress;
                    pivot[i] = hair ? rig.locks[i-dress].bone : rig.panels[i].bone;
                    tangent[i] = hair ? rig.locks[i-dress].tangent : rig.panels[i].tangent;
                    // Aim uses the original tangent, before the longer sparse
                    // hair solve replaces it below. Leave a conservative margin
                    // for roundoff in products of unit quaternions.
                    guideReach[i] = tangent[i].magnitude * 1.01f + .001f;
                    Transform joint = pivot[i].t;
                    int prev = -1;
                    var root = joint;
                    for (Transform t=joint.parent;t && t!=rig.head.t && t!=rig.pelvis.t && t!=rig.model;t=t.parent)
                    {
                        if (prev<0 && indices.TryGetValue(t,out int above)) prev=above;
                        root = t;
                    }
                    parent[i]=prev;
                    if (prev>=0)
                    {
                        offset[i]=pivot[i].pos-pivot[prev].pos;
                        // Intermediate joints between sparse cloth controls
                        // stay at bind. Cache the inverse of the parent frame.
                        parentFrame[i]=pivot[i].local*Quaternion.Inverse(pivot[i].rot);
                    }
                    indices.Add(joint,i);
                    row[i] = prev < 0 ? 0 : row[prev]+1;
                    if (!hair)
                    {
                        string key = joint.name;
                        int column = int.Parse(key.Substring(key.IndexOf("_C")+2,2));
                        bool apron = key.StartsWith("apron_");
                        chain[i]=column+(apron?16:0);
                        if (!apron) ring[4*column+row[i]]=i;
                        radius[i] = apron ? .021f : (.036f+.009f*row[i])*(rig.fish?.87f:1);
                        mass[i] = .22f+.26f*row[i];
                    }
                    else
                    {
                        if (!roots.TryGetValue(root,out int id)) roots.Add(root,id=48+roots.Count);
                        chain[i]=id;
                        // Measure a full interval between sparse controls rather
                        // than pretending every hair segment has the same length.
                        var tip = joint;
                        for (int j=0; j<3 && tip.childCount!=0; ++j) tip=tip.GetChild(0);
                        if (tip!=joint)
                            tangent[i]=rig.model.InverseTransformPoint(tip.position)-pivot[i].pos;
                        else tangent[i]*=.5f;
                        float level = rig.locks[i-dress].depth;
                        radius[i] = Mathf.Lerp(.006f,.023f,Mathf.Clamp01(level+.18f));
                        mass[i]=.15f+.85f*level;
                    }
                    float cap=i<dress ? 11+row[i]*7 : 7+mass[i]*12;
                    bendCos[i]=Mathf.Cos(cap*.5f*Mathf.Deg2Rad);
                    length[i]=tangent[i].magnitude;
                    rest[i]=pivot[i].pos+tangent[i];
                }
                var edges = new List<Seam>(dress);
                for (int i=0;i<dress;i++)
                for (int j=0;j<i;j++)
                {
                    if (row[i]!=row[j] || (chain[i]<16)!=(chain[j]<16)) continue;
                    int dx=Mathf.Abs(chain[i]-chain[j]);
                    if (dx==1 || (chain[i]<16 && dx==15))
                        edges.Add(new Seam(i,j,(rest[i]-rest[j]).magnitude));
                }
                seams = edges.ToArray();
            }

            internal void Angle(int i,float value) => angles[i]=value;
            internal float Bend(int i)
            {
                if (chain[i]>=16) return angles[i];
                int k=4*chain[i]+row[i];
                int left=ring[(k+60)%64], right=ring[(k+4)%64];
                if (left<0 || right<0) return angles[i];
                float mean=(angles[left]+angles[right])*.5f;
                // Carry neighbouring pleats upward as a knee moves into the cloth.
                return Mathf.Lerp(angles[i],mean,mean>angles[i]?.51f:.29f);
            }

            // Evaluate the guide chain without first writing a throwaway
            // pose to every Transform. Only Fit commits final bone rotations.
            internal void Aim(int i,Quaternion q,Vector3 tangent,Vector3 fan,float gap)
            {
                int j=parent[i];
                var origin=start[i]=j<0 ? pivot[i].t.position : start[j]+rotation[j]*offset[i];
                rotation[i]=origin.y > guideReach[i]+gap ? q : Ground(q,origin,tangent,fan,gap);
            }

            // Preserve the original Gauss-Seidel order and float operation order.
            // Test and solve a seam using the same distance, without taking a
            // second square root or copying the endpoints back and forth.
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            void Constrain(int i, int j, float min, float max, float strength)
            {
                ref var a = ref trial[i];
                ref var b = ref trial[j];
                float dx = a.x-b.x, dy = a.y-b.y, dz = a.z-b.z;
                float d = (float)System.Math.Sqrt(dx*dx + dy*dy + dz*dz);
                if (d < .00001f || (d >= min && d <= max)) return;
                float target = d < min ? min : max;
                float wa = mass[i], wb = mass[j];
                float scale = (d-target)*strength / (d*(wa+wb));
                dx *= scale; dy *= scale; dz *= scale;
                // Explicit temporaries preserve the rounding points of Vector3 * mass.
                float ax = dx*wa, ay = dy*wa, az = dz*wa;
                float bx = dx*wb, by = dy*wb, bz = dz*wb;
                a.x -= ax; a.y -= ay; a.z -= az;
                b.x += bx; b.y += by; b.z += bz;
            }

            void Shape()
            {
                for (int k=0; k<seams.Length; ++k)
                {
                    ref readonly var edge = ref seams[k];
                    Constrain(edge.a, edge.b, edge.min, edge.max, .62f);
                }
                for (int i=0; i<dress; ++i)
                {
                    int j = parent[i];
                    if (j >= 0)
                    {
                        float target = length[i];
                        Constrain(i, j, target, target, .78f);
                    }
                    else
                    {
                        ref var p = ref trial[i];
                        ref readonly var g = ref guide[i];
                        p.x += (g.x-p.x)*.32f;
                        p.y += (g.y-p.y)*.32f;
                        p.z += (g.z-p.z)*.32f;
                    }
                }
            }

            internal void Solve(SheetRig rig, float down)
            {
                at=rig.model.position;
                var sideAxis=rig.pelvis.t.right;
                for(int i=0;i<count;i++)
                {
                    Vector3 dir=rotation[i]*tangent[i];
                    Vector3 point=start[i]+dir;
                    direction[i]=dir;
                    guide[i]=point;
                    if (i<dress && down>0)
                    {
                        // A horizontal skirt should flatten across the shins,
                        // with the flexible hem settling farther than the waistband.
                        float w=(row[i]+1)*.25f;
                        point.y-=down*w*w*Mathf.Clamp(point.y-.065f,0,.26f)*.83f;
                        float side=rest[i].x;
                        point+=sideAxis*(down*side*.18f*w);
                    }
                    trial[i]=point;
                }
                for (int pass=0;pass<3;pass++)
                {
                    Shape();
                    contact.Project(trial,radius,mass,chain,row,count);
                    if (pass==1)
                    {
                        // The middle pass enforces the floor only.
                        for (int i=0;i<dress;i++) if (trial[i].y<.024f) trial[i].y=.024f;
                        for (int i=dress;i<count;i++) if (trial[i].y<.016f) trial[i].y=.016f;
                        continue;
                    }
                    for (int i=0;i<count;i++)
                    {
                        ref var p=ref trial[i];
                        // The widest standard row is .063 m, so the reduced
                        // clearance fits the narrow grid. Keep the general
                        // query for larger custom radii.
                        float gap=radius[i]*.62f;
                        if(gap>.04f)p=rig.Outside(p,i>=dress,gap);
                        else
                        {
                            int mask=(rig.Candidates(p)>>SegmentCount)&(i>=dress?SegmentMask:SegmentMask-1);
                            if(mask!=0)rig.ProjectCandidates(ref p,gap,0,SegmentCount,mask);
                        }
                        float floor=i<dress?.024f:.016f;
                        if(!(p.y>=floor))p.y=floor;
                    }
                }
                System.Array.Copy(trial,solo,count);
                if (!rig.PairedUpdate) Fit();
                ready=true;
            }

            void Fit(float pairWeight=1)
            {
                for (int i=0;i<count;i++)
                {
                    var bone=pivot[i];
                    Vector3 dir=direction[i];
                    var origin=bone.t.position;
                    Vector3 goal=(pairWeight==1 ? trial[i] : Vector3.LerpUnclamped(solo[i],trial[i],pairWeight))-origin;
                    if (goal.sqrMagnitude<.000001f || length[i]<.001f)
                    {
                        Place(i,rotation[i]);
                        continue;
                    }
                    var q=Quaternion.FromToRotation(dir,goal);
                    bool hem=i<dress;
                    var limited=q;
                    if(q.w < bendCos[i])
                    {
                        float max=hem ? 11+row[i]*7 : 7+mass[i]*12;
                        limited=Quaternion.RotateTowards(Quaternion.identity,q,max);
                    }
                    var applied=Quaternion.Lerp(Quaternion.identity,limited,hem?.84f:.61f)*rotation[i];
                    if(origin.y < length[i]+.03f)
                        applied=Ground(applied,origin,tangent[i],dir,hem?.022f:.013f);
                    Place(i,applied);
                }
            }

            void Place(int i, Quaternion applied)
            {
                // Keep the measured joint origin. Write rotations relative
                // to the already solved parent so Unity does not traverse
                // the entire chain to convert each world-space rotation.
                appliedPose[i]=applied;
                int j=parent[i];
                var bone=pivot[i];
                if (j<0)
                {
                    bone.Place(applied);
                    return;
                }
                var q=appliedPose[j];
                var inverse=new Quaternion(-q.x,-q.y,-q.z,q.w);
                bone.t.localRotation=parentFrame[i]*(inverse*applied)*bone.rot;
            }

            void StartPair(Vector3 placement)
            {
                var delta=placement-at;
                if (delta.sqrMagnitude>1e-12f)
                {
                    for(int i=0;i<count;i++){ guide[i]+=delta; solo[i]+=delta; }
                    at=placement;
                }
                System.Array.Copy(solo,trial,count);
            }

            internal static void Pair(SheetRig a,SheetRig b)
            {
                var left=a.cloth; var right=b.cloth;
                if (!left.ready || !right.ready) return;
                left.StartPair(a.model.position); right.StartPair(b.model.position);
                var hipA=a.Hip; var hipB=b.Hip;
                float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.8f,1.35f,(hipA-hipB).magnitude));
                if (weight>0)
                {
                    // The hips do not move until Fit commits the final pose.
                    float spacing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.17f,.42f,Mathf.Abs(hipB.x-hipA.x))) *
                        Mathf.SmoothStep(1,0,Mathf.InverseLerp(.13f,.51f,Mathf.Abs(hipB.y-hipA.y))) *
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(.40f,.70f,Mathf.Min(hipA.y,hipB.y)));
                    float middle=(hipA.x+hipB.x)*.5f;
                    for (int k=0;k<2;k++)
                    {
                        left.contact.Cross(left.trial,left.radius,left.mass,left.count,
                            right.trial,right.radius,right.mass,right.count);
                        left.Share(b,hipA,Mathf.Sign(hipB.x-hipA.x),middle,spacing);
                        right.Share(a,hipB,Mathf.Sign(hipA.x-hipB.x),middle,spacing);
                    }
                }
                left.Fit(weight); right.Fit(weight);
            }

            void Share(SheetRig foe,Vector3 hip,float side,float middle,float w)
            {
                // The divider moves dress particles independently. Apply it
                // before the body sweep so locks need no divider test.
                if(w>0)
                    for(int i=0;i<dress;i++)
                    {
                        ref var p=ref trial[i];
                        float overlap=(p.x-middle)*side+radius[i];
                        if (overlap>0)
                        {
                            float amount=Mathf.Min(overlap,.18f)*w;
                            p.x-=amount*side*.78f;
                            p.z+=Mathf.Clamp((p.z-hip.z)*6,-1,1)*amount*.39f;
                        }
                    }
                for(int i=0;i<count;i++)
                {
                    ref var point=ref trial[i];
                    float gap=radius[i];
                    if(gap>.08f)
                    {
                        point=foe.Outside(point,true,gap);
                        continue;
                    }
                    int bits=foe.Candidates(point);
                    if(bits==0)continue;
                    int shift=gap<=.04f?SegmentCount:0;
                    int mask=(bits>>shift)&SegmentMask;
                    if(mask!=0) foe.ProjectCandidates(ref point,gap,0,shift,mask);
                }
                Shape();
                contact.Project(trial,radius,mass,chain,row,count);
            }
        }
    }
}