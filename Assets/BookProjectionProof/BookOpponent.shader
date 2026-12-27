Shader "Hidden/BookProjectionLab/BookOpponent" {
    Properties {
        _BaseMap("Paint",2D)="white"{}
        _MRO("Metal reflection occlusion smoothness",2D)="white"{}
        _Mask("Details",2D)="black"{}
        _NormalGL("Normal",2D)="gray"{}
        _Fiber("Strands",2D)="gray"{}
        _Silk("Silk",2D)="black"{}
    }
    SubShader {
        Pass {
            ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Tint,_Shade,_Packed,_Style,_Extra,_Observer;
            float4 _Red,_Green,_Blue;
            float _Seal,_Mode;
            sampler2D _BaseMap,_MRO,_Mask,_NormalGL,_Fiber,_Silk;
            struct Input {
                float4 p:POSITION;
                float3 n:NORMAL;
                float4 tangent:TANGENT;
                float2 uv:TEXCOORD0;
                float2 aux:TEXCOORD1;
                float2 rg:TEXCOORD2;
                float2 ba:TEXCOORD3;
                float4 col:COLOR;
            };
            struct Out {
                float4 pos:SV_POSITION;
                float3 w:TEXCOORD0;
                float3 n:TEXCOORD1;
                float4 t:TEXCOORD2;
                float4 uv:TEXCOORD3;
                float4 neck:TEXCOORD4;
                float4 col:COLOR0;
            };
            Out vert(Input i) {
                Out o;
                o.w=mul(unity_ObjectToWorld,i.p).xyz;
                o.pos=mul(UNITY_MATRIX_VP,float4(o.w,1));
                o.n=UnityObjectToWorldNormal(i.n);
                o.t=float4(UnityObjectToWorldDir(i.tangent.xyz),-i.tangent.w);
                o.uv=float4(i.uv,i.aux);
                o.neck=float4(i.rg,i.ba);
                o.col=i.col;
                return o;
            }
            float4 frag(Out i):SV_Target {
                float3 v=normalize(_Observer.xyz-i.w);
                float3 n=normalize(i.n);
                n*=dot(v,n)<0?-1:1;
                float3 t=i.t.xyz;
                float3 b=cross(n,t)*i.t.w;
                float2 uv=i.uv.xy;
                float2 xy=tex2D(_NormalGL,uv).xy*2-1;
                float3 N=normalize(n+_Style.x*(t*xy.x+b*xy.y)*.64);
                // EF Studio / Soft Portrait stores Cloude's hair on UV1, thread colors
                // in the embroidery masks, and the neck transition on UV2/UV3.
                bool amber=_Mode==4;
                float2 paintUV=amber?i.uv.zw:uv;
                float3 albedo=tex2D(_BaseMap,paintUV).rgb*_Tint.rgb;
                float4 packed=tex2D(_MRO,uv)*_Packed;
                float4 mask=tex2D(_Mask,uv);
                if (_Mode==1) {
                    albedo=lerp(lerp(lerp(i.col.rgb,_Red.rgb,mask.r),_Green.rgb,mask.g),_Blue.rgb,mask.b);
                } else if (_Mode==6) {
                    float f=(1-i.neck.z)*lerp(.27,.89,smoothstep(.032,.108,i.neck.y));
                    albedo=lerp(i.col.rgb,lerp(float3(.831,.571,.497),float3(.956,.815,.768),f),i.neck.w);
                }
                float3 key=normalize(float3(-.60,-.64,.48));
                float3 bounce=normalize(float3(.77,-.53,.35));
                float3 edge=normalize(float3(.72,.61,.33));
                float3 h=normalize(v+key);
                float nv=saturate(dot(n,v));
                float rim=pow(1-nv,2.6);
                float shade=smoothstep(-.16,.45,dot(N,key));
                float3 cool=float3(.32,.66,1.0);
                float3 gold=float3(1,.57,.20);
                float3 ambient=lerp(_Shade.rgb,float3(1,.96,.95),shade);
                float3 lit=albedo*(ambient+.14*cool*saturate(dot(N,bounce)))*lerp(.55,1,saturate(packed.b));
                if (_Mode==2 || _Mode==3 || _Mode==7) lit=lerp(lit,albedo,.67);
                float shine=pow(saturate(dot(h,N)),exp2(3+6*saturate(packed.a)));
                lit+=shine*packed.g*lerp(float3(.045,.049,.053),albedo,saturate(packed.r));
                if (amber || _Mode==5) {
                    float3 fib=tex2D(_Fiber,paintUV).rgb;
                    float silk=amber?lerp(.051,.477,i.col.a):mask.r*saturate(tex2D(_Silk,uv).r*_Extra.z+_Extra.w);
                    float strand=dot(b,h)+.042*(2*fib.g-1);
                    float glint=pow(saturate(1-strand*strand),72);
                    lit+=(amber?gold:cool)*silk*(.39+.14*fib.b)*glint*smoothstep(.24,.89,dot(N,h));
                }
                float contour=smoothstep(-.16,.42,dot(n,edge))*rim;
                lit+=cool*(.06+.20*_Style.w)*rim+.39*cool*contour;
                lit*=.84+.1*saturate(n.z);
                lit+=gold*(.37+.38*_Seal)*rim*(.32+.68*abs(n.x));
                lit+=gold*.095*max(.0,-n.z);
                return float4(max(lit,0),1);
            }
            ENDHLSL
        }
    }
}
