using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cd.Duel
{
    // Opt-in. Call after the last FK/IK edit, before EFHeadFrame.LateUpdate.
    public sealed partial class SheetRig
    {
        readonly struct ContactSlot
        {
            public readonly SkinnedMeshRenderer skin;
            public readonly int slot;
            public readonly Vector4 layer;
            public ContactSlot(SkinnedMeshRenderer s, int i, Vector4 l)
            { skin = s; slot = i; layer = l; }
        }

        List<ContactSlot> contacts;
        MaterialPropertyBlock contactBlock;
        readonly Vector4[] proxies = new Vector4[17];
        static readonly int BodyId = Shader.PropertyToID("_DuelBody");
        // The two knee landmarks are also exposed to the rig inspector.
        static readonly int LeftKneeId=Shader.PropertyToID("_DuelKneeL");
        static readonly int RightKneeId=Shader.PropertyToID("_DuelKneeR");
        static readonly int ContactId = Shader.PropertyToID("_DuelContact");
        static readonly int RivalId = Shader.PropertyToID("_DuelRival");
        static readonly int DividerId = Shader.PropertyToID("_DuelDivider");
        Vector4 divider, tuning, beltFit;
        static readonly int TuningId=Shader.PropertyToID("_DuelDrape");
        static readonly int StrandId=Shader.PropertyToID("_DuelStrand");
        static readonly int PivotId=Shader.PropertyToID("_DuelPivot");
        Vector4 strand, anchor;
        float lockArc, contactBand, hairBend;
        Vector3 hairSpin, hairShift, pivotShift;

        static readonly int BeltId=Shader.PropertyToID("_DuelBelt");
        static readonly int OtherShellId = Shader.PropertyToID("_DuelOtherShell");
        Vector4[] otherBody, otherShell;
        Vector3 contactHead;
        Transform toeL, toeR;

        // x kind: 1 hem, 2 hair, 3 waist trim. y capsule clearance. z ground clearance. w spread.
        public Vector4 SurfaceLayer(SkinnedMeshRenderer skin, int materialSlot)
        {
            var materials = skin.sharedMaterials;
            if (materialSlot < 0 || materialSlot >= materials.Length) return default;
            return Layer(skin, materials[materialSlot]);
        }

        Vector4 Layer(SkinnedMeshRenderer skin, Material m)
        {
            if (!m || !m.shader || m.shader.name != "EF Studio/Soft Portrait") return default;
            static Vector4 Hem(float gap) => new(1, gap, .003f + gap * .42f, .68f);
            var locks = new Vector4(2, .008f, .004f, .52f);
            if (fish)
                return m.name switch
                {
                    "DS_M_Skirt" => Hem(.007f),
                    "DS_M_Apron" => Hem(.014f),
                    "DS_M_BackHair" => locks,
                    "DS_M_SideHair" => new Vector4(2,.008f,.004f,.53f),
                    _ => default
                };
            string n = skin.name;
            if (n.StartsWith("02M ", StringComparison.Ordinal)) return locks;
            if (n.StartsWith("05A ",StringComparison.Ordinal)) return new Vector4(3,.010f,.005f,.10f);
            if (n.StartsWith("05B ",StringComparison.Ordinal)) return new Vector4(3,.017f,.006f,.10f);
            if (n.StartsWith("05C ", StringComparison.Ordinal) || n.StartsWith("08B ", StringComparison.Ordinal))
                return Hem(.024f);
            if (n.StartsWith("06A ", StringComparison.Ordinal)) return Hem(.004f);
            if (n.StartsWith("06B ", StringComparison.Ordinal)) return Hem(.009f);
            if (n.StartsWith("07A ", StringComparison.Ordinal)) return Hem(.013f);
            if (n.StartsWith("07B ", StringComparison.Ordinal)) return Hem(.016f);
            if (n.StartsWith("07C ", StringComparison.Ordinal)) return Hem(.019f);
            return default;
        }

        void BindContacts()
        {
            dressSurface = new DressSurface(this);
            contacts = new List<ContactSlot>();
            contactBlock = new MaterialPropertyBlock();
            bones.TryGetValue("つま先.L", out toeL);
            bones.TryGetValue("つま先.R", out toeR);
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var materials = skin.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var layer = Layer(skin, materials[i]);
                    if (layer.x == 0) continue;
                    // Cloude has a separate renderer for each layer; BigFish shares one.
                    contacts.Add(new ContactSlot(skin, fish ? i : -1, layer));
                    if (!fish) break;
                }
            }
        }

        static Vector4 Cap(Vector3 p, float r) => new(p.x, p.y, p.z, r);

        // Build a broad phase once per pose. Cloth contacts repeatedly visit
        // these twelve capsules. Keep the projection order and narrow phase
        // identical to the mesh validator and the vertex shader.
        static readonly int[] CapsuleStarts = {0,1,11,12,14,15,3,4,5,7,8,9};
        // Each axis stores the possible capsule indices at 5 cm intervals.
        // The upper bits cover the common smaller clearances. The lower bits
        // include the widest skirt margin (38 mm + 41 mm) and one rounding guard.
        // The precise tapered capsule test still runs for every surviving bit.
        const int Bins=64, BinsPerMeter=20, SegmentCount=12;
        const int SegmentMask=(1<<SegmentCount)-1;
        // A query outside the grid only needs the segments that straddle
        // or lie beyond an edge, in the same two clearance ranges.
        int overflow;
        readonly int[] bins=new int[3*Bins];
        Vector3 zero;
        static readonly byte[] FirstBit = {0,1,28,2,29,14,24,3,30,22,20,15,25,17,4,8,
                                            31,27,13,23,21,19,16,7,26,12,18,6,11,5,10,9};

        // Twelve moving segments serve the entire cloth solve. Keep the
        // projection divisor, endpoint bounds and taper in pose-local storage.
        // Division and the order of the dot products match PushSurface.
        readonly Segment[] segments=new Segment[SegmentCount];
        struct Segment
        {
            Vector3 a,axis,lo,hi;
            float radius,endRadius,limit,denom;

            internal void Set(Vector4 start,Vector4 end)
            {
                a=start;
                axis=(Vector3)end-a;
                lo=Vector3.Min(a,end);
                hi=Vector3.Max(a,end);
                radius=start.w;
                endRadius=end.w;
                limit=Mathf.Max(radius,end.w);
                denom=Mathf.Max(Vector3.Dot(axis,axis),1e-8f);
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            internal bool Project(ref Vector3 p,float gap,float band)
            {
                float span=limit+gap+band;
                if((p.y<lo.y-span) | (p.y>hi.y+span) | (p.x<lo.x-span) |
                   (p.x>hi.x+span) | (p.z<lo.z-span) | (p.z>hi.z+span)) return false;
                // Preserve float rounding at the same boundaries as Vector3
                // operators and Dot, including on Mono with extended temporaries.
                float ax=(float)(p.x-a.x), ay=(float)(p.y-a.y), az=(float)(p.z-a.z);
                float t=Mathf.Clamp01((float)(ax*axis.x+ay*axis.y+az*axis.z)/denom);
                float x=(float)(p.x-(float)(a.x+(float)(t*axis.x)));
                float y=(float)(p.y-(float)(a.y+(float)(t*axis.y)));
                float z=(float)(p.z-(float)(a.z+(float)(t*axis.z)));
                float r=Mathf.LerpUnclamped(radius,endRadius,t)+gap;
                float d2=(float)(x*x+y*y+z*z);
                if(d2>=(r+band)*(r+band))return false;
                float d=Mathf.Sqrt(Mathf.Max(1e-10f,d2));
                float rx=1f, ry=0f, rz=0f;
                if(d2>=1e-10f)
                {
                    rx=(float)(x/d); ry=(float)(y/d); rz=(float)(z/d);
                }
                float depth=r+band-d;
                float push=(float)(band>0?depth*depth/(band+depth):depth);
                p.x+=(float)(rx*push); p.y+=(float)(ry*push); p.z+=(float)(rz*push);
                return true;
            }
        }

        void Mark(int offset,int bit,float a,float b,float origin,float radius)
        {
            float lo=a<b?a:b, hi=a>b?a:b;
            int first=(int)(((float)(lo-radius)-origin)*BinsPerMeter);
            int last=(int)(((float)(hi+radius)-origin)*BinsPerMeter);
            if(first<0 || last>=Bins)overflow|=bit;
            if(first<0)first=0;
            if(last>=Bins)last=Bins-1;
            for(int i=first;i<=last;i++) bins[offset+i]|=bit;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        int Candidates(in Vector3 p)
        {
            // Most rival queries miss in the horizontal direction. Retain
            // the overflow path for poses that reach outside the grid.
            int x=(int)((p.x-zero.x)*BinsPerMeter);
            if((uint)x>=Bins)return overflow;
            if(bins[x]==0 && overflow==0)return 0;
            int y=(int)((p.y-zero.y)*BinsPerMeter);
            int z=(int)((p.z-zero.z)*BinsPerMeter);
            if ((uint)(y|z)>=Bins) return overflow;
            return bins[x]&bins[y+Bins]&bins[z+2*Bins];
        }

        Vector3 Outside(Vector3 point, bool includeNeck, float gap, float band=0)
        {
            if(gap+band>.08f)return PushBody(point,proxies,includeNeck,gap,band);
            int shift=gap+band<=.04f?SegmentCount:0;
            int mask=(Candidates(point)>>shift)&(includeNeck?SegmentMask:SegmentMask-1);
            if(mask!=0) ProjectCandidates(ref point,gap,band,shift,mask);
            return point;
        }

        // The caller already tested the initial mask. Keep the same capsule
        // order when a projection changes bins, and write only on contact.
        void ProjectCandidates(ref Vector3 point,float gap,float band,int shift,int mask)
        {
            do
            {
                int bit=mask&-mask;
                int i=FirstBit[unchecked((uint)bit*0x077CB531u)>>27];
                mask^=bit;
                // A projection can bring a point into a different cell. Continue
                // there, retaining the original order of the remaining tests.
                if(segments[i].Project(ref point,gap,band) && i<SegmentCount-1)
                {
                    mask=(Candidates(point)>>shift)&SegmentMask&-(bit<<1);
                }
            } while(mask!=0);
        }

        void CaptureBody()
        {
            if (contacts == null) BindContacts();
            contactHead = head.t.position;
            proxies[0] = Cap(neck.t.position, .085f);
            proxies[1] = Cap(chest.t.position, .130f);
            proxies[2] = Cap(Hip, .105f);
            void SideData(Side s, int leg, int arm, Transform toe)
            {
                proxies[leg] = Cap(s.thigh.t.position, .078f);
                proxies[leg+1] = Cap(s.knee.t.position, .052f);
                proxies[leg+2] = Cap(s.ankle.t.position, .040f);
                proxies[leg+3] = Cap(toe ? toe.position : s.ankle.t.position + s.sole * Vector3.back * .12f, .044f);
                proxies[arm] = Cap(s.arm.t.position, .045f);
                proxies[arm+1] = Cap(s.elbow.t.position, .040f);
                proxies[arm+2] = Cap(s.wrist.t.position, .035f);
            }
            SideData(left, 3, 11, toeL);
            SideData(right, 7, 14, toeR);
            zero=(Vector3)proxies[2]-new Vector3(1.6f,1.6f,1.6f);
            overflow=0;
            Array.Clear(bins,0,bins.Length);
            for (int i=0;i<CapsuleStarts.Length;i++)
            {
                int start=CapsuleStarts[i], bit=1<<i;
                var a=proxies[start]; var b=proxies[start+1];
                segments[i].Set(a,b);
                float radius=Mathf.Max(a.w,b.w)+.08001f;
                Mark(0,bit,a.x,b.x,zero.x,radius);
                Mark(Bins,bit,a.y,b.y,zero.y,radius);
                Mark(2*Bins,bit,a.z,b.z,zero.z,radius);
                bit<<=SegmentCount;
                radius=Mathf.Max(a.w,b.w)+.04001f;
                Mark(0,bit,a.x,b.x,zero.x,radius);
                Mark(Bins,bit,a.y,b.y,zero.y,radius);
                Mark(2*Bins,bit,a.z,b.z,zero.z,radius);
            }
        }

        // Sample both fighters after the last pose. Never use one fighter's
        // previous frame for the other fighter's impact or seek.
        public static void ResolvePair(SheetRig first, SheetRig second)
        {
            if (first.contacts == null) first.CaptureBody();
            if (second.contacts == null) second.CaptureBody();
            ClothCage.Pair(first,second);
            first.dressSurface.Read(first);
            second.dressSurface.Read(second);
            first.ApplyContacts(second, true);
            second.ApplyContacts(first, true);
        }

        public static void PreviewPair(SheetRig first,SheetRig second,MotionSheet sheet,int firstRole,float frame)
        {
            if (sheet.Actors != 2) throw new ArgumentException("Expected a paired take",nameof(sheet));
            bool a=first.PairedUpdate, b=second.PairedUpdate;
            first.PairedUpdate=second.PairedUpdate=true;
            try
            {
                first.Preview(sheet,firstRole,frame);
                second.Preview(sheet,1-firstRole,frame);
                ResolvePair(first,second);
            }
            finally { first.PairedUpdate=a; second.PairedUpdate=b; }
        }

        internal bool PairedUpdate { get; set; }

        Quaternion solvedHead, solvedChest;
        // Contact landmarks can change during a held tick (placement, IK).
        // Compare exact values against the last solve before reusing its result.
        internal bool BodyUnchanged()
        {
            bool At(Transform t,int i) => t.position.Equals((Vector3)proxies[i]);
            bool Same(Side s,int leg,int arm,Transform toe) =>
                At(s.thigh.t,leg) && At(s.knee.t,leg+1) && At(s.ankle.t,leg+2) &&
                (toe ? At(toe,leg+3) : (s.ankle.t.position+s.sole*Vector3.back*.12f).Equals((Vector3)proxies[leg+3])) &&
                At(s.arm.t,arm) && At(s.elbow.t,arm+1) && At(s.wrist.t,arm+2);
            return head.t.position.Equals(contactHead) && head.t.rotation.Equals(solvedHead) &&
                chest.t.rotation.Equals(solvedChest) && At(neck.t,0) && At(chest.t,1) &&
                Same(left,3,11,toeL) && Same(right,7,14,toeR);
        }

        internal void SyncPose()
        {
            CaptureBody();
            if (!PairedUpdate) ApplyContacts(null);
        }

        public void SyncSurfaceContacts(SheetRig rival = null)
        {
            CaptureBody();
            rival?.CaptureBody();
            if (rival != null) rival.dressSurface.Read(rival);
            ApplyContacts(rival);
        }

        static readonly int HeadId=Shader.PropertyToID("_Head");
        static readonly int FrontId=Shader.PropertyToID("_Front");
        static readonly int UpId=Shader.PropertyToID("_Up");

        // The opposite elbow stays behind the planted foot while the kicking
        // knee returns inside the guard. Measure along the facing axes so
        // mirrored playback, seeks and exported clips use the same catch.
        float FrontLockCatch(float split, Vector3 heading, out float loading)
        {
            float freeAngle=Mathf.Sqrt(.43f*.43f+1.55f*split);
            float support=Vector3.Dot((Vector3)proxies[5]-(Vector3)proxies[15],heading);
            float tucked=Vector3.Dot((Vector3)proxies[16]-(Vector3)proxies[8],Vector3.Cross(heading,Vector3.up));
            float guard=Vector3.Dot((Vector3)proxies[13]-(Vector3)proxies[8],heading);
            loading=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.008f,.026f,Mathf.Abs(support-.208f)))*
                          Mathf.SmoothStep(0,1,Mathf.InverseLerp(.020f,.040f,tucked))*
                          Mathf.SmoothStep(1,0,Mathf.InverseLerp(.335f,.345f,guard));
            if (loading<=0) return freeAngle;
            float width=Vector3.Distance((Vector3)proxies[4],(Vector3)proxies[8]);
            float open=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.448f,.53f,width));
            float heel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.002f,.021f,split));
            float sweep=Mathf.Lerp(.43f+.43f*open,.745f+.07f*Mathf.InverseLerp(.424f,.569f,width),heel);
            return Mathf.Lerp(freeAngle,Mathf.Max(sweep,Mathf.Sqrt(.43f*.43f+1.9f*split)),loading);
        }

        // Choreograph the loose lengths in the head's horizontal frame. At
        // maximum reach the chest counter-rotates while the heel is still
        // rising. Ease the hair and its collar pivot through that reversal.
        // Pose-only inputs give the same result on a seek or a frozen frame.
        void EaseHairTurn(Vector3 facing, Vector3 heading, ref Vector3 origin, ref float turn)
        {
            hairBend=0;
            if (fish || turn<=.8f) return;

            Vector3 side=Vector3.Cross(heading,Vector3.up);
            float twist=Vector3.Dot(facing,side);
            float extension=proxies[9].y-proxies[5].y;
            float load=Mathf.Clamp(twist+.6f*extension-.735f,0,.365f);
            hairBend=8f*load*load*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.88f,1.21f,turn));
            if (hairBend>0)
            {
                hairSpin=(-.081f*heading+.148f*Vector3.up-.122f*side)*hairBend;
                hairShift=(.049f*heading+.004f*Vector3.up-.005f*side)*hairBend;
                pivotShift=(.068f*heading+.0195f*Vector3.up+.0035f*side)*hairBend;
                origin+=pivotShift;
            }

            // Delay the return of the rear curtain until the arms start to
            // close. Let the front tips crest, then coast past the heel.
            float unwinding=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.018f,.04f,-twist))*
                            Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,.55f,extension))*
                            Mathf.SmoothStep(0,1,Mathf.InverseLerp(.8f,1.05f,turn));
            if (unwinding<=0) return;
            float peak=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.296f,1.346f,extension));
            float lower=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.82f,1.03f,extension));
            float arms=proxies[13].y-proxies[16].y;
            float drift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.16f,1.325f,extension))*
                        Mathf.SmoothStep(1,0,Mathf.InverseLerp(.104f,.202f,arms));
            float gather=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,1.025f,extension))*
                         Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.035f,1.31f,extension));
            unwinding*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.245f,facing.y));
            turn+=unwinding*(.027f*peak+.004f*lower);
            lockArc+=unwinding*(.087f*drift+.26f*gather-.86f*lower*lockArc);
        }

        void ApplyContacts(SheetRig rival, bool surfaceReady = false)
        {
            solvedHead=head.t.rotation;
            solvedChest=chest.t.rotation;
            var q = solvedHead * Quaternion.Inverse(head.rot);
            otherBody = rival?.proxies;
            divider = default;
            if (otherBody != null)
            {
                Vector3 a = proxies[2], b = otherBody[2];
                // Ease out on cross-ups, kicks, jumps and knockdowns. Only the
                // loose hem yields at mid-distance, never the hip or the legs.
                float dx = b.x - a.x;
                float weight = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,.72f,Mathf.Min(a.y,b.y))) *
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(.10f,.42f,Mathf.Abs(b.y-a.y))) *
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.40f,Mathf.Abs(dx)));
                divider = new Vector4((a.x+b.x)*.5f,Mathf.Sign(dx),weight,1);
            }
            float hipY = proxies[2].y;
            float free = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.69f,.835f,hipY)) *
                         Mathf.SmoothStep(1,0,Mathf.InverseLerp(-.265f,-.1f,Mathf.Max(proxies[4].y,proxies[8].y)-hipY));
            float close = 0;
            if (otherBody!=null)
            {
                float dx = Mathf.Abs(otherBody[2].x-proxies[2].x);
                float low = Mathf.Min(hipY,otherBody[2].y);
                close = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,.72f,dx))*
                        Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.19f,1.38f,dx))*
                        Mathf.SmoothStep(1,0,Mathf.InverseLerp(.75f,.86f,low));
            }
            if (close>0)
            {
                // A long leading leg carries its hem over the opposing knee.
                // Let that side yield first so its neighbour retains pleat spacing.
                float Foot(Vector4[] body,float sign)=>Mathf.Max((body[5].x-body[2].x)*sign,(body[9].x-body[2].x)*sign);
                float lead=Foot(proxies,divider.y)-Foot(otherBody,-divider.y);
                float share=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.20f,.02f,lead));
                // The longer layered train needs more room around its shin.
                divider.x-=divider.y*(fish ? .015f : -.080f)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.23f,lead))*close;
                float landing=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.28f,.54f,Mathf.Min(hipY,otherBody[2].y)));
                close*=Mathf.Lerp(share,1,landing);
            }
            // Rotate loose front locks together around a collar pivot. The
            // back locks never follow a shin swinging past the shoulder.
            var facing=solvedChest*Quaternion.Inverse(chest.rot)*Vector3.back;
            Vector3 heading=Vector3.ProjectOnPlane(q*Vector3.back,Vector3.up).normalized;
            Vector3 origin=(Vector3)proxies[0]+heading*.145f;
            float knee=Mathf.Max(proxies[4].y,proxies[8].y)-hipY;
            float active=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.756f,.90f,hipY));
            float turn=0, liftLocks=0;
            if (!fish)
            {
                float foot=Mathf.Max(proxies[5].y,proxies[9].y)-hipY;
                float phase=.52f*Mathf.InverseLerp(-.34f,.31f,knee)+
                            .48f*Mathf.InverseLerp(-.61f,.54f,foot);
                phase*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.305f,-.075f,knee));
                // Preserve some lift while the returning heel is still above
                // the support foot. This also works when scrubbing a baked clip.
                turn=1.655f*phase*active;
                float split=Mathf.Abs(proxies[5].y-proxies[9].y);
                float fall=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.71f,.815f,hipY))*
                           Mathf.SmoothStep(0,1,Mathf.InverseLerp(.0f,.021f,split));
                float pendulum=1.58f*Mathf.Sqrt(Mathf.Clamp01(split/1.26f))*fall;
                turn=Mathf.Max(turn,pendulum*Mathf.SmoothStep(1,0,Mathf.InverseLerp(-.035f,.29f,-facing.y)));
                // Let the lock settle over the dress as the torso finishes dropping.
                float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.70f,.785f,hipY));
                float bent=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.83f,.89f,hipY));
                float upright=Mathf.SmoothStep(1,0,Mathf.InverseLerp(-.045f,.20f,-facing.y));
                float catchAngle=FrontLockCatch(split,heading,out float loading);
                // On a deep forward lunge the feet trail the pelvis. Keep
                // that load out of the arc for a heel returning from a kick.
                Vector3 centreFeet=.5f*(Vector3)(proxies[5]+proxies[9]);
                float reachBack=Vector3.Dot((Vector3)proxies[2]-centreFeet,heading);
                float lunge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.065f,.182f,reachBack));
                // Let the front hair skim a raised hem when the torso leans
                // into a lunge or the pelvis rolls across the floor.
                liftLocks=.038f*Mathf.Max(lunge,Mathf.SmoothStep(1,0,Mathf.InverseLerp(.68f,.78f,hipY)));
                // Share support through the change of pose. Taking the larger
                // weight alone opens a notch while both weights are fading.
                float hold=Mathf.Lerp(Mathf.Max(bent,upright),Mathf.Clamp01(bent+upright),loading);
                // Follow the support foot as the heel comes down. Blend
                // the two support angles over a finite band, so the loose
                // end does not stop and reaccelerate at their crossover.
                float follow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.045f,-reachBack));
                float recover=catchAngle*settle*hold*
                              Mathf.SmoothStep(1,0,Mathf.InverseLerp(Mathf.Lerp(.21f,.06f,follow)+.045f*loading,
                                  Mathf.Lerp(.49f,.67f,follow)+.005f*loading,split));
                float target=recover*(1-lunge);
                const float span=.375f;
                float join=Mathf.Clamp(span-Mathf.Abs(turn-target),0,Mathf.Min(turn,target));
                turn=Mathf.Max(turn,target)+(.25f/span)*join*join*follow*settle;
                // Maintain clearance in guard before the opening shin and
                // the ankle have enough separation to drive the swing.
                float stance=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.842f,.865f,hipY))*
                             Mathf.SmoothStep(1,0,Mathf.InverseLerp(.03f,.10f,split));
                float guard=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.032f,.068f,Mathf.Abs(proxies[13].y-proxies[16].y)))*
                            Mathf.SmoothStep(1,0,Mathf.InverseLerp(.15f,.2f,proxies[5].y));
                stance*=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.87f,.89f,hipY));
                turn=Mathf.Max(turn,Mathf.Min(turn+.103f,.264f)*stance*guard*(1-lunge));
                float splay=Vector3.Dot((Vector3)proxies[5]-(Vector3)proxies[9],Vector3.Cross(heading,Vector3.up));
                float opening=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.300f,.337f,splay))*
                              Mathf.SmoothStep(0,1,Mathf.InverseLerp(.862f,.872f,hipY))*
                              Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.084f,-.018f,reachBack))*
                              Mathf.SmoothStep(1,0,Mathf.InverseLerp(.46f,.568f,split))*
                              Mathf.SmoothStep(0,1,Mathf.InverseLerp(.005f,.05f,proxies[9].y-proxies[5].y));
                float swing=.264f+1.47f*split;
                turn+=Mathf.Clamp(swing-turn,-.055f,.18f)*opening*guard*(1-lunge);
                // Keep the opening lock on the heel arc as the guard lets go.
                turn=Mathf.Max(turn,stance*guard*(1-lunge)*swing);
                float coast=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.018f,.366f,split))*
                            Mathf.SmoothStep(1,0,Mathf.InverseLerp(.38f,.566f,split))*
                            follow*
                            Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.04f,.03f,facing.y));
                // Only the returning heel carries the lock over the support foot.
                turn+=.048f*coast*Mathf.SmoothStep(1,0,Mathf.InverseLerp(.38f,.61f,splay));
                // A bent torso carries the front locks forward. Give the
                // whole strand room to clear the narrow edge of the sash.
                float lean=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.47f,-facing.y));
                float tuck=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.718f,.749f,hipY));
                turn=Mathf.Max(turn,.324f*lean*lunge*settle*tuck);
            }
            // The raised guard and backward lean lift the lock as a unit.
            // Spread the lower curtain before it reaches the dress.
            lockArc=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.03f,.23f,facing.y))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.10f,1.31f,turn))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.075f,.215f,proxies[13].y-proxies[16].y));
            // Keep a small amount of spread while the torso comes upright.
            lockArc+=.041f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.7f,.78f,turn))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.03f,.208f,facing.y))*
                     Mathf.SmoothStep(1,0,Mathf.InverseLerp(.92f,1.06f,turn));
            EaseHairTurn(facing,heading,ref origin,ref turn);
            strand=new Vector4(facing.x,facing.y,facing.z,turn);
            anchor=new Vector4(origin.x,origin.y-.025f,origin.z,fish ? 0 : active);
            // Use a narrower soft contact band when both skirts are already
            // compressed. Keep the hard body constraint on every iteration.
            float raised=active*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.21f,.01f,knee));
            // Leave a soft buffer at the waistband even at full support.
            // Airborne legs keep their full margin away from the other skirt.
            float supported=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.20f,.47f,
                Mathf.Min(proxies[5].y,proxies[9].y)));
            free=Mathf.Max(.70f*close,supported*Mathf.Max(.80f*free,.65f*raised));
            tuning=new Vector4(free,close,heading.x,heading.z);
            // At double support, spread the waistband as a unit before
            // capsule contact. Release it as the foot or knee rises.
            float slack=fish?0:.076f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.81f,.854f,hipY))*
                Mathf.SmoothStep(1,0,Mathf.InverseLerp(-.21f,-.10f,knee))*
                Mathf.SmoothStep(1,0,Mathf.InverseLerp(.15f,.25f,Mathf.Max(proxies[5].y,proxies[9].y)));
            float high=fish?1:active*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.055f,.09f,knee));
            // Split clearance towards the lining only when the pelvis is low.
            float pressure=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.82f,.854f,hipY));
            // The thigh needs a narrow band when the pelvis is compressed.
            // Keep the original hard contact and let the soft zone yield.
            float fallZone=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.54f,.695f,hipY));
            float compressed=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.785f,.817f,hipY));
            contactBand=fish || otherBody==null ? .032f :
                Mathf.Lerp(.032f,Mathf.Lerp(.007f,.044f,fallZone),compressed);
            float cut=1+pressure;
            if(fish)
            {
                // The short skirt opens on double support. Reserve the
                // contact plane until one hip starts rolling to the floor.
                float heel=Mathf.Max(proxies[5].y,proxies[9].y);
                float stance=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,.83f,hipY))*
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(.14f,.20f,heel));
                float roll=otherBody==null ? 0 :
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(.64f,.76f,Mathf.Min(hipY,otherBody[2].y)))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.24f,.34f,hipY))*
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(.34f,.56f,heel));
                cut=-Mathf.Max(stance,roll);
            }
            beltFit=new Vector4(cut,slack,high,liftLocks);
            if (!surfaceReady) dressSurface.Read(this);
            if(!fish)
            {
                // During free motion let the lifted leg drive the dress.
                // Blend to the collision profile on contact or double support.
                float load=otherBody==null ? 0 :
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.23f,1.55f,Mathf.Abs(otherBody[2].x-proxies[2].x)));
                dressSurface.FitPleats(hipY,Mathf.Max(load,slack/.076f),proxies[0].y-hipY,close);
            }
            dressSurface.FitHair(turn);
            otherShell = rival?.dressSurface.shell;
            var front=q*Vector3.back;
            var up=q*Vector3.up;
            SkinnedMeshRenderer previous=null;
            float kind=0;
            foreach (var t in contacts)
            {
                // Adjacent slots of one renderer share the same pose and
                // uniform layout. Reuse it only within this application.
                if (!ReferenceEquals(previous,t.skin) || kind!=t.layer.x)
                {
                    previous=t.skin;
                    kind=t.layer.x;
                    // Merge renderer-level head lighting and preserve the existing floor uniform.
                    t.skin.GetPropertyBlock(contactBlock);
                    contactBlock.SetVector(HeadId, contactHead);
                    contactBlock.SetVector(FrontId, front);
                    contactBlock.SetVector(UpId, up);
                    contactBlock.SetVectorArray(BodyId,proxies);
                    contactBlock.SetVector(LeftKneeId,proxies[4]);
                    contactBlock.SetVector(RightKneeId,proxies[8]);
                    contactBlock.SetVector(DividerId,divider);
                    contactBlock.SetVector(TuningId,tuning);
                    if (otherBody != null) contactBlock.SetVectorArray(RivalId,otherBody);
                    if(t.layer.x==1)
                    {
                        contactBlock.SetVector(BeltId,new Vector4(beltFit.x,beltFit.y,beltFit.z,contactBand));
                        dressSurface.Apply(contactBlock);
                    }
                    else if (t.layer.x==2)
                    {
                        contactBlock.SetVector(BeltId,new Vector4(lockArc,hairBend,0,beltFit.w));
                        dressSurface.Hair(contactBlock);
                        contactBlock.SetVector(StrandId,strand);
                        contactBlock.SetVector(PivotId,anchor);
                        if (otherShell != null) contactBlock.SetVectorArray(OtherShellId, otherShell);
                    }
                }
                contactBlock.SetVector(ContactId, t.layer);
                if (t.slot < 0) t.skin.SetPropertyBlock(contactBlock);
                else t.skin.SetPropertyBlock(contactBlock, t.slot);
            }
        }

        internal void ClearSurfaceContacts()
        {
            if (contacts == null) return;
            foreach (var t in contacts)
            {
                if (!t.skin) continue;
                if (t.slot >= 0) t.skin.SetPropertyBlock(null,t.slot);
                else
                {
                    t.skin.GetPropertyBlock(contactBlock);
                    contactBlock.SetVector(ContactId,Vector4.zero);
                    t.skin.SetPropertyBlock(contactBlock);
                }
            }
        }

        // The CPU mirror is for validation of BakeMesh positions in world metres.
        // SyncSurfaceContacts must have run on the same pose.
        static Vector3 PushSurface(Vector3 p, Vector4 a, Vector4 b, float gap, float band=0)
        {
            float limit = (a.w>b.w?a.w:b.w)+gap+band;
            if (p.y > a.y+limit && p.y > b.y+limit || p.y < a.y-limit && p.y < b.y-limit ||
                p.x > a.x+limit && p.x > b.x+limit || p.x < a.x-limit && p.x < b.x-limit ||
                p.z > a.z+limit && p.z > b.z+limit || p.z < a.z-limit && p.z < b.z-limit) return p;
            Vector3 start = a, axis = (Vector3)b - start;
            float t = Mathf.Clamp01(Vector3.Dot(p - start, axis) / Mathf.Max(Vector3.Dot(axis,axis), 1e-8f));
            Vector3 delta = p - (start + t * axis);
            float r = Mathf.LerpUnclamped(a.w, b.w, t) + gap;
            float d2 = Vector3.Dot(delta,delta);
            if (d2 >= (r+band)*(r+band)) return p;
            float d = Mathf.Sqrt(Mathf.Max(1e-10f, d2));
            var radial = d2 < 1e-10f ? Vector3.right : delta/d;
            // Smooth monotone compression preserves spacing between vertices
            // inside the contact band. A hard projection collapses whole folds.
            float depth=r+band-d;
            return p + radial * (band>0 ? depth*depth/(band+depth) : depth);
        }

        static Vector3 PushBody(Vector3 p, Vector4[] body, bool hairMask, float gap,float band=0)
        {
            if (hairMask) p = PushSurface(p, body[0], body[1], gap,band);
            p = PushSurface(p, body[1], body[2], gap,band);
            p = PushSurface(p, body[11], body[12], gap,band);
            p = PushSurface(p, body[12], body[13], gap,band);
            p = PushSurface(p, body[14], body[15], gap,band);
            p = PushSurface(p, body[15], body[16], gap,band);
            p = PushSurface(p, body[3], body[4], gap,band);
            p = PushSurface(p, body[4], body[5], gap,band);
            p = PushSurface(p, body[5], body[6], gap,band);
            p = PushSurface(p, body[7], body[8], gap,band);
            p = PushSurface(p, body[8], body[9], gap,band);
            p = PushSurface(p, body[9], body[10], gap,band);
            return p;
        }

        // A leg raised past the waist can carry the front hem well beyond
        // the round skirt proxy. Keep loose strands on the upper side of
        // this moving fold, fading across its width and back towards the hip.
        static float OverKnee(Vector3 p,Vector3 hip,Vector3 knee,Vector3 ankle)
        {
            float active=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.26f,-.04f,knee.y-hip.y));
            if (active<=0) return 0;
            Vector2 axis=new(knee.x-hip.x,knee.z-hip.z);
            Vector2 d=new(p.x-hip.x,p.z-hip.z);
            float u=Mathf.Clamp01(Vector2.Dot(d,axis)/Mathf.Max(.0001f,axis.sqrMagnitude));
            var nearest=Vector3.LerpUnclamped(hip,knee,u);
            float high=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.0f,.15f,ankle.y-knee.y))*
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.12f,.06f,ankle.y-hip.y));
            float weight=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.24f+.15f*high,.52f+.11f*high,(d-axis*u).magnitude));
            float top=nearest.y+.138f+.06f*high+Mathf.Clamp(ankle.y-knee.y,0,.25f)*u*.42f;
            // A steeply bent thigh has no stable horizontal direction.
            // Fade before the projected axis can flip from front to back.
            float reach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.018f,.116f,axis.magnitude));
            float dy=top-p.y;
            float lift=.5f*(dy+Mathf.Sqrt(dy*dy+.0025f));
            return active*weight*reach*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.108f,.60f-.18f*high,u))*lift;
        }

        public Vector3 CorrectSurface(Vector3 p, Vector4 layer, Vector4 coord=default)
        {
            if (layer.x < .5f) return p;
            bool hairMask = layer.x == 2;
            Vector3 original=p;
            if (layer.x==1 && coord.w>0) p = dressSurface.Evaluate(p,layer,coord,beltFit);
            if (layer.x==1 && beltFit.y>0)
            {
                Vector3 arm=p-(Vector3)proxies[2];
                float influence=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.21f,-.07f,arm.y));
                arm.y=0;
                p+=arm*(beltFit.y*influence);
            }
            if (hairMask)
            {
                if(layer.w>.525f)
                {
                    float Shoulder(Vector3 d)
                    {
                        float r=d.x*d.x+d.z*d.z;
                        return Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.155f,-.028f,d.y))*
                            Mathf.SmoothStep(1,0,Mathf.InverseLerp(.005f,.18f,d.y))*
                            Mathf.SmoothStep(1,0,Mathf.InverseLerp(.045f,.17f,Mathf.Sqrt(r)));
                    }
                    p.y+=.084f*Mathf.Max(Shoulder(p-(Vector3)proxies[11]),Shoulder(p-(Vector3)proxies[14]));
                }
                float fore=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.095f,.108f,Vector3.Dot(p-(Vector3)proxies[1],strand)*(1+.18f*lockArc)));
                float strandDrop=anchor.y-.0195f*hairBend-p.y;
                if (strand.w>0)
                {
                    // Carry the rear lock inside the turning elbow. Fade
                    // through the shoulder so the tips and roots stay free.
                    Vector3 across=new(-tuning.w,0,tuning.z);
                    float depth=strandDrop;
                    float span=Vector3.Dot((Vector3)proxies[1]-p,across);
                    float shoulderSlide=(1-fore)*lockArc*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.17f,.225f,span))*
                        Mathf.SmoothStep(1,0,Mathf.InverseLerp(.06f,.44f,depth))*
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(-0.24f,0.025f,depth));
                    Vector3 delta=p-(Vector3)anchor;
                    if (hairBend>0)
                    {
                        // Weight the collar pivot with its lock to keep the roots fixed.
                        float lag=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.125f,.14f,-delta.y-pivotShift.y));
                        Vector3 axis=Vector3.Cross(hairSpin,p-(Vector3)proxies[1]);
                        p+=lag*(hairShift+axis+.5f*Vector3.Cross(hairSpin,axis));
                        delta=p-(Vector3)anchor+(1-lag)*pivotShift;
                    }
                    Vector3 slide=(across*.128f-new Vector3(tuning.z*.047f,.037f,tuning.w*.047f))*shoulderSlide;
                    p+=slide;
                    delta+=slide;
                    float theta=strand.w*fore*Mathf.SmoothStep(1,0,Mathf.InverseLerp(-.252f,.034f,delta.y-.09f*lockArc));
                    var heading=new Vector3(tuning.z,0,tuning.w);
                    float x=Vector3.Dot(delta,heading);
                    float c=Mathf.Cos(theta), s=Mathf.Sin(theta);
                    p+=heading*((c-1)*x-s*delta.y);
                    p.y+=s*x+(c-1)*delta.y;
                    // Lift the upper lock gradually with the chest before the
                    // rising hem can press a crease through the collar.
                    float brush=fore*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.10f,.23f,strand.y))*
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(.60f,1.28f,strand.w))*
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.105f,.015f,depth))*
                        Mathf.SmoothStep(1,0,Mathf.InverseLerp(.04f,.222f,depth));
                    p+=brush*(Vector3.up*.042f+heading*0.02f);
                }
                // The back curtain trails away from the waist. Spread the
                // contact over the length of the lock instead of lifting a
                // small patch vertically on each of the four rings.
                float trail=(1-fore)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.0f,1.42f,strand.w));
                float sweep=trail*Mathf.SmoothStep(1,0,Mathf.InverseLerp(-.46f,-.01f,p.y-anchor.y));
                p.x-=tuning.z*(.119f+.075f*lockArc)*sweep;
                p.z-=tuning.w*(.119f+.075f*lockArc)*sweep;
                // Release the skinning stretch below the nape before contact.
                // The drop-off keeps both ends of the bundle free.
                var forward=new Vector3(tuning.z,0,tuning.w);
                var sideAxis=new Vector3(-tuning.w,0,tuning.z);
                var rel=p-(Vector3)proxies[0];
                float neck=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.165f,anchor.w))*(1-fore)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.02f,.15f,-Vector3.Dot(rel,forward)))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.23f,-.07f,rel.y))*
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(.085f,.2f,rel.y));
                float y=rel.y+.025f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.1f,.24f,strand.y));
                float settle=Mathf.SmoothStep(1,0,Mathf.InverseLerp(-.07f,.18f,strand.y));
                float alongSide=Vector3.Dot(rel,sideAxis)+.06f*settle;
                // Let the fringe settle ahead of the shoulder as the guard
                // returns. Keep its support independent of the lower locks.
                float fringe=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.25f,strand.w))*settle*
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(.075f,.18f,strandDrop))*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.01f,.1f,Vector3.Dot(rel,forward)))*
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(.035f,.14f,Mathf.Abs(rel.y)));
                p+=fringe*forward*.020f;
                // Ease the lengthwise shear as well as the lateral spread.
                float alongBack=Vector3.Dot(rel,forward)+.155f;
                p-=forward*(neck*.34f*alongBack/(1+5f*Mathf.Abs(alongBack)));
                p.y-=neck*0.39f*y/(1+5f*Mathf.Abs(y));
                p-=sideAxis*(neck*(.32f+.17f*settle)*alongSide/(1+5f*Mathf.Abs(alongSide)));
                var shell=dressSurface.HairShell;
                // Slide the tips up a lifted fold before projecting outwards.
                // This avoids changing sides abruptly when a high kick passes.
                Vector3 pivot = shell[0], up = ((Vector3)proxies[0]-pivot).normalized;
                for (int j=0;j<4;j++)
                {
                    var a=shell[j]; var b=shell[j+1];
                    float cover=Mathf.Clamp01((.12f-Vector3.Dot(p-pivot,up))/.26f);
                    Vector3 centre=(Vector3)(a+b)*.5f;
                    float fall=Mathf.Clamp01(((a.w+b.w)*.5f+.09f-(p-centre).magnitude)/.11f);
                    p+=up*(cover*fall*(.067f+beltFit.w-.054f*trail));
                    p=PushSurface(p,a,b,.012f,.024f);
                }
                if (otherShell != null)
                    for (int j=0;j<4;j++)
                        p=PushSurface(p,otherShell[j],otherShell[j+1],.008f,.035f);
                float stand=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.40f,proxies[0].y-proxies[2].y));
                // When a low sweep spreads the hem across the stage, let
                // loose hair rest on the cloth instead of falling through it.
                Vector3 hip=proxies[2];
                float low=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.23f,.46f,hip.y));
                float near=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.22f,.53f,
                    new Vector2(p.x-hip.x,p.z-hip.z).magnitude));
                p.y+=stand*low*near*Mathf.Max(0,hip.y+.185f-p.y);
                float clearance=Mathf.Lerp(1,fore,anchor.w)*Mathf.SmoothStep(1,.15f,Mathf.InverseLerp(.6f,1.28f,strand.w));
                float folded=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.37f,-strand.y));
                clearance*=1+.50f*folded*fore;
                p.y+=stand*clearance*Mathf.Max(OverKnee(p,proxies[3],proxies[4],proxies[5]),
                                    OverKnee(p,proxies[7],proxies[8],proxies[9]));
            }
            float h = p.y - layer.z;
            float k = Mathf.Max(0, .034f-h);
            float lift = k*k/(.034f+k);
            Vector3 radial = p - (hairMask ? contactHead : (Vector3)proxies[2]);
            radial.y = 0;
            p += radial * (layer.w * Mathf.Min(.18f, lift) / Mathf.Sqrt(.005f + radial.sqrMagnitude));
            p.y += lift;
            if (otherBody != null && layer.x==1)
            {
                float belt = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.06f,.21f,proxies[2].y-p.y));
                // Both the standing and fallen contacts must keep the lace
                // outside the lining. A hard clamp in reverse order folds the
                // entire apron through the slip at the start of a knockdown.
                float depth = (p.x-divider.x)*divider.y + .037f-layer.y;
                float extent=Mathf.Max(0,depth+.020f);
                depth=extent*extent/(extent+.020f);
                float fold = Mathf.Min(.29f,Mathf.Max(0,depth)) * divider.z * belt;
                p.x -= fold * divider.y;
                p.z += .46f * fold * Mathf.Clamp((p.z-proxies[2].z)*7,-1,1);
            }
            if (layer.x==1 && otherBody!=null && tuning.y>0)
            {
                float side=divider.y;
                float width=.036f;
                float depth=(p.x-divider.x)*side+.036f-layer.y;
                float t=Mathf.Max(0,depth+width);
                float freedom=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.88f,coord.y));
                float amount=t*t/(t+width)*tuning.y*freedom;
                p.x-=amount*side;
                p.z+=.32f*amount*Mathf.Clamp((p.z-proxies[2].z)*6,-1,1);
            }
            float freeCloth=layer.x==1?tuning.x:0;
            if(layer.y<.005f)freeCloth=Mathf.Min(1,freeCloth*1.18f);
            float band=(layer.x==1?contactBand:layer.x==3?.024f:.032f)*(1-freeCloth);
            // Leave a soft margin on the side panel while a bent arm
            // compresses the outer skirt. Keep both contact passes continuous.
            float cushion=layer.x!=1?0:layer.y>.010f && layer.y<.014f?dressSurface.SideMargin:
                layer.y>.018f && layer.y<.022f?dressSurface.ApronMargin:0;
            float firstBand=Mathf.Max(0,band+cushion),nextBand=Mathf.Max(0,cushion);
            float gap=layer.x==1?Mathf.Lerp(.004f+.001f*beltFit.z,.001f,freeCloth)+cushion:layer.y;
            // Resolve overlaps (e.g. a bent knee against the chest). Most vertices exit on the first pass.
            for (int i = 0; i < 5; ++i)
            {
                Vector3 start = p;
                // The first three iterations share space with the opponent.
                // Prioritise the wearer's own limbs if both volumes overlap.
                if (i < 3 && otherBody != null && Mathf.Abs(p.x-otherBody[2].x) < 1.18f)
                    p = PushBody(p,otherBody,true,layer.y+.003f,i==0?.021f:0);
                p = PushBody(p,proxies,hairMask,gap,i==0?firstBand:nextBand);
                p.y = Mathf.Max(p.y,layer.z);
                if ((p-start).sqrMagnitude < 1e-9f) break;
            }
            // The imported negative weight pins the seam to the same skin
            // transform across the corset, sash and skirt.
            return coord.w<0 ? Vector3.LerpUnclamped(p,original,-coord.w*.96f) : p;
        }
    }
}
