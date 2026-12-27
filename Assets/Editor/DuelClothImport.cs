using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Cd.Duel
{
    // Store rest-space coordinates, not a second copy of the skinned mesh.
    // The renderer reads TEXCOORD4 only for the dress materials. The source
    // FBX and the four UV sets used by the portrait shader remain intact.
    sealed class DuelClothImport : AssetPostprocessor
    {
        public override uint GetVersion() => 10;
        void OnPostprocessModel(GameObject root)
        {
            bool fish = assetPath == "Assets/EFStudio/Models/BigFish07.fbx";
            if (!fish && assetPath != "Assets/EFStudio/Models/Cloude07.fbx") return;
            var ring = new Vector3[80];
            var lookup = new Dictionary<string,Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) lookup.TryAdd(t.name,t);
            int[] rows = {0,4,8,11,13};
            for (int i=0;i<80;i++)
            {
                if (!lookup.TryGetValue($"Skirt_C{i%16:D2}_R{rows[i/16]:D2}",out var t)) return;
                ring[i]=root.transform.InverseTransformPoint(t.position);
            }
            var basis = Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(ring[4]-ring[12],Vector3.up),Vector3.up));
            for (int i=0;i<80;i++) ring[i]=basis*ring[i];
            var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var belt=System.Array.Find(skins,s=>s.name.StartsWith("05A"));
            foreach (var skin in skins)
            {
                if (fish ? skin.name!="大肥鱼_mesh" : !skin.name.StartsWith("06") && !skin.name.StartsWith("07") &&
                    !skin.name.StartsWith("05") && !skin.name.StartsWith("08B")) continue;
                var mesh=skin.sharedMesh;
                if(!mesh || mesh.HasVertexAttribute(VertexAttribute.TexCoord4)) continue;
                var points=mesh.vertices;
                var uv=new List<Vector4>(points.Length);
                var local=Matrix4x4.Rotate(basis)*root.transform.worldToLocalMatrix*skin.transform.localToWorldMatrix;
                for (int i=0;i<points.Length;i++)
                {
                    var p=local.MultiplyPoint3x4(points[i]);
                    var cage=Encode(p,ring);
                    // Negative weights store attachment above the free panels.
                    // A skirt, belt and sash sharing a seam follow the same
                    // skinning here instead of three independent push-outs.
                    if (!fish && p.y>1.015f)
                        cage.w=-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.015f,1.157f,p.y));
                    uv.Add(cage);
                }
                // Faces which share an anchor must keep exactly the same
                // skinning. Only tag free vertices unique to each material.
                // UV4.w stores attachment in (0,1], plus 2 for the reverse
                // face or 4 for the rolled trim. The sash uses negative values.
                bool apron=skin.name.StartsWith("07C ");
                if (!fish && (apron || skin.name.StartsWith("06B ") || skin.name.StartsWith("07A ")) &&
                    mesh.subMeshCount>1)
                {
                    var occupied=new HashSet<int>(mesh.GetIndices(0));
                    void Tag(int slot,float flag)
                    {
                        var indices=new HashSet<int>(mesh.GetIndices(slot));
                        indices.ExceptWith(occupied);
                        foreach (int index in indices)
                        {
                            var c=uv[index];
                            if (c.w>0) c.w+=flag;
                            if (apron && slot==1)
                                c.z-=.0014f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.65f,c.y));
                            uv[index]=c;
                        }
                        occupied.UnionWith(indices);
                    }
                    Tag(1,2);
                    if (apron && mesh.subMeshCount>2) Tag(2,4);
                }
                if (!fish && skin.name.StartsWith("06A "))
                    TagLining(mesh,local,points,uv);
                mesh.SetUVs(4,uv);
                if (!fish && belt && skin.name.StartsWith("05C"))
                    SewRibbon(skin,belt,local,points);
            }
        }

        // The continuous underskirt and the sewn-on ruffles use the same
        // materials. Find the two full-height surfaces once at import.
        // Face direction distinguishes the two sides even across UV seams.
        static void TagLining(Mesh mesh,Matrix4x4 local,Vector3[] points,List<Vector4> uv)
        {
            var normals=mesh.normals;
            if (normals.Length!=points.Length) return;
            int[] root=new int[points.Length];
            for(int i=0;i<root.Length;i++)root[i]=i;
            int Find(int i)
            {
                while (root[i]!=i) { root[i]=root[root[i]]; i=root[i]; }
                return i;
            }
            var triangles=mesh.triangles;
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=Find(triangles[i]);
                root[Find(triangles[i+1])]=a;
                root[Find(triangles[i+2])]=a;
            }
            int[] ends=new int[root.Length];
            for(int i=0;i<root.Length;i++)
            {
                float row=uv[i].y;
                ends[Find(i)]|=row<.1f?1:row>3?2:0;
            }
            for(int i=0;i<root.Length;i++)
            {
                Vector4 c=uv[i];
                if(c.w<=0 || c.y>=2.52f)continue;
                bool baseCloth=ends[Find(i)]==3;
                Vector3 radial=local.MultiplyPoint3x4(points[i]);
                radial.y=0;
                bool inside=Vector3.Dot(radial,local.MultiplyVector(normals[i]))<0;
                // Store the allowance in millimetres above the original weight.
                // Let the full-height slip slide under both ruffles. Only the
                // high points of the outer ruffle need room near the waist.
                bool crest=c.y<.85f && c.z>-.0015f;
                int tuck=baseCloth ? (inside ? 22 : 12) : (inside ? 2 : crest ? 1 : 0);
                c.w+=2*tuck;
                uv[i]=c;
            }
        }

        // The top of the orange sash shares its seam with the leather belt.
        // Several vertices reference the neck-ribbon chain in the source FBX.
        // Transfer the closest seam weights near the waist. Keep loose tails
        // below the seam on their original chain, and keep the source intact.
        static void SewRibbon(SkinnedMeshRenderer skin,SkinnedMeshRenderer belt,Matrix4x4 local,Vector3[] points)
        {
            var bones=skin.bones;
            var mesh=skin.sharedMesh;
            var weights=mesh.boneWeights;
            if(weights.Length!=points.Length || !belt.sharedMesh)return;
            var sew=belt.sharedMesh.boneWeights;
            var seams=belt.sharedMesh.vertices;
            if(sew.Length!=seams.Length || seams.Length==0)return;
            var remap=System.Array.ConvertAll(belt.bones,b=>System.Array.IndexOf(bones,b));
            // Keep the mesh unchanged if a different export drops a joint.
            foreach (var b in sew)
                if(remap[b.boneIndex0]<0 || remap[b.boneIndex1]<0 ||
                   remap[b.boneIndex2]<0 || remap[b.boneIndex3]<0)return;
            var basis=local*skin.transform.worldToLocalMatrix*belt.transform.localToWorldMatrix;
            for(int j=0;j<seams.Length;j++)seams[j]=basis.MultiplyPoint3x4(seams[j]);
            var merged=new Dictionary<int,float>(8);
            var ordered=new List<KeyValuePair<int,float>>(8);
            for(int i=0;i<points.Length;i++)
            {
                var b=weights[i];
                Vector3 p=local.MultiplyPoint3x4(points[i]);
                float pin=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.835f,.990f,p.y));
                if(pin<=0)continue;
                float best=float.MaxValue;
                int nearest=0;
                for(int j=0;j<seams.Length;j++)
                {
                    float d=(p-seams[j]).sqrMagnitude;
                    if(d<best){best=d;nearest=j;}
                }
                var a=sew[nearest];
                merged.Clear();
                ordered.Clear();
                void Add(int key,float amount)
                {
                    if(amount<=0)return;
                    merged.TryGetValue(key,out var old);
                    merged[key]=old+amount;
                }
                Add(b.boneIndex0,b.weight0*(1-pin));Add(b.boneIndex1,b.weight1*(1-pin));
                Add(b.boneIndex2,b.weight2*(1-pin));Add(b.boneIndex3,b.weight3*(1-pin));
                Add(remap[a.boneIndex0],a.weight0*pin);Add(remap[a.boneIndex1],a.weight1*pin);
                Add(remap[a.boneIndex2],a.weight2*pin);Add(remap[a.boneIndex3],a.weight3*pin);
                foreach(var pair in merged)ordered.Add(pair);
                ordered.Sort((a,b)=>b.Value.CompareTo(a.Value));
                if(ordered.Count==0)continue;
                while(ordered.Count<4)ordered.Add(default);
                float inv=1/(ordered[0].Value+ordered[1].Value+ordered[2].Value+ordered[3].Value);
                weights[i]=new BoneWeight{
                    boneIndex0=ordered[0].Key,weight0=ordered[0].Value*inv,
                    boneIndex1=ordered[1].Key,weight1=ordered[1].Value*inv,
                    boneIndex2=ordered[2].Key,weight2=ordered[2].Value*inv,
                    boneIndex3=ordered[3].Key,weight3=ordered[3].Value*inv};
            }
            mesh.boneWeights=weights;
        }

        static Vector4 Encode(Vector3 point,Vector3[] grid)
        {
            if (point.y>grid[0].y+.025f) return default;
            // Find a continuous angle through the centre of a pleat, then
            // interpolate across the four intervals measured on this model.
            float u=Mathf.Atan2(point.x,(grid[4].z-point.z)*1.34f)*(8/Mathf.PI);
            float v=0;
            Vector3 axis=default, origin=default;
            for (int pass=0;pass<3;pass++)
            {
                int k=Mathf.FloorToInt(u);
                Vector3 Ring(int r) => Vector3.LerpUnclamped(grid[(k&15)+16*r],grid[((k+1)&15)+16*r],u-k);
                int j=0;
                while (j<3 && Ring(j+1).y > point.y) j++;
                var a=Ring(j);var b=Ring(j+1);
                float t=Mathf.Clamp((a.y-point.y)/Mathf.Max(.001f,a.y-b.y),0,1.95f);
                v=j+t;
                origin=Vector3.LerpUnclamped(a,b,t);
                float cz=Mathf.LerpUnclamped(grid[j*16+4].z,grid[j*16+20].z,t);
                axis=new Vector3(origin.x,0,origin.z-cz);
                if (pass<2)
                {
                    var p=new Vector3(point.x,0,point.z-cz);
                    float step=Mathf.Atan2(Vector3.Cross(p,axis).y,Vector3.Dot(p,axis))*(8/Mathf.PI);
                    u+=Mathf.Clamp(step,-1,1);
                }
            }
            float delta=Vector3.Dot(point-origin,axis.normalized);
            return new Vector4(Mathf.Repeat(u,16),v,delta,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.01f,.75f,v)));
        }
    }
}
