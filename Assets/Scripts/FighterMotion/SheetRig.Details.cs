using System.Collections.Generic;
using UnityEngine;

namespace Cd.Duel
{
    public sealed partial class SheetRig
    {
        // Coarse fold controls do the large movements. The material pass only
        // has to correct the remaining distance to the body or floor.
        readonly List<Panel> panels = new();
        // Regular rows and the shorter second apron interval share yaw.
        readonly Quaternion[] twists = new Quaternion[5];
        readonly List<Strand> locks = new();
        // Only equal bind depths share a rotation. No spatial quantization
        // and no previous-frame values participate in the current pose.
        int[] lockSlot;
        float[] lockDepth;
        Quaternion[] lockParent;
        readonly List<Bone> tail = new();
        SkinnedMeshRenderer face;
        int blink, mouth, brow;
        float relax;

        readonly struct Panel
        {
            internal readonly Bone bone;
            internal readonly Vector3 radial, tangent, axis;
            internal readonly float depth, leftWeight, fall, foldWeight, curlWeight;
            internal readonly int row;
            internal Panel(Bone b, Vector3 direction, Vector3 length, float t, int band)
            {
                bone = b; radial = direction; tangent = length; depth = t;
                row = band;
                axis = Vector3.Cross(Vector3.down, radial);
                leftWeight = Mathf.InverseLerp(-.62f, .62f, radial.x);
                fall = Mathf.InverseLerp(.08f,.74f,depth);
                foldWeight = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.33f,.85f,depth));
                curlWeight = Mathf.InverseLerp(0,.55f,Mathf.Max(0,-radial.z)+Mathf.Abs(radial.x)*.52f);
            }
        }

        readonly struct Strand
        {
            internal readonly Bone bone;
            internal readonly Vector3 tangent;
            internal readonly float depth, side, rear;
            internal Strand(Bone b, Vector3 length, Vector3 head)
            {
                bone = b; tangent = length;
                depth = Mathf.InverseLerp(.018f, .57f, head.y - b.pos.y);
                side = Mathf.Clamp((b.pos.x - head.x) / .16f, -1, 1);
                rear = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.025f, .108f, b.pos.z - head.z));
            }
        }

        void BindDetails()
        {
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.updateWhenOffscreen = true;
                Mesh mesh = skin.sharedMesh;
                if (!mesh || mesh.blendShapeCount == 0 || mesh.GetBlendShapeIndex("まばたき") < 0) continue;
                face = skin;
                blink = mesh.GetBlendShapeIndex("まばたき");
                mouth = mesh.GetBlendShapeIndex("あ");
                brow = mesh.GetBlendShapeIndex(fish ? "下" : "怒り眉");
            }
            // Walk in parent order. All lengths and rest angles are measured
            // on this prefab so the two different hems keep their own cut.
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                string key = t.name;
                bool apron = key.StartsWith("apron_C");
                if ((key.StartsWith("Skirt_C") || apron) && key.EndsWith("_R00"))
                {
                    var root = new Bone(t, model);
                    var radial = new Vector3(root.pos.x, 0, root.pos.z - pelvis.pos.z - .02f).normalized;
                    int[] rows = apron ? new[] {0,3,4} : new[] {0,4,8,11,13};
                    for (int i = 0; i < rows.Length - 1; ++i)
                    {
                        if (!bones.TryGetValue(key.Replace("_R00","_R"+rows[i].ToString("00")), out var a) ||
                            !bones.TryGetValue(key.Replace("_R00","_R"+rows[i+1].ToString("00")), out var b)) continue;
                        var pivot = new Bone(a, model);
                        var segment = model.InverseTransformPoint(b.position) - pivot.pos;
                        if (i == rows.Length - 2) segment *= apron ? 1.8f : 1.3f;
                        panels.Add(new Panel(pivot,radial,segment,rows[i] / (apron ? 4f : 13f), apron && i>0 ? 4 : i));
                    }
                }
                if (!key.StartsWith("backHair_") && !key.StartsWith("sideHair_")) continue;
                var bone = new Bone(t,model);
                int level = 0;
                for (var parent = t.parent; parent && parent != head.t && parent != model; parent = parent.parent) ++level;
                if (level != 0 && (level % 3 != 0 || bone.pos.y > head.pos.y + .02f)) continue;
                Vector3 direction = Vector3.down;
                if (t.childCount > 0)
                    direction = (model.InverseTransformPoint(t.GetChild(0).position) - bone.pos).normalized;
                else if (t.parent != head.t)
                    direction = (bone.pos - model.InverseTransformPoint(t.parent.position)).normalized;
                locks.Add(new Strand(bone,direction * (t.childCount > 0 ? .204f : .094f),head.pos));
            }
            var slots = new Dictionary<float,int>();
            lockSlot = new int[locks.Count];
            for (int i=0; i<locks.Count; i++)
            {
                float depth = locks[i].depth;
                if (!slots.TryGetValue(depth, out int slot))
                    slots.Add(depth,slot=slots.Count);
                lockSlot[i]=slot;
            }
            lockDepth = new float[slots.Count];
            lockParent = new Quaternion[slots.Count];
            foreach (var pair in slots) lockDepth[pair.Value]=pair.Key;
            for (int i = 1; i <= 6; ++i)
                if (bones.ContainsKey("tail.00" + i)) tail.Add(Bind("tail.00" + i));
        }

        // Limit the downward angle of a cloth segment while preserving its
        // length. The last rows then fan over the ground, not into the knees.
        static Quaternion Ground(Quaternion q, Vector3 at, Vector3 offset, Vector3 spread, float gap)
        {
            var d = q * offset;
            if (at.y + d.y >= gap) return q;
            float len = d.magnitude;
            if (len < .001f) return q;
            float y = Mathf.Clamp(gap - at.y, -len, .48f * len);
            var horizontal = new Vector3(d.x,0,d.z);
            float span=horizontal.magnitude;
            if (span<.08f)
                horizontal+=new Vector3(spread.x,0,spread.z).normalized*(.085f-span);
            var v = horizontal.normalized * Mathf.Sqrt(Mathf.Max(0,len*len-y*y)) + Vector3.up * y;
            return Quaternion.FromToRotation(d, v) * q;
        }

        void Details(string id, float frame, Quaternion hip, Quaternion torso, Quaternion skull)
        {
            float rise = swing.rise;
            Vector3 ToWorld(Vector3 x) => space * new Vector3(x.x*direction,x.y,x.z*direction);
            var inv = Quaternion.Inverse(hip);
            Vector3 skirtLag = inv*ToWorld(swing.skirt);
            Vector3 hairLag = Quaternion.Inverse(torso)*ToWorld(swing.hair);
            float flinch = 0;
            if (role == 1 || id[0] == 'H')
            {
                float since = id[0] == 'H' ? frame - active.First : 100;
                foreach (var key in active.keys)
                    if (key.stop > 0 && frame >= key.frame) since = frame - key.frame;
                flinch = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.5f,1.5f,since)) *
                         Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.5f,9,since));
            }
            // CaptureBody has already sampled these world positions after IK.
            Vector3 thighL=(Vector3)proxies[4]-(Vector3)proxies[3];
            Vector3 thighR=(Vector3)proxies[8]-(Vector3)proxies[7];
            var l = inv * thighL.normalized;
            var r = inv * thighR.normalized;
            float down = Mathf.InverseLerp(.47f, .13f, pose[0].y) * Mathf.InverseLerp(.74f, .24f, pose[3].y);
            float squat = Mathf.InverseLerp(.76f, .43f, pose[0].y) * (1 - down);
            float airborne = Mathf.InverseLerp(.135f,.46f,Mathf.Min(pose[13].y,pose[22].y));
            // The hem continues past the knee. Let it fall close to a folded shin
            // but keep its arc open when the heel is driving forward.
            static float Fold(Vector3 thigh,Vector3 shin) =>
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(24,100,Vector3.Angle(thigh,shin)));
            float foldL = Fold(thighL,(Vector3)proxies[5]-(Vector3)proxies[4]);
            float foldR = Fold(thighR,(Vector3)proxies[9]-(Vector3)proxies[8]);
            float kick = Mathf.InverseLerp(.58f, 1.14f, Mathf.Max(pose[13].y,pose[22].y)-Mathf.Max(0,pose[0].y-.86f));
            // Each vertical strip shares a radial direction and knee load.
            float flare=0,folded=0,overKnee=0,flutter=0;
            Vector3 dl=new Vector3(l.x,0,l.z).normalized, dr=new Vector3(r.x,0,r.z).normalized;
            float tiltL=Mathf.Acos(Mathf.Clamp(-l.y,-1,1))*Mathf.Rad2Deg;
            float tiltR=Mathf.Acos(Mathf.Clamp(-r.y,-1,1))*Mathf.Rad2Deg;
            float liftL=Mathf.InverseLerp(35,78,tiltL), liftR=Mathf.InverseLerp(35,78,tiltR);
            float cap=Mathf.Lerp(113,78,squat);
            float biasL=Mathf.Min(cap,tiltL*Mathf.Lerp(.55f,.97f,liftL));
            float biasR=Mathf.Min(cap,tiltR*Mathf.Lerp(.55f,.97f,liftR));
            for (int i=0; i<panels.Count; ++i)
            {
                var panel = panels[i];
                var radial = panel.radial;
                if (panel.depth==0)
                {
                    float KneePanel(Vector3 pointing, float raise, float bias, float side)
                    {
                        float direction = Vector3.Dot(radial, pointing);
                        float coverage = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.28f, .83f, direction));
                        return coverage * Mathf.Lerp(.46f,1,Mathf.Clamp01(side*1.84f+.37f*raise)) * bias;
                    }
                    float raiseL = KneePanel(dl,liftL,biasL,panel.leftWeight);
                    float raiseR = KneePanel(dr,liftR,biasR,1-panel.leftWeight);
                    flare = Mathf.Max(raiseL,raiseR);
                    folded = (raiseL * foldL + raiseR * foldR) / Mathf.Max(1,raiseL + raiseR);
                    overKnee = Mathf.SmoothStep(0,1,Mathf.InverseLerp(58,96,flare));
                    flare = Mathf.Max(flare,squat*(46-17*radial.z));
                    // Every row on this strip has the same radial direction.
                    flutter = (6-5*rise)*airborne + Vector3.Dot(skirtLag,radial)*17
                        + skirtLag.y*6 + flinch*3;
                }
                float depth = panel.depth;
                float curl = Mathf.Max(squat * 39, Mathf.InverseLerp(22, 65, flare) * 31);
                curl *= panel.curlWeight;
                float hem = curl * panel.fall * (1-.69f*kick);
                hem += (7+folded*38) * overKnee * panel.foldWeight;
                float angle = (flare - hem + flutter*(.24f + depth))*(1-.87f*down);
                cloth.Angle(i,angle);
            }
            // Evaluate each common yaw only once. A strip shares its radial vector.
            int ready=0;
            Vector3 fanOut=default;
            for (int i=0;i<panels.Count;i++)
            {
                var panel=panels[i];
                int row=panel.row;
                if ((ready & (1<<row))==0)
                {
                    float twist = swing.turn*(2+panel.depth*7);
                    twists[row] = hip * Quaternion.AngleAxis(twist,Vector3.up);
                    ready |= 1<<row;
                }
                if (row==0) fanOut=hip*panel.radial;
                var drape = twists[row] * Quaternion.AngleAxis(cloth.Bend(i),panel.axis);
                cloth.Aim(i,drape,panel.tangent,fanOut,.025f);
            }
            float variation = Mathf.Clamp(Vector3.Dot(space*(pose[1]-pose[0]),torso*Vector3.back)*30,-9,9);
            float sweep = Mathf.Clamp((pose[0].y-.82f)*105,-12,16);
            for (int i=0;i<tail.Count;++i)
            {
                var b=tail[i];
                var delta=Quaternion.Euler((-sweep*.3f-squat*3+rise*4)/(1+i*.22f),(variation+3)/2,0);
                b.t.localRotation=b.local*delta;
            }
            var front = Vector3.ProjectOnPlane(torso*Vector3.back,Vector3.up);
            var upright = front.sqrMagnitude > .001f ? Basis(front,Vector3.up) : torso;
            for (int i=0;i<lockDepth.Length;i++)
            {
                float depth = lockDepth[i];
                var orient = Quaternion.Slerp(skull,torso,.19f+.66f*depth);
                lockParent[i] = Quaternion.Slerp(orient,upright,depth*.47f*(1-down));
            }
            for(int i=0;i<locks.Count;++i)
            {
                var strand = locks[i];
                float tip = strand.depth, rear = strand.rear;
                float free = .23f + .77f*tip;
                var parent = lockParent[lockSlot[i]];
                // Carry the long back locks clear of the shoulder and waist.
                // A short delay on impact lets the ends continue travelling
                // as the neck starts to recover.
                float trail = (hairLag.z*20 - rise*3 - flinch*4) * free;
                float away = (fish ? 11 : 7) * rear + rear*tip*(squat*13+airborne*6);
                float side = strand.side * (fish ? 9 : 6) * (.65f+.35f*tip);
                float spread = 26*down*tip;
                float sweepSide = (hairLag.x*19 + swing.turn*14)*free;
                var q = parent * Quaternion.Euler(-away-trail,swing.turn*10*free,side+spread*strand.side+sweepSide);
                var fan = parent * new Vector3(strand.side,0,.6f+rear);
                cloth.Aim(i+panels.Count,q,strand.tangent,fan,.021f);
            }
            cloth.Solve(this,down);
            if (!face) return;
            float close = Mathf.Max(down * 96, flinch * 87);
            if (id == "M01") close = Mathf.Max(close,94*Mathf.Clamp01(1-Mathf.Abs(frame-42)/3));
            face.SetBlendShapeWeight(blink,close);
            float effort = Mathf.InverseLerp(.42f,.63f,
                Mathf.Max((pose[10]-pose[8]).magnitude,(pose[19]-pose[17]).magnitude));
            if(mouth>=0) face.SetBlendShapeWeight(mouth, (effort*28+squat*8+flinch*29)*(1-down));
            if(brow>=0) face.SetBlendShapeWeight(brow, (12+effort*25+flinch*34)*(1-relax));
        }
    }
}