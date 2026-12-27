using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cd.Duel;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;

namespace Cd.Combat.Tests
{
    public sealed class ClothDynamicsTests
    {
        static readonly string[] ProbeNames =
        {
            "Skirt_C00_R11", "Skirt_C03_R08", "Skirt_C04_R13", "Skirt_C08_R13",
            "Skirt_C12_R13", "apron_C02_R04", "backHair_1_5.L", "backHair_1_5.R",
            "backHair_21_6.L", "backHair_21_6.R", "sideHair_5_4.L", "sideHair_5_4.R"
        };

        sealed class Performer : System.IDisposable
        {
            readonly GameObject root;
            public readonly Transform model;
            public readonly Transform[] probes;
            public Performer(bool fish)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    $"Assets/EFStudio/{(fish ? "BigFish07" : "Cloude07")}.prefab");
                Assert.IsNotNull(prefab);
                root = new GameObject("Cloth test placement");
                model = Object.Instantiate(prefab,root.transform).transform;
                var parts = model.GetComponentsInChildren<Transform>(true);
                probes = ProbeNames.Select(n => parts.First(t => t.name == n)).ToArray();
            }

            public void Display(FighterMotion motion, FighterSnapshot fighter, int tick)
            {
                root.transform.position = new Vector3((float)fighter.X, (float)fighter.Y, 0);
                motion.Apply(fighter,tick,false,0,false,fighter.ActionFrame);
            }

            public void Dispose() => Object.DestroyImmediate(root);
        }

        sealed class Pose
        {
            readonly Vector3[] positions;
            readonly Quaternion[] rotations;
            public Pose(Transform[] probes)
            {
                positions = probes.Select(t => t.position).ToArray();
                rotations = probes.Select(t => t.rotation).ToArray();
            }

            public float Travel(Transform[] probes) =>
                probes.Select((t,i) => Vector3.Distance(positions[i],t.position)).Max();

            public void Check(Transform[] probes, string where)
            {
                for (int i=0; i<probes.Length; ++i)
                {
                    float d = Vector3.Distance(positions[i],probes[i].position);
                    float angle = Quaternion.Angle(rotations[i],probes[i].rotation);
                    if (!(d < .00025f && angle < .15f))
                        Assert.Fail($"{where} {probes[i].name} drift {1000*d:F4} mm, {angle:F3} degrees");
                }
            }
        }

        [TestCase(false,"B02")]
        [TestCase(true,"B02")]
        [TestCase(false,"B03")]
        [TestCase(true,"B03")]
        [TestCase(false,"H07")]
        [TestCase(true,"H07")]
        public void HighKicksAndKnockdownCanBeScrubbedInAnyOrder(bool fish,string id)
        {
            using var player = new Performer(fish);
            var rig = new SheetRig(player.model,fish);
            var sheet = MotionSheets.Get(id);
            int count = sheet.Frames - sheet.First + 1;
            var expected = new Pose[count];
            float travel = 0;
            for (int i=0; i<count; ++i)
            {
                rig.Preview(sheet,0,sheet.First+i);
                expected[i] = new Pose(player.probes);
                travel = Mathf.Max(travel,expected[0].Travel(player.probes));
            }
            Assert.Greater(travel,.04f,"No visible change in the sampled bones");
            // Mix a different clip, an in-place evaluation and a fractional
            // sample into the history before revisiting every integer frame.
            rig.Preview(MotionSheets.Get("M01"),0,12);
            rig.InPlace(sheet,0,sheet.First+.5f);
            var random = new System.Random(1226);
            foreach (int i in Enumerable.Range(0,count).OrderBy(_ => random.Next()))
            {
                int frame = sheet.First+i;
                for (int repaint=0; repaint<2; ++repaint)
                {
                    rig.Preview(sheet,0,frame);
                    expected[i].Check(player.probes,$"{id} frame {frame}, repaint {repaint}");
                }
            }
        }

        [TestCase("C07")]
        [TestCase("C19")]
        public void PairContactDoesNotAccumulateOnRepeatedResolution(string id)
        {
            using var a = new Performer(false);
            using var b = new Performer(true);
            var left = new SheetRig(a.model,false);
            var right = new SheetRig(b.model,true);
            var both = a.probes.Concat(b.probes).ToArray();
            var sheet = MotionSheets.Get(id);
            var contacts = sheet.keys.Where(k => k.stop > 0).ToArray();
            Assert.IsNotEmpty(contacts);
            foreach (var key in contacts)
            {
                void Display()
                {
                    left.Preview(sheet,0,key.frame);
                    right.Preview(sheet,1,key.frame);
                    SheetRig.ResolvePair(left,right);
                }
                Display();
                var expected = new Pose(both);
                for (int i=0; i<6; ++i)
                {
                    SheetRig.ResolvePair(left,right);
                    expected.Check(both,$"{id} F{key.frame} resolve {i}");
                }
                Display();
                expected.Check(both,$"{id} F{key.frame} redraw");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LiveHitStopAndPauseFreezeBothPerformers(bool fishFirst)
        {
            using var a = new Performer(fishFirst);
            using var b = new Performer(!fishFirst);
            var one = new FighterMotion(a.model,fishFirst,pairedUpdate:true);
            var two = new FighterMotion(b.model,!fishFirst,pairedUpdate:true);
            var both = a.probes.Concat(b.probes).ToArray();
            var battle = new MatchController();
            battle.StartMatch(MatchRules.LocalDuel);
            void Display()
            {
                var state = battle.Snapshot;
                a.Display(one,state.Player,state.Frame);
                b.Display(two,state.Rival,state.Frame);
                one.ResolvePair(two);
            }
            Display();
            for (int i=0; i<20; ++i)
            {
                battle.Tick(new InputFrame {Right=true},new InputFrame {Left=true});
                Display();
            }
            for (int i=0; i<20 && battle.Snapshot.Rival.State!=FighterStateType.HitStun; ++i)
            {
                battle.Tick(new InputFrame {RoundhousePressed=i==0},default);
                Display();
            }
            Assert.AreEqual(FighterStateType.HitStun,battle.Snapshot.Rival.State);
            Assert.AreEqual(MoveId.Roundhouse,battle.Snapshot.Player.Move);
            var held = new Pose(both);
            for (int i=0; i<Strike.Get(MoveId.Roundhouse).HitStopTicks(false); ++i)
            {
                battle.TickHitStop();
                Display();
                held.Check(both,$"hit stop {i}");
            }
            battle.Pause();
            for (int i=0; i<4; ++i)
            {
                battle.Tick(default,default);
                Display();
                held.Check(both,$"pause {i}");
            }
            battle.Resume();
            for (int i=0; i<5; ++i)
            {
                battle.Tick(default,default);
                Display();
            }
            Assert.Greater(held.Travel(both),.01f,"The cloth remained frozen after resume");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheFallenSkirtCoversTheKneesAndHasAConnectedHem(bool fish)
        {
            using var performer = new Performer(fish);
            var rig = new SheetRig(performer.model,fish);
            var sheet = MotionSheets.Get("H07");
            rig.Preview(sheet,0,sheet.Frames);
            var block = new MaterialPropertyBlock();
            var bodies = performer.model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int layers = 0;
            foreach (var skin in bodies)
            for (int slot=0;slot<skin.sharedMaterials.Length;slot++)
            {
                if (rig.SurfaceLayer(skin,slot).x != 1) continue;
                var mesh = skin.sharedMesh;
                var attribute = UnityEngine.Rendering.VertexAttribute.TexCoord4;
                Assert.IsTrue(mesh.HasVertexAttribute(attribute),skin.name);
                Assert.AreEqual(4,mesh.GetVertexAttributeDimension(attribute),skin.name);
                layers++;
                if (fish) skin.GetPropertyBlock(block,slot);
                else skin.GetPropertyBlock(block);
                var grid = block.GetVectorArray("_DuelRing");
                Assert.AreEqual(80,grid.Length);
                float knee = Mathf.Max(block.GetVector("_DuelKneeL").y,block.GetVector("_DuelKneeR").y);
                Assert.Greater(grid.Skip(32).Max(v=>v.y),knee+.02f,"Knee protrudes above both lower rings");
                for (int j=0;j<16;j++)
                {
                    Vector3 a=grid[64+j], b=grid[64+(j+1)%16];
                    Assert.Greater(a.y,0,"Hem below the stage");
                    Assert.Less(Vector3.Distance(a,b),.30f,"Separated hem panels");
                }
            }
            Assert.GreaterOrEqual(layers,fish ? 2 : 5);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PairedPreviewMatchesIndependentExportSampling(bool reversed)
        {
            using var a = new Performer(false);
            using var b = new Performer(true);
            var left = new SheetRig(a.model,false);
            var right = new SheetRig(b.model,true);
            var both = a.probes.Concat(b.probes).ToArray();
            var sheet = MotionSheets.Get("C07");
            int role = reversed ? 1 : 0;
            foreach (float frame in new[]{33f,39f,36.5f,22f})
            {
                left.Preview(sheet,role,frame);
                right.Preview(sheet,1-role,frame);
                SheetRig.ResolvePair(left,right);
                var reference = new Pose(both);
                SheetRig.PreviewPair(left,right,sheet,role,frame);
                reference.Check(both,$"Paired sample {frame}");
            }
        }

        [Test]
        public void CorsetAndSashStayAttachedDuringCloseKnockdown()
        {
            using var player = new Performer(false);
            using var other = new Performer(true);
            var rig = new SheetRig(player.model,false);
            var foe = new SheetRig(other.model,true);
            var skins = player.model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var sash = skins.First(t=>t.name.StartsWith("05C ",System.StringComparison.Ordinal));
            var belt = skins.First(t=>t.name.StartsWith("05A ",System.StringComparison.Ordinal));
            Vector3[] Rest(SkinnedMeshRenderer skin) =>
                skin.sharedMesh.vertices.Select(v=>skin.localToWorldMatrix.MultiplyPoint3x4(v)).ToArray();
            var a=Rest(sash);
            var b=Rest(belt);
            var seams=new List<(int,int)>();
            for(int i=0;i<a.Length;i+=7)
            {
                if(a[i].y<.97f) continue;
                float best=.012f*.012f;
                int match=-1;
                for(int j=0;j<b.Length;j++)
                {
                    float d=(a[i]-b[j]).sqrMagnitude;
                    if(d<best){best=d;match=j;}
                }
                if(match>=0) seams.Add((i,match));
            }
            Assert.Greater(seams.Count,50);
            SheetRig.PreviewPair(rig,foe,MotionSheets.Get("C07"),0,39);
            var mesh=new Mesh();
            try
            {
                Vector3[] Sample(SkinnedMeshRenderer skin)
                {
                    skin.BakeMesh(mesh);
                    var uv=new List<Vector4>();
                    skin.sharedMesh.GetUVs(4,uv);
                    var p=mesh.vertices;
                    Assert.AreEqual(p.Length,uv.Count);
                    Assert.IsTrue(uv.Any(c=>c.w<-.5f));
                    var layer=rig.SurfaceLayer(skin,0);
                    var matrix=skin.localToWorldMatrix;
                    for(int i=0;i<p.Length;i++)
                        p[i]=rig.CorrectSurface(matrix.MultiplyPoint3x4(p[i]*.01f),layer,uv[i]);
                    return p;
                }
                var left=Sample(sash);
                var right=Sample(belt);
                foreach(var (i,j) in seams)
                    Assert.Less(Vector3.Distance(left[i],right[j]),.024f,$"C07 F39 sash seam {i}");
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void KickRecoveryBoundsTheStretchOfLooseHair() => CheckLocks(1);

        [TestCase(2)]
        [TestCase(4)]
        public void TurningLocksRemainContinuousBetweenSamples(int subdivisions) => CheckLocks(subdivisions);

        static void CheckLocks(int subdivisions)
        {
            using var player = new Performer(false);
            var rig = new SheetRig(player.model,false);
            var hair = player.model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .First(t => t.name.StartsWith("02M ",System.StringComparison.Ordinal));
            var layer = rig.SurfaceLayer(hair,0);
            Assert.AreEqual(2,layer.x);
            var mesh = hair.sharedMesh;
            var rest = mesh.vertices;
            var triangles = mesh.GetIndices(0);
            for (int i=0;i<rest.Length;i++) rest[i]=hair.localToWorldMatrix.MultiplyPoint3x4(rest[i]);
            bool tips = subdivisions == 1;
            bool InBand(float height) => tips ? height <= 1.10f : height > 1.10f && height <= 1.42f;
            var ids = triangles.Distinct().Where(i => InBand(rest[i].y)).ToArray();
            Assert.Greater(ids.Length,1000);
            var baked = new Mesh();
            try
            {
                var kick = MotionSheets.Get("B02");
                var corrected = new Vector3[rest.Length];
                var previous = new Vector3[rest.Length];
                var hinges = new List<(int a,int b,int c,int d,float bend)>();
                var seam = new Dictionary<(int,int),int>();
                var edges = new List<(int a,int b,float length)>();
                var used = new HashSet<int>(ids);
                static float Bend(Vector3[] p,int a,int b,int c,int d,float height)
                {
                    Vector3 axis=p[b]-p[a];
                    Vector3 u=Vector3.Cross(axis,p[c]-p[a]),v=Vector3.Cross(p[d]-p[a],axis);
                    if (axis.sqrMagnitude<1e-10f || Mathf.Min(u.sqrMagnitude,v.sqrMagnitude) < height*height*axis.sqrMagnitude)
                        return -1;
                    return Vector3.Angle(u,v);
                }
                for(int i=0;i<triangles.Length;i++)
                {
                    int t=3*(i/3);
                    int a=triangles[i],b=triangles[t+(i+1)%3],c=triangles[t+(i+2)%3];
                    if (!InBand(Mathf.Max(rest[a].y,rest[b].y))) continue;
                    float length=Vector3.Distance(rest[a],rest[b]);
                    if (length<.002f) continue;
                    var edge=(Mathf.Min(a,b),Mathf.Max(a,b));
                    if (!seam.TryGetValue(edge,out int d))
                    {
                        seam[edge]=c;
                        edges.Add((a,b,length));
                        used.Add(a); used.Add(b);
                        continue;
                    }
                    float bend=Bend(rest,a,b,c,d,.0006f);
                    if (c!=d && bend>=0 && bend<=45)
                    {
                        hinges.Add((a,b,c,d,bend));
                        used.Add(c); used.Add(d);
                    }
                }
                Assert.Greater(hinges.Count,500);
                float lastStep=float.PositiveInfinity;
                var priorStep = new Vector3[rest.Length];
                var samples = used.ToArray();
                int start = kick.First * subdivisions;
                int end = kick.Frames * subdivisions;
                for (int tick = start; tick <= end; ++tick)
                {
                    float f = (float)tick / subdivisions;
                    rig.Preview(kick,0,f);
                    hair.BakeMesh(baked);
                    var positions = baked.vertices;
                    var matrix = hair.localToWorldMatrix;
                    // BakeMesh returns centimetres for these imported rigs.
                    // The adjacent face of a hinge can extend outside the selected band.
                    foreach (int i in samples)
                        corrected[i]=rig.CorrectSurface(matrix.MultiplyPoint3x4(positions[i]*.01f),layer);
                    float peak = 0;
                    foreach (var (a,b,length) in edges)
                    {
                        float actual=Vector3.Distance(corrected[a],corrected[b]);
                        peak=Mathf.Max(peak,actual/length);
                        if (actual>length*1.5f && actual-length>.002f)
                            Assert.Fail($"B02 F{f} overstretched hair edge {a}-{b}");
                    }
                    if (tips && f>=18 && f<=27) Assert.That(peak,Is.InRange(.9f,1.50f),$"B02 F{f} tip stretch");
                    float step=0,maxBend=0,change=0;
                    foreach (int i in ids)
                    {
                        Vector3 displacement=corrected[i]-previous[i];
                        step=Mathf.Max(step,displacement.magnitude);
                        change=Mathf.Max(change,(displacement-priorStep[i]).magnitude);
                        priorStep[i]=displacement;
                    }
                    foreach (var e in hinges)
                    {
                        float angle=Bend(corrected,e.a,e.b,e.c,e.d,.00015f);
                        if (angle<0) Assert.Fail($"B02 F{f} collapsed hair hinge");
                        maxBend=Mathf.Max(maxBend,angle-e.bend);
                    }
                    Assert.LessOrEqual(maxBend,75,$"B02 F{f} added hair fold in degrees");
                    // Compare the actual world-space travel, including the
                    // reversal, against the previous frame's travel vector.
                    if (!tips && tick >= start+2)
                        Assert.Less(change,.03f,$"B02 F{f} upper lock displacement change in metres at 1/{subdivisions} frame");
                    if(tips && f>=10 && f<=27)
                        Assert.Less(change,f==16?.025f:.030f,$"B02 F{f} tip displacement change in metres");
                    if(tips && f>=28 && f<=32)
                    {
                        Assert.Less(step,.10f,$"B02 F{f} tip travel in metres");
                        Assert.LessOrEqual(step,lastStep+.002f,$"B02 F{f} late acceleration");
                        lastStep=step;
                    }
                    (previous,corrected)=(corrected,previous);
                }
            }
            finally { Object.DestroyImmediate(baked); }
        }

        // Measure only new intersections. Matching positions at UV/material
        // boundaries count as a shared corner, even with different indices.
        static float Crossing(Vector3[] p, int[] tris, int i, int j)
        {
            Vector3 a=p[tris[i]], b=p[tris[i+1]], c=p[tris[i+2]];
            Vector3 d=p[tris[j]], e=p[tris[j+1]], f=p[tris[j+2]];
            Vector3 u=Vector3.Cross(b-a,c-a), v=Vector3.Cross(e-d,f-d);
            Vector3 line=Vector3.Cross(u,v);
            if (line.sqrMagnitude<=1e-7f*u.sqrMagnitude*v.sqrMagnitude) return 0;
            line*=1f/Mathf.Sqrt(line.sqrMagnitude);

            bool Cut(Vector3 r,Vector3 s,Vector3 t,Vector3 origin,Vector3 normal,out float lo,out float hi)
            {
                lo=hi=0;
                float x=Vector3.Dot(r-origin,normal), y=Vector3.Dot(s-origin,normal), z=Vector3.Dot(t-origin,normal);
                float tolerance=.00001f*normal.magnitude;
                if (Mathf.Max(x,Mathf.Max(y,z))<=tolerance || Mathf.Min(x,Mathf.Min(y,z))>=-tolerance) return false;
                if ((x>0)==(y>0)) { (r,t)=(t,r); (x,z)=(z,x); }
                else if ((x>0)==(z>0)) { (r,s)=(s,r); (x,y)=(y,x); }
                float l=Vector3.Dot(line,Vector3.LerpUnclamped(r,s,x/(x-y)));
                float h=Vector3.Dot(line,Vector3.LerpUnclamped(r,t,x/(x-z)));
                lo=Mathf.Min(l,h); hi=Mathf.Max(l,h);
                return true;
            }

            if (!Cut(a,b,c,d,v,out var a0,out var a1) || !Cut(d,e,f,a,u,out var b0,out var b1)) return 0;
            return Mathf.Min(a1,b1)-Mathf.Max(a0,b0);
        }

        [TestCase("C07", 48, "06B ")]
        [TestCase("C07", 48, "07A ")]
        [TestCase("C07", 48, "07C ")]
        [TestCase("C07", 48.25f, "06B ")]
        [TestCase("C07", 48.25f, "07A ")]
        [TestCase("C07", 48.25f, "07C ")]
        [TestCase("C07", 49, "06B ")]
        [TestCase("C07", 49, "07A ")]
        [TestCase("C07", 48.5f, "06B ")]
        [TestCase("C07", 48.5f, "07A ")]
        [TestCase("C07", 48.5f, "07C ")]
        [TestCase("C07", 48.75f, "06B ")]
        [TestCase("C07", 48.75f, "07A ")]
        [TestCase("C07", 48.75f, "07C ")]
        [TestCase("C07", 49, "07C ")]
        [TestCase("M01", 1, "06A ")]
        [TestCase("M01", 1.5f, "06A ")]
        [TestCase("M01", 30, "06A ")]
        [TestCase("M01", 60, "06A ")]
        public void SkirtFoldsRemainSeparated(string id, float frame, string panel)
            => CheckPanels(id,frame,panel,null);

        [TestCase(43)]
        [TestCase(44.5f)]
        [TestCase(46)]
        [TestCase(48)]
        [TestCase(48.25f)]
        [TestCase(48.5f)]
        [TestCase(48.75f)]
        [TestCase(49)]
        public void MainSkirtClearsRufflesDuringLanding(float frame)
            => CheckPanels("C07",frame,"06A ","06B ");

        [TestCase(43)]
        [TestCase(44.5f)]
        [TestCase(45)]
        [TestCase(46)]
        public void SidePanelStaysUnderTheApronDuringContact(float frame)
            => CheckPanels("C07",frame,"07A ","07C ");

        static void CheckPanels(string id,float frame,string panel,string otherPanel)
        {
            using var player=new Performer(false);
            using var other=new Performer(true);
            var rig=new SheetRig(player.model,false);
            var skins=player.model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            SkinnedMeshRenderer ByName(string prefix)
                => skins.First(t=>t.name.StartsWith(prefix,System.StringComparison.Ordinal));
            var first=ByName(panel);
            var panels=otherPanel==null?new[]{first}:new[]{first,ByName(otherPanel)};
            int boundary=first.sharedMesh.triangles.Length;
            int count=panels.Sum(t=>t.sharedMesh.vertexCount);
            var rest=new Vector3[count];
            var p=new Vector3[count];
            var indices=new List<int>();
            int start=0;
            foreach (var skin in panels)
            {
                var mesh=skin.sharedMesh;
                var vertices=mesh.vertices;
                var mat=skin.localToWorldMatrix;
                for(int i=0;i<vertices.Length;i++)rest[start+i]=mat.MultiplyPoint3x4(vertices[i]);
                foreach (int i in mesh.triangles)indices.Add(i+start);
                start+=vertices.Length;
            }
            var tris=indices.ToArray();
            var sheet=MotionSheets.Get(id);
            if (sheet.Actors==2) SheetRig.PreviewPair(rig,new SheetRig(other.model,true),sheet,1,frame);
            else rig.Preview(sheet,0,frame);
            var baked=new Mesh();
            var cage=new List<Vector4>();
            start=0;
            try
            {
                foreach (var skin in panels)
                {
                    skin.sharedMesh.GetUVs(4,cage);
                    skin.BakeMesh(baked);
                    var vertices=baked.vertices;
                    var mat=skin.localToWorldMatrix;
                    var layer=rig.SurfaceLayer(skin,0);
                    Assert.AreEqual(vertices.Length,cage.Count);
                    Assert.AreEqual(1,layer.x);
                    for (int i=0;i<vertices.Length;i++)
                        p[start+i]=rig.CorrectSurface(mat.MultiplyPoint3x4(vertices[i]*.01f),layer,cage[i]);
                    start+=vertices.Length;
                }
            }
            finally { Object.DestroyImmediate(baked); }

            var faces=new List<(int index,Vector3 min,Vector3 max)>();
            for (int i=0;i<tris.Length;i+=3)
            {
                int a=tris[i], b=tris[i+1], c=tris[i+2];
                if ((rest[a].y+rest[b].y+rest[c].y)/3f>.97f) continue;
                faces.Add((i,Vector3.Min(p[a],Vector3.Min(p[b],p[c])),Vector3.Max(p[a],Vector3.Max(p[b],p[c]))));
            }
            Assert.Greater(faces.Count,100);
            faces.Sort((a,b)=>a.min.x.CompareTo(b.min.x));
            bool Shared(int a,int b)
            {
                for (int i=0;i<3;i++)
                for (int j=0;j<3;j++)
                    if ((rest[tris[a+i]]-rest[tris[b+j]]).sqrMagnitude<1e-8f) return true;
                return false;
            }
            // Use the same 0.1 mm tolerance in the bind pose and on screen.
            const float limit=.0001f;
            for (int i=0;i<faces.Count;i++)
            {
                var a=faces[i];
                for (int j=i+1;j<faces.Count;j++)
                {
                    var b=faces[j];
                    if (b.min.x>a.max.x) break;
                    if (otherPanel!=null && (a.index<boundary)==(b.index<boundary)) continue;
                    if (b.min.y>a.max.y || b.max.y<a.min.y || b.min.z>a.max.z || b.max.z<a.min.z) continue;
                    float length=Crossing(p,tris,a.index,b.index);
                    if (length<=limit || Shared(a.index,b.index) || Crossing(rest,tris,a.index,b.index)>limit) continue;
                    Assert.Fail($"{id} F{frame} {panel}{otherPanel}faces {a.index/3} and {b.index/3} crossed by {length*1000:F3} mm");
                }
            }
        }


        [TestCase(false)]
        [TestCase(true)]
        public void KnockdownAndIdleRecomputeTheDrapeOnSeek(bool reverse)
        {
            using var a = new Performer(false);
            using var b = new Performer(true);
            var left = new SheetRig(a.model,false);
            var right = new SheetRig(b.model,true);
            var block = new MaterialPropertyBlock();
            var hit = MotionSheets.Get("C07");
            var receiver = reverse ? a : b;
            var rig = reverse ? left : right;
            var skin = receiver.model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .First(t=>Enumerable.Range(0,t.sharedMaterials.Length).Any(i=>rig.SurfaceLayer(t,i).x==1));
            int slot = Enumerable.Range(0,skin.sharedMaterials.Length).First(i=>rig.SurfaceLayer(skin,i).x==1);
            Vector4 Drape()
            {
                if (reverse) skin.GetPropertyBlock(block);
                else skin.GetPropertyBlock(block,slot);
                return block.GetVector("_DuelDrape");
            }
            SheetRig.PreviewPair(left,right,hit,reverse?1:0,39);
            var close = Drape();
            Assert.Greater(close.y,.8f);
            var normals=block.GetVectorArray("_DuelNormal");
            var firstRing=block.GetVectorArray("_DuelRing");
            if(reverse) Assert.Greater(normals[1].w,.95f);
            SheetRig.PreviewPair(left,right,hit,reverse?1:0,44);
            Drape();
            if(reverse)
            {
                // At floor contact release the top row, but preserve the
                // geometric normal used by both sides of the skirt.
                var down=block.GetVectorArray("_DuelNormal");
                Assert.AreEqual(0f,down[0].w);
                Assert.AreEqual(0f,down[1].w);
                Assert.Greater(((Vector3)down[0]).sqrMagnitude,.99f);
            }
            rig.Preview(MotionSheets.Get("M01"),0,1);
            var idle = Drape();
            Assert.Greater(idle.x,.3f);
            Assert.AreEqual(0f,idle.y);
            SheetRig.PreviewPair(left,right,hit,reverse?1:0,39);
            Assert.Less(Vector4.Distance(close,Drape()),.0001f);
            var replay=block.GetVectorArray("_DuelRing");
            var directions=block.GetVectorArray("_DuelNormal");
            for (int i=0;i<firstRing.Length;i++)
            {
                Assert.Less(Vector4.Distance(replay[i],firstRing[i]),.00001f);
                Assert.Less(Vector4.Distance(directions[i],normals[i]),.00001f);
            }
        }

        [Test]
        public void AStationaryPairReactsToPlacementAndIkDuringHitStop()
        {
            using var a=new Performer(false);
            using var b=new Performer(true);
            var first=new FighterMotion(a.model,false,pairedUpdate:true);
            var second=new FighterMotion(b.model,true,pairedUpdate:true);
            var battle=new MatchController();
            battle.StartMatch(MatchRules.LocalDuel);
            var state=battle.Snapshot;
            var block=new MaterialPropertyBlock();
            var skin=a.model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .First(t=>t.name.StartsWith("06A ",System.StringComparison.Ordinal));
            var knee=b.model.GetComponentsInChildren<Transform>(true).First(t=>t.name=="ひざ.L");
            void Display(float x)
            {
                a.Display(first,state.Player,1);
                b.Display(second,state.Rival.WithPosition(x,0),1);
                first.ResolvePair(second);
                skin.GetPropertyBlock(block);
                var contacts=block.GetVectorArray("_DuelRival");
                Assert.Less(Vector3.Distance(contacts[4],knee.position),.00001f);
            }
            Display(.6f);
            var frozen=new Pose(a.probes.Concat(b.probes).ToArray());
            Display(.6f);
            frozen.Check(a.probes.Concat(b.probes).ToArray(),"Held");
            Display(.44f);
            knee.position+=Vector3.right*.024f;
            Display(.44f);
            first.Reset();
            Display(.6f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CapsuleBinsMatchDirectProjectionAtCellBoundaries(bool fish)
        {
            using var actor=new Performer(fish);
            var rig=new SheetRig(actor.model,fish);
            var type=typeof(SheetRig);
            const BindingFlags find=BindingFlags.NonPublic|BindingFlags.Instance;
            var bins=type.GetMethod("Outside",find);
            var direct=type.GetMethod("PushBody",BindingFlags.NonPublic|BindingFlags.Static);
            var body=(Vector4[])type.GetField("proxies",find).GetValue(rig);
            var random=new System.Random(143);
            foreach (var clip in new[]{("M01",25),("B02",24),("H07",9)})
            {
                rig.Preview(MotionSheets.Get(clip.Item1),0,clip.Item2);
                for(int i=0;i<360;i++)
                {
                    Vector3 point=body[i%body.Length];
                    float Axis()=>(float)(random.NextDouble()-.5)*.24f;
                    point+=new Vector3(Axis(),Axis(),Axis());
                    if(i%3==0) point.y=body[2].y+.05f*random.Next(-12,12);
                    if(i%17==0) point.x=body[2].x+(i%2==0?1.61f:-1.71f);
                    bool neck=i%2==0;
                    float gap=neck?.02f:.038f;
                    float band=neck?(i%4==0?.020f:.0201f):.041f;
                    var expected=(Vector3)direct.Invoke(null,new object[]{point,body,neck,gap,band});
                    var actual=(Vector3)bins.Invoke(rig,new object[]{point,neck,gap,band});
                    Assert.Less(Vector3.Distance(expected,actual),.000001f);
                }
            }
        }

        // Access the internal solver without expanding the production API or
        // depending on contacts from a particular mesh or shader.
        static int Solve(int capacity,string method,params object[] arguments)
        {
            var type = typeof(SheetRig).GetNestedType("ParticleContacts",BindingFlags.NonPublic);
            Assert.IsNotNull(type,"Missing SheetRig.ParticleContacts");
            var target = System.Activator.CreateInstance(type,new object[]{capacity});
            var solve = type.GetMethod(method,BindingFlags.Instance | BindingFlags.Public);
            Assert.IsNotNull(solve,method);
            return (int)solve.Invoke(target,arguments);
        }

        [TestCase(8)]
        [TestCase(32)]
        public void SelfContactsRespectTopologyAndInverseMass(int n)
        {
            // Four isolated overlaps, covering the direct and grid paths.
            var p = Enumerable.Range(0,n).Select(i => new Vector3(i,0,0)).ToArray();
            var r = Enumerable.Repeat(.05f,n).ToArray();
            var w = Enumerable.Repeat(1f,n).ToArray();
            var chains = Enumerable.Range(64,n).ToArray();
            var rows = new int[n];
            p[0].x = -.02f; p[1].x = .02f; w[1] = 3;
            p[3] = p[2]; chains[2] = 0; chains[3] = 15; rows[3] = 1; // sewn seam
            p[5] = p[4]; w[4] = 0; // exact coincidence against a fixed point
            p[7] = p[6]; w[6] = w[7] = 0;
            var replay = (Vector3[])p.Clone();
            Assert.AreEqual(2,Solve(n,"Project",p,r,w,chains,rows,n));
            Assert.AreEqual(-.035f,p[0].x,.00001f);
            Assert.AreEqual(.065f,p[1].x,.00001f);
            Assert.AreEqual(replay[2],p[2]);
            Assert.AreEqual(replay[3],p[3]);
            Assert.AreEqual(replay[4],p[4]);
            Assert.AreEqual(.10f,Vector3.Distance(p[4],p[5]),.00001f);
            Assert.AreEqual(replay[6],p[6]);
            Assert.AreEqual(replay[7],p[7]);
            Assert.AreEqual(2,Solve(n,"Project",replay,r,w,chains,rows,n));
            CollectionAssert.AreEqual(p,replay,"Coincident points need a reproducible separation axis");
        }

        [TestCase(4)]
        [TestCase(24)]
        public void CrossContactsSeparateBothGroupsAndLeaveDistantGroupsAlone(int n)
        {
            var a = Enumerable.Range(0,n).Select(i => new Vector3(i-.03f,.02f,-.01f)).ToArray();
            var b = a.Select(p => p + Vector3.right*.05f).ToArray();
            var ra = Enumerable.Repeat(.04f,n).ToArray();
            var rb = Enumerable.Repeat(.08f,n).ToArray();
            var wa = Enumerable.Repeat(1f,n).ToArray();
            var wb = Enumerable.Repeat(3f,n).ToArray();
            wa[0] = 0; wb[1] = 0;
            var first = a[0];
            var second = b[1];
            Assert.AreEqual(n,Solve(n,"Cross",a,ra,wa,n,b,rb,wb,n));
            Assert.AreEqual(first,a[0]);
            Assert.AreEqual(second,b[1]);
            for (int i=0; i<n; ++i)
                Assert.AreEqual(.12f,Vector3.Distance(a[i],b[i]),.00001f,$"pair {i}");
            Assert.AreEqual(2-.03f-.07f/4,a[2].x,.00001f);
            for (int i=0; i<n; ++i) b[i] += Vector3.right*100;
            var oldA = (Vector3[])a.Clone();
            var oldB = (Vector3[])b.Clone();
            Assert.AreEqual(0,Solve(n,"Cross",a,ra,wa,n,b,rb,wb,n));
            CollectionAssert.AreEqual(oldA,a);
            CollectionAssert.AreEqual(oldB,b);
        }
    }
}
