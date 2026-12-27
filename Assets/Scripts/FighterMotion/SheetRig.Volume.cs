using UnityEngine;

namespace Cd.Duel
{
    public sealed partial class SheetRig
    {
        // One shared surface transports every skirt layer. Using the same local
        // normal through a bend avoids the layers crossing as their weights change.
        sealed class DressSurface
        {
            static readonly int RingId=Shader.PropertyToID("_DuelRing");
            static readonly int NormalId=Shader.PropertyToID("_DuelNormal");
            readonly Transform[] joints=new Transform[80];
            readonly Vector3[] raw=new Vector3[80], filtered=new Vector3[80];
            readonly Vector4[] grid=new Vector4[80], normal=new Vector4[80];
            static readonly int ShellId=Shader.PropertyToID("_DuelShell");
            internal readonly Vector4[] shell=new Vector4[5];
            readonly Vector4[] hairShell=new Vector4[5];
            internal float SideMargin => normal[5].w;
            internal float ApronMargin => normal[6].w;
            internal Vector4[] HairShell { get; private set; }
            readonly bool valid, shortSkirt;
            static readonly float[] LongRows = {0,.115f,.48f,.755f,.895f};
            static readonly float[] ShortRows = {0,.08f,.32f,.52f,.665f};

            internal DressSurface(SheetRig rig)
            {
                shortSkirt=rig.fish;
                HairShell=shell;
                int[] named={0,4,8,11,13};
                for (int i=0;i<80;i++)
                    if(!rig.bones.TryGetValue($"Skirt_C{i%16:D2}_R{named[i/16]:D2}",out joints[i]))return;
                valid=true;
            }

            static int Left(int i) => (i & 15)==0 ? i+15 : i-1;
            static int Right(int i) => (i & 15)==15 ? i-15 : i+1;

            // Carry a long panel over an extending shin. Back panels and the
            // supporting leg stay clear of the contact region.
            // All 64 free cage samples see the same thigh and shin. Only
            // the projection and distance across the leg vary per sample.
            readonly struct LegLift
            {
                readonly Vector2 origin, axis;
                readonly float square, amplitude, extension, inner, outer, hip, knee, ankle;
                internal LegLift(Vector3 h, Vector3 k, Vector3 a)
                {
                    this = default;
                    float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.21f,-.02f,k.y-h.y));
                    if (lift<=0) return;
                    origin=new Vector2(h.x,h.z);
                    axis=new Vector2(a.x-h.x,a.z-h.z);
                    float span=axis.magnitude;
                    if (span<.31f) return;
                    square=span*span;
                    hip=h.y; knee=k.y; ankle=a.y;
                    extension=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.15f,ankle-knee))*
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.12f,.06f,ankle-hip));
                    inner=.07f+.025f*extension;
                    outer=.27f+.065f*extension;
                    amplitude=lift*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.31f,.60f,span));
                }

                internal float Height(Vector3 p)
                {
                    if (amplitude<=0) return 0;
                    Vector2 d=new(p.x-origin.x,p.z-origin.y);
                    float t=Vector2.Dot(d,axis)/square;
                    if (t<=0) return 0;
                    float distance=(d-axis*t).magnitude;
                    if (distance>=outer) return 0;
                    float w=amplitude*Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.39f,t))*
                        Mathf.SmoothStep(1,0,Mathf.InverseLerp(inner,outer,distance));
                    float y=t<.5f?Mathf.Lerp(hip,knee,2*t):Mathf.Lerp(knee,ankle,2*t-1);
                    y+=extension*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.44f,.85f,t))*.071f;
                    return w*Mathf.Clamp(y+.101f-p.y,0,.23f+.19f*extension);
                }
            }

            // When the hips reach the floor an independent nearest-point push
            // can put the outer layer underneath a bent leg. Form each ring
            // around BOTH legs first, retaining the original roll at the belt.
            void Settle(Vector4[] body)
            {
                float down=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.215f,.43f,body[2].y))*
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(.29f,.61f,body[0].y))*
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(.19f,.35f,body[0].y-body[2].y));
                if(down<=0)return;
                Vector3 hip=body[2], feet=(body[5]+body[9])*.5f;
                var axis=feet-hip;
                axis.y=0;
                down*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.23f,.48f,axis.magnitude));
                if(down<=0)return;
                var lateral=Vector3.Cross(axis.normalized,Vector3.up);
                var front=(raw[0]-raw[8]).normalized;
                var side=(raw[4]-raw[12]).normalized;
                // A seated hip keeps the top row close to the sewn edge.
                // Release its pull toward the knees as the pelvis touches
                // the stage. Let the free rings carry the extra width.
                float seated=shortSkirt ? 0 : Mathf.SmoothStep(1,0,Mathf.InverseLerp(.22f,.282f,hip.y));
                float upperPull=.87f-.42f*seated;
                float roll=Mathf.Atan2(Vector3.Dot(front,lateral)-side.y,front.y+Vector3.Dot(side,lateral));
                for(int row=1;row<=4;row++)
                {
                    float t=shortSkirt ? ShortRows[row] : LongRows[row];
                    Vector3 Leg(int h) => t<.5f
                        ? Vector3.Lerp(body[h],body[h+1],t*2)
                        : Vector3.Lerp(body[h+1],body[h+2],t*2-1);
                    var a=Leg(3); var b=Leg(7);
                    Vector3 centre=(a+b)*.5f;
                    float width=Mathf.Max(.145f+.229f*t+(shortSkirt?.055f:0),
                        .5f*Mathf.Abs(Vector3.Dot(a-b,lateral))+.124f);
                    width+=.032f*seated;
                    float crest=Mathf.Max(a.y,b.y)+Mathf.Lerp(.154f-.022f*seated,.086f,t);
                    for(int j=0;j<16;j++)
                    {
                        int i=16*row+j;
                        float angle=roll+j*(Mathf.PI/8);
                        float across=Mathf.Sin(angle);
                        Vector3 target=centre+lateral*(across*width);
                        // Spread the lower arc and leave a narrow gap for the
                        // thickness of the lace instead of flattening to y=0.
                        float top=.5f+.5f*Mathf.Cos(angle);
                        target.y=Mathf.Lerp(.039f,crest,top*top*(1.85f-.85f*top));
                        filtered[i]=Vector3.Lerp(filtered[i],target,down*(row==1?upperPull:.965f));
                    }
                }
            }

            internal void Read(SheetRig rig)
            {
                var proxies=rig.proxies;
                if(!valid)return;
                for(int i=0;i<80;i++)raw[i]=joints[i].position;
                // Distribute tension along a ring. Do not average across the seam
                // between the waistband and the free cloth.
                for(int i=0;i<80;i++)
                {
                    var mean=(raw[Left(i)]+raw[Right(i)])*.5f;
                    filtered[i]=Vector3.Lerp(raw[i],mean,i<16?.08f:.52f);
                }
                Settle(proxies);
                float stand=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.40f,proxies[0].y-proxies[2].y));
                bool left=stand>0 && proxies[4].y>proxies[3].y-.21f;
                bool right=stand>0 && proxies[8].y>proxies[7].y-.21f;
                var l=left ? new LegLift(proxies[3],proxies[4],proxies[5]) : default;
                var rLift=right ? new LegLift(proxies[7],proxies[8],proxies[9]) : default;
                for(int i=0;i<80;i++)
                {
                    Vector3 p=filtered[i];
                    if (i>=16 && i<64)
                    {
                        var span=filtered[i+16]-filtered[i-16];
                        float t=Vector3.Dot(p-filtered[i-16],span)/Mathf.Max(.00001f,span.sqrMagnitude);
                        p=Vector3.Lerp(p,filtered[i-16]+span*Mathf.Clamp01(t),.32f);
                    }
                    if (i>=16)
                    {
                        // Lift the whole panel clear of a joint, leaving the fine
                        // vertex pass to preserve pleat thickness at contact.
                        if (left || right)
                            p.y+=stand*Mathf.Max(l.Height(p),rLift.Height(p));
                        Vector3 outside=rig.Outside(p,false,.038f,.041f);
                        p+=Vector3.ClampMagnitude(outside-p,.073f);
                        p.y=Mathf.Max(p.y,.042f);
                    }
                    grid[i]=new Vector4(p.x,p.y,p.z,1);
                }
                // Redistribute a bent panel across adjacent columns before
                // constructing the common normal. Keep the waistband pinned.
                // Two light passes round the ridge over a compressed thigh.
                if(!shortSkirt)
                {
                    float load=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.788f,.852f,proxies[2].y))*
                               Mathf.SmoothStep(0,1,Mathf.InverseLerp(.26f,.47f,proxies[2].y));
                    if(load>0)
                    {
                        float blend=.78f*load;
                        for(int pass=0;pass<2;pass++)
                        {
                            for(int i=16;i<80;i++)
                            {
                                Vector3 mean=(grid[Left(i)]+grid[Right(i)])*.5f;
                                filtered[i]=Vector3.LerpUnclamped(grid[i],mean,blend);
                            }
                            for(int i=16;i<80;i++)
                                grid[i]=new Vector4(filtered[i].x,filtered[i].y,filtered[i].z,1);
                        }
                    }
                }
                for(int i=0;i<80;i++)
                {
                    Vector3 across=grid[Right(i)]-grid[Left(i)];
                    Vector3 down=grid[i<64?i+16:i]-grid[i>=16?i-16:i];
                    normal[i]=Vector3.Cross(across,down).normalized;
                }
                // Release the apron toward its skinned shape as the pelvis
                // settles. Keep the underlying pleats on their original cage.
                if(shortSkirt)normal[2].w=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.215f,.260f,proxies[2].y));
                // A tapered moving volume keeps long locks on the outside of
                // the dress, including as the waist changes orientation.
                for(int j=0;j<5;j++)
                {
                    int i=j*16;
                    Vector3 centre=(grid[i]+grid[i+4]+grid[i+8]+grid[i+12])*.25f;
                    float wide=Vector3.Distance(grid[i+4],grid[i+12])*.5f;
                    float depth=Vector3.Distance(grid[i],grid[i+8])*.5f;
                    float r=Mathf.Min(.39f,.63f*depth+.37f*wide+.026f);
                    shell[j]=new Vector4(centre.x,centre.y,centre.z,r+.038f);
                }
            }

            // xyz carry directions. The first eight w components carry scalars
            // shared by all vertices, independent of the interpolated normal.
            internal void FitPleats(float height,float load,float rise,float close)
            {
                normal[0].w=load*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.245f,.345f,height));
                // Reuse the unused normal padding to ease the train open
                // during floor contact, independently of the seated phase.
                normal[2].w=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.235f,.282f,height));
                // A low pelvis alone also describes a crouch. Only wrap
                // the doubled panels when the torso is lying back.
                normal[3].w=normal[2].w*Mathf.SmoothStep(1,0,Mathf.InverseLerp(.13f,.34f,rise));
                // The near hip only needs the extra slide while another
                // body is pressing into this fold. Release it on separation.
                normal[4].w=normal[3].w*Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.55f,close));
                normal[1].w=normal[0].w*Mathf.SmoothStep(1,0,Mathf.InverseLerp(.65f,.765f,height));
                // A lightly loaded apron can yield to the side panel. On full
                // compression let the panel carry the gap by itself.
                float p=normal[1].w;
                normal[5].w=.0026f*p*p;
                normal[6].w=-.0015f*p*(1-p);
                normal[7].w=normal[3].w*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.675f,.862f,close));
            }

            // A raised shin can leave one cardinal sample in a fraction
            // of a frame. Average all eight diameters on that ring before
            // projecting the hair. Keep the rival's contact volume intact.
            internal void FitHair(float turn)
            {
                HairShell=shell;
                if (!valid || shortSkirt || turn<=.9f) return;
                float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.9f,1.45f,turn));
                Vector3 sum=default;
                float diameters=0;
                for (int i=16; i<24; ++i)
                {
                    Vector3 a=grid[i], b=grid[i+8];
                    sum+=a+b;
                    diameters+=(b-a).magnitude;
                }
                Vector4 ring=sum*(1f/16);
                ring.w=diameters*(1f/16)+.033f;
                System.Array.Copy(shell,hairShell,shell.Length);
                hairShell[1]=Vector4.LerpUnclamped(shell[1],ring,t);
                HairShell=hairShell;
            }

            internal void Hair(MaterialPropertyBlock block) => block.SetVectorArray(ShellId,HairShell);

            internal void Apply(MaterialPropertyBlock block)
            {
                if(!valid)return;
                block.SetVectorArray(RingId,grid);
                block.SetVectorArray(NormalId,normal);
            }

            internal Vector3 Evaluate(Vector3 p, Vector4 layer, Vector4 coord, Vector4 fit)
            {
                if (coord.w<=0 || !valid) return p;
                int x=Mathf.FloorToInt(coord.x), y=Mathf.Min(3,Mathf.FloorToInt(coord.y));
                int a=(x&15)+y*16, b=Right(a);
                float u=coord.x-x, v=coord.y-y;
                Vector3 Sample(Vector4[] field) => Vector4.LerpUnclamped(
                    Vector4.LerpUnclamped(field[a],field[b],u),
                    Vector4.LerpUnclamped(field[a+16],field[b+16],u),v);
                Vector3 n=Sample(normal).normalized;
                Vector3 centre=Sample(grid);
                if(shortSkirt)
                {
                    float open=-fit.x*(.024f+Mathf.Clamp(.82f*coord.z,-.036f,.008f));
                    // The apron already stands proud of the underlying
                    // pleats. Keep its raised edge close to the blue panel.
                    if(layer.y>.010f)
                        open+=fit.x*.036f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.012f,.044f,coord.z));
                    // Let the exposed crests flare clear of the bent knee.
                    // Blend from the second ring, keeping the waistband fixed.
                    if(layer.y<=.010f)
                    {
                        float hem=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2f,2.45f,coord.y));
                        float pleat=Mathf.Clamp((coord.z+0.03f)*0.6f,-0.016f,0.016f);
                        open+=normal[2].w*hem*pleat;
                    }
                    float attachment=layer.y>.010f?coord.w*(1-.33f*normal[2].w):coord.w;
                    return Vector3.LerpUnclamped(p,centre+n*(coord.z*.88f+layer.y-.008f+open),attachment);
                }
                // See DuelClothImport. The two sides can slide independently
                // under load. Neither moves the actual negative-weight seam.
                bool slip=layer.y<.005f;
                float allowance=slip?Mathf.Floor(coord.w*.5f):0;
                coord.w-=2*allowance;
                bool reverse=coord.w>1.5f;
                if (coord.w>3.5f)
                {
                    coord.w-=4;
                    reverse=false;
                    float crest=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.95f,coord.y))*
                        Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.06f,1.45f,coord.y));
                    coord.z+=.002f*normal[3].w*crest;
                }
                else if (reverse)
                {
                    coord.w-=2;
                    if (layer.y>.018f && normal[3].w>0)
                    {
                        float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.24f,.62f,coord.y))*
                            Mathf.SmoothStep(1,0,Mathf.InverseLerp(.92f,1.32f,coord.y));
                        coord.z-=.0022f*normal[3].w*turn;
                    }
                }
                // Carry the trim on the outside even at the soft attachment.
                // Limit the extra depth to about 5 mm on raised embroidery.
                float pressure=fit.x-1;
                float join=slip ? .77f-normal[0].w*(.09f+.095f*pressure) : .77f;
                float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,join,coord.y));
                float trim=.010f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.009f,.013f,layer.y));
                float lining=.0102f*Mathf.SmoothStep(1,0,Mathf.InverseLerp(.38f,.95f,coord.y));
                float depth=coord.z+.28f*Mathf.Clamp(coord.z,-.020f,.018f)+layer.y-.008f-lining;
                depth+=Mathf.Clamp(layer.y-.004f,0,.010f);
                // Split the clearance around the neutral surface. At full
                // extension retain the original clearance above the shin.
                Vector3 skirt=Vector3.LerpUnclamped(p+n*(trim-.002f*pressure),
                    centre+n*(depth-.006f*pressure),weight);
                // Carry the outer apron over the side panel as their
                // individual pleats join the shared drape.
                if(layer.y>.018f)
                {
                    float spread=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.82f,coord.y));
                    float w=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.03f,.69f,coord.y));
                    skirt=Vector3.LerpUnclamped(p+n*trim,centre+n*(depth-.006f*pressure),w)+n*(.012f*spread);
                    // Keep the two sides of the embroidered edge distinct
                    // on the first bend when standing or resting on the ground.
                    float rim=Mathf.Clamp(1.16f*(coord.z-.057f)+.003f,-.0075f,.013f);
                    // Unroll the gathered fabric over the hip instead of
                    // translating both sides of each crease by the same amount.
                    float release=Mathf.Clamp((coord.z-.052f)*1.05f,-.007f,.008f);
                    skirt+=n*(rim*weight*(fit.y/.076f)+(release+.0036f*weight)*normal[2].w);
                    // The side panel rolls under the apron as the thigh meets the floor.
                    if (coord.x>8 && layer.y<.022f && normal[3].w>0)
                    {
                        float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.5f,1.15f,coord.y))*
                            Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.45f,2f,coord.y));
                        skirt+=(n*.004f+Vector3.up*.002f)*(turn*normal[3].w);
                    }
                    // Feather the lift to zero where the apron meets the pinned seam.
                    if(layer.y<.022f)
                    {
                        float fixedEdge=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.02f,.25f,coord.y));
                        skirt=Vector3.LerpUnclamped(skirt,p,fixedEdge*Mathf.Max(fit.y/.076f,normal[3].w));
                    }
                }
                else if(slip)
                {
                    // Carry the underside of a fold below its crest. Release
                    // the extra relief before the free lower rings.
                    float fold=Mathf.Clamp(1.25f*(coord.z+.005f),-.012f,0)*pressure*normal[0].w;
                    float relief=Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.60f,2.20f,coord.y));
                    // Keep the lining hollow under load, then restore a
                    // shallow crease along its stitched edge while standing.
                    float tuck=Mathf.Clamp(.9f*(coord.z+.012f),-.005f,0);
                    float seam=Mathf.Clamp(.45f*(coord.z+.012f),-.002f,.002f);
                    float lower=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.05f,1.45f,coord.y));
                    // Hold the ruffle outside its folded edge at double
                    // support. Fade before it reaches the free part of the slip.
                    seam+=.003f*Mathf.SmoothStep(1,0,Mathf.InverseLerp(.60f,1.05f,coord.y));
                    // The lips of the two gathered bands have different
                    // curvature. Let the bottom band keep more of its depth.
                    float gather=Mathf.Lerp(.46f,.25f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.9f,2.36f,coord.y)));
                    float lip=Mathf.SmoothStep(1,0,Mathf.InverseLerp(0,.33f,Mathf.Abs(coord.y-1.5f)));
                    seam+=lower*Mathf.Clamp(-gather*coord.z,-.003f,.003f)+.0003f*lip;
                    float crest=Mathf.Clamp((coord.z+.010f)*.6f,-.003f,.003f)-.002f*weight;
                    // Seat the high points of the ruffle under the back seam.
                    float back=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.45f,1.15f,Mathf.Abs(coord.x-8)));
                    back*=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.58f,1f,coord.y));
                    crest-=.002f*back*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.006f,0,coord.z));
                    skirt+=n*(crest*normal[3].w*Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.4f,2.15f,coord.y)));
                    skirt+=n*(fold*weight*relief+tuck*normal[2].w+seam*(fit.y/.076f));
                    // Tuck the lower ruffles inside the train as the pelvis rolls.
                    float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.65f,3.30f,coord.y));
                    skirt-=n*(.011f*fade*pressure);
                }
                else if(layer.y<.014f)
                {
                    // Fan the recessed pleats over the white skirt while
                    // tucking the raised edge below the tail.
                    if(layer.y>.010f)
                    {
                        float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.019f,.0404f,coord.z));
                        skirt+=n*(Mathf.Lerp(.006f,-.002f,edge)*weight*normal[2].w);
                    }
                    else if(normal[2].w>0)
                    {
                        // Soften the main pleat where the hip bears weight.
                        // Keep the sewn edge pinned as the contact fades.
                        float relief=Mathf.Clamp((0.014f-coord.z)*0.54f,-0.002f,0.0015f);
                        skirt+=n*(relief*normal[2].w*weight);
                        skirt.y-=0.002f*normal[2].w*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.60f,1.4f,coord.y));
                    }
                    // Share the gap across both panels below their sewn edge.
                    float band=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.12f,coord.y))*
                        Mathf.SmoothStep(1,0,Mathf.InverseLerp(.25f,.59f,coord.y));
                    skirt+=n*((layer.y<.010f?-.003f:.0045f)*normal[1].w*band);
                }
                else
                {
                    // The train overlaps the side panel away from the seam.
                    float fan=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.58f,coord.y));
                    skirt+=n*(.0028f*normal[2].w*fan);
                }
                // On the floor the front pleats wrap back over the thighs.
                // Let the two folds slide along the cage tangent, keeping the
                // stitched edge and outer train on their original surfaces.
                // Let the cover ride along the same fold as the outer side
                // panel. The pinned waist and the lower hem stay in place.
                bool outer=layer.y>.018f && layer.y<.022f && coord.x>8 && normal[7].w>0;
                if(normal[2].w>0 && (layer.y<.014f || outer) && coord.y<1.92f)
                {
                    float angle=Mathf.Min(coord.x,16-coord.x);
                    float foldMask=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.21f,coord.y))*
                        Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.51f,1.92f,coord.y));
                    foldMask*=Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.88f,2.70f,angle));
                    foldMask*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,1.15f,angle));
                    if(foldMask>0)
                    {
                        Vector3 delta=p-centre, slide=delta-n*Vector3.Dot(delta,n);
                        // Use the first ring as a continuous direction
                        // across the join between adjacent rows.
                        int ca=a&15, cb=b&15;
                        Vector3 down=Vector3.LerpUnclamped(grid[ca+16]-grid[ca],grid[cb+16]-grid[cb],u).normalized;
                        Vector3 move;
                        if(outer) move=n*.007f-down*.006f+Vector3.up*.007f;
                        else if(layer.y>.010f)
                        {
                            move=slide*(.24f*weight);
                            move.y+=.008f*(1-weight);
                        }
                        else
                        {
                            float lead=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.55f,1.48f,coord.y));
                            move=down*(.013f*lead)+slide*(.122f*weight)-n*.0023f;
                            if(slip)
                            {
                                move*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.018f,.002f,coord.z));
                                move-=n*.0055f;
                                move.y+=.007f*(1-weight);
                                // Only the raised side of the lining needs the extra clearance.
                                if(coord.x<8)move+=n*(.017f*(1-weight));
                            }
                            else move.y+=.0025f*(1-weight);
                        }
                        // The long panel overlaps the side panel on this
                        // half of the pattern. Slide both along the first fold.
                        // The reverse face tucks under the crest lower down.
                        skirt+=move*(foldMask*(outer?normal[7].w:normal[2].w));
                        if (normal[4].w>0 && slip && coord.x<8)
                        {
                            // The gathered underside rides along the first free
                            // ring. Leave its fixed seam and the far hip alone.
                            move=down*.006f-n*.010f+Vector3.up*.019f;
                            skirt+=move*(foldMask*normal[4].w*(.5f+.5f*weight));
                        }
                        else if (normal[7].w>0 && slip && coord.x>8)
                        {
                            // Draw the loose gathering along the fold during contact.
                            move=-n*.008f+down*.008f-Vector3.up*.006f;
                            skirt+=move*(foldMask*normal[7].w);
                        }
                        else if (normal[3].w>0 && coord.x>8 && !slip && !outer)
                        {
                            float inset=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.85f,1.19f,coord.y));
                            bool side=layer.y>.010f;
                            if (reverse && !side)
                                move=-(n*.004f+Vector3.up*.005f)*inset;
                            else
                            {
                                float fan=side ? Mathf.Lerp(1.025f,1.16f,
                                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,1.2f,coord.y))) : 1;
                                move=(n*.007f+Vector3.up*.006f-down*.006f)*fan;
                                move+=(n*.001f+Vector3.up*.002f-down*.004f)*(inset*(side?3.1f:1));
                                if (reverse) move+=(Vector3.up*.004f-n*.0065f-down*.001f)*(.5f+.5f*inset);
                            }
                            skirt+=move*(foldMask*normal[3].w);
                            if(side && normal[7].w>0)
                            {
                                // The side flap needs room to fan out over the main
                                // skirt during compression. Carry the lining with it.
                                move=reverse ? n*.003f-down*.003f+Vector3.up*.007f : n*.01f-down*.006f+Vector3.up*.005f;
                                skirt+=move*(foldMask*normal[7].w);
                            }
                        }
                    }
                }
                if (allowance>0 && normal[2].w>0)
                {
                    // The gathered slip compresses in a low sweep as well as a
                    // fall. Preserve the stitched waist and the exposed hem.
                    float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.38f,coord.y))*
                        Mathf.SmoothStep(1,0,Mathf.InverseLerp(1.95f,2.52f,coord.y));
                    skirt-=n*(.001f*allowance*normal[2].w*fade);
                }
                float raised=coord.z*.88f+layer.y-.008f-.012f*Mathf.SmoothStep(1,0,Mathf.InverseLerp(.38f,.95f,coord.y));
                // When the boot clears the hip, retain the underside of
                // each pleat and leave room for the side trim to turn.
                if(slip)raised+=Mathf.Clamp((coord.z+.009f)*1.05f,-.006f,.003f);
                else if(layer.y<.014f)raised+=layer.y<.010f?.001f:.003f;
                return Vector3.LerpUnclamped(skirt,Vector3.LerpUnclamped(p,centre+n*raised,coord.w),fit.z);
            }
        }

        DressSurface dressSurface;
    }
}
