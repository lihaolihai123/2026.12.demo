Shader "Hidden/BookProjectionLab/Folio"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _FolioAngle;
            struct Vertex { float4 p:POSITION; float3 n:NORMAL; float2 tag:TEXCOORD0; };
            struct Varying
            {
                float4 p:SV_POSITION;
                float3 n:TEXCOORD0;
                float3 local:TEXCOORD1;
                float finish:TEXCOORD2;
            };
            Varying vert(Vertex v)
            {
                Varying o;
                o.local = v.p.xyz;
                if (v.tag.y >= 0) {
                    float s, c;
                    sincos(_FolioAngle * v.tag.y, s, c);
                    float2x2 spin = float2x2(c,s,-s,c);
                    v.p.xy = mul(spin,v.p.xy);
                    v.n.xy = mul(spin,v.n.xy);
                    o.local.x = v.tag.y * _FolioAngle * .15;
                }
                o.p=UnityObjectToClipPos(v.p);
                o.n=UnityObjectToWorldNormal(v.n);
                o.finish=v.tag.x;
                return o;
            }

            float stroke(float d, float radius)
            {
                float aa=max(fwidth(d)*.65,.00025);
                return 1-smoothstep(radius-aa, radius+aa, abs(d));
            }
            float fiber(float2 p)
            {
                float3 h=frac(p.xyx*float3(.1031,.1030,.0973));
                h+=dot(h,h.yzx+33.33);
                return frac((h.x+h.y)*h.z);
            }
            float sparkle(float2 p, float width)
            {
                // A four-point star surrounded by a hollow diamond.
                float2 a=abs(p);
                float edge=abs(a.x+a.y-width*.93);
                float inside=min(a.x,a.y)*2.62 + max(a.x,a.y);
                float aa=max(.0008,fwidth(inside)*.55);
                return max(stroke(edge,.00155),1-smoothstep(width*.75-aa,width*.75+aa,inside));
            }
            float4 frag(Varying i):SV_Target
            {
                float3 n=normalize(i.n);
                float3 p=i.local;
                float2 xz=float2(p.x,abs(p.z));
                float3 sun=normalize(float3(-.39,.84,-.55));
                float key=saturate(dot(n,sun));
                float fill=saturate(dot(n,normalize(float3(.74,.38,.56))));
                float illumination=.46+.52*key+.19*fill;
                float fleck=.03*(fiber(floor((p.xz+float2(0,p.y))*535))-.5);
                float sheen=pow(saturate(dot(n,normalize(float3(-.24,.42,-.88)))),14);
                float3 gold=float3(.84,.435,.105)*(.68+.55*key+.15*fill)
                    +float3(.40,.33,.15)*sheen;
                float3 dark=float3(.014,.021,.039);
                float3 color;
                if(i.finish<.5)
                {
                    float foldOcclusion=1-(.22+.48*sin(_FolioAngle))*exp(-p.x*22);
                    float2 edge=float2(1.39,1)-xz;
                    float m=min(edge.x,edge.y);
                    float3 paper=float3(.94,.799,.574)*illumination*(.99+fleck);
                    // Hairline frame inset into the page margins.
                    float frameMask=max(stroke(m-.016,.00225),stroke(m-.029,.0014));
                    float d=dot(abs(edge-float2(.048,.048)),float2(1,1));
                    frameMask=max(frameMask,stroke(d-.037,.0017));
                    float ornament=sparkle(edge-.048,.030);
                    float inner=stroke(p.x-.009,.0017);
                    float3 antique=float3(.39,.165,.035)*illumination;
                    color=lerp(paper,antique,max(frameMask*.86,inner*.7));
                    color=lerp(color,gold,ornament);
                    color*=foldOcclusion;
                }
                else if(i.finish<1.5)
                {
                    // Groups of sewn signatures and finer leaf marks, filtered at distance.
                    float h=saturate((-p.y-.006)/.103);
                    float edgePos=p.x+p.z*.623;
                    float t=h+.004*sin(edgePos*8.5)+.003*cos(edgePos*15.6);
                    float thinAA=1-smoothstep(.28,.69,fwidth(t)*31);
                    float fine=.5+.5*cos(194.779*t);
                    float groups=stroke(abs(frac(6*t+.5)-.5),.042);
                    float layers=1-.22*groups-.09*fine*thinAA;
                    float ao=(1-.31*pow(h,4)-.13*pow(1-h,5))*(1-.28*exp(-p.x*14));
                    color=float3(.93,.704,.38)*layers*ao*(.64+.45*key+.11*fill+fleck);
                    color+=sheen*float3(.13,.084,.023);
                }
                else if(i.finish<2.5)
                {
                    float3 leather=dark*(illumination+.2+fleck*5)+.042*sheen;
                    float stripe=max(stroke(p.y+.123,.00125),stroke(p.y+.149,.0011));
                    float2 edge=float2(1.43,1.04)-xz;
                    float border=min(edge.x,edge.y);
                    float outer=stroke(border-.013,.0017);
                    float facing=smoothstep(.45,.85,abs(n.y));
                    float gild=lerp(stripe,outer,facing);
                    if(p.y<-.157 && p.x>.035)
                    {
                        // Back cover decoration stays on the board when it rises.
                        float2 q=p.xz-float2(.705,0);
                        float r=length(q);
                        float a=atan2(q.y,q.x);
                        float rosette=stroke(r-.33,.0035);
                        rosette=max(rosette,stroke(r-.32,.0016));
                        rosette=max(rosette,stroke(r-(.202+.072*cos(8*a)),.003));
                        rosette=max(rosette,stroke(r-(.192-.067*cos(8*a)),.002));
                        rosette=max(rosette,sparkle(q,.147));
                        gild=max(gild,max(rosette,stroke(border-.058,.003)));
                        gild=max(gild,stroke(border-.076,.0018));
                        gild=max(gild,sparkle(edge-.105,.069));
                    }
                    color=lerp(leather,gold,gild);
                }
                else if(i.finish<3.5) color=gold;
                else if(i.finish<4.5) color=float3(.105,.040,.022)*illumination;
                else
                {
                    float thread=smoothstep(.35,.65, .5+.5*cos(120*p.x));
                    color=lerp(dark*1.8,gold,thread);
                    color*=1-.32*exp(26*p.y);
                }
                return float4(color,1);
            }
            ENDHLSL
        }
        // Neutral studio only for the standalone turntable.
        Pass
        {
            Name "Studio"
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #include "UnityCG.cginc"
            #pragma vertex studio
            #pragma fragment surround
            struct Background { float4 clip:SV_POSITION; float2 p:TEXCOORD0; };
            Background studio(uint id:SV_VertexID) {
                Background o;
                o.p=float2(id==1?3:-1,id==2?3:-1);
                o.clip=float4(o.p,0,1);
                return o;
            }
            float4 surround(Background v):SV_Target{
                float2 p=v.p;
                #if UNITY_UV_STARTS_AT_TOP
                    p.y=-p.y;
                #endif
                float2 r=(p-float2(.06,.16))*float2(1.03,.78);
                float glow=exp(-1.90*dot(r,r));
                float3 c=lerp(float3(.004,.009,.019),float3(.071,.126,.168),glow);
                float2 ground=(p+float2(.018,.853))*float2(2.29,12);
                c*=1-.59*exp(-dot(ground,ground));
                float grain=frac(52.982*frac(dot(v.clip.xy,float2(.06711,.005837))))-.5;
                return float4(c*(1+.021*grain),1);
            }
            ENDHLSL
        }
    }
}
