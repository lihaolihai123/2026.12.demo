Shader "Cd/Arenas/Watershed"
{
    Properties
    {
        [HideInInspector] _Src("Source",Float)=1
        [HideInInspector] _Dst("Destination",Float)=0
        [HideInInspector] _ZWrite("Depth",Float)=1
        [NoScaleOffset] _Pigment("Surface palette",2D)="white"{}
        [NoScaleOffset] _Weather("Weathering / mineral / grain",2D)="gray"{}
        [NoScaleOffset] _Cuts("Relief / light / seams",2D)="white"{}
        [NoScaleOffset] _Plants("Plant atlas",2D)="white"{}
        [NoScaleOffset] _Chart("Local occlusion, sky, key, lip",2D)="white"{}
        [NoScaleOffset] _Basin("Reflected bank",2D)="black"{}
        [NoScaleOffset] _East("East HDR",2D)="black"{}
        [NoScaleOffset] _West("West HDR",2D)="black"{}
        _Reflection("Reflection",Range(0,2))=1
        _Patina("Pigment",Range(0,1.5))=1
        _Cavity("Shelter",Range(0,1.5))=1
        _Wear("Edge wear",Range(0,2))=1
        _Flow("Stream speed",Range(0,2))=1
        _Glow("Luminance",Range(0,2))=1
        [HideInInspector] _Type("Surface",Float)=0
        [HideInInspector] _Winter("Polar",Float)=0
        [HideInInspector] _Seconds("Duel clock",Float)=0
        [HideInInspector] _Contact("Feet",Vector)=(0,8,0,8)
        [HideInInspector] _WakeA("Impulse A",Vector)=(0,2,0,0)
        [HideInInspector] _WakeB("Impulse B",Vector)=(0,2,0,0)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Pigment); SAMPLER(sampler_Pigment);
        TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
        TEXTURE2D(_Plants); SAMPLER(sampler_Plants);
        TEXTURE2D(_Cuts); SAMPLER(sampler_Cuts);
        TEXTURE2D(_Chart); SAMPLER(sampler_Chart);
        TEXTURE2D(_East); SAMPLER(sampler_East);
        TEXTURE2D(_West); SAMPLER(sampler_West);
        TEXTURE2D(_Basin); SAMPLER(sampler_Basin);
        CBUFFER_START(UnityPerMaterial)
        float _Type,_Winter,_Reflection,_Patina,_Cavity,_Wear,_Flow,_Glow,_Seconds;
        float4 _Contact,_WakeA,_WakeB;
        CBUFFER_END
        struct Input {float4 p:POSITION; float3 n:NORMAL; float4 c:COLOR; float2 uv:TEXCOORD0; float2 ink:TEXCOORD1; float2 weight:TEXCOORD2; float2 chart:TEXCOORD3;};
        float Kick(float4 w,float3 p) {
            float d=p.x-w.x;
            return sign(d)*saturate(1.-abs(d)*.56)*saturate(1.-abs(p.z)*.43)*w.z*saturate(1.-w.y*2.56);
        }
        float3 World(Input v) {
            float3 p=TransformObjectToWorld(v.p.xyz);
            float t=_Seconds;
            if(_Type>=6 && _Type<=9) {
                float k=sin(p.x*3.17+p.z*1.96-t*2.23)+.22*sin(t*4.91+p.y*5.91);
                float g=sin(.86*t-p.z*.21-p.x*.77)*.5+.5;
                float wind=.037*k*(.37+g);
                float impulse=Kick(_WakeA,p)+Kick(_WakeB,p);
                p.x+=v.c.a*(wind+impulse*.38);p.y-=v.c.a*(wind*.34+abs(impulse)*.128);
            }
            if(_Type==15) {
                float k=v.uv.y;
                p.z+=.014*k*sin(v.uv.x*69.-t*6.3)*sin(8.*k-9.*t);
                p.x+=k*.01*sin(t*4.+v.uv.x*24.);
            }
            if(_Type==16) {
                float a=t*6.51+p.x*34.+p.z*12.29;
                p.y+=.008+.009*sin(a)+.005*sin(2.341*a);
                p.z+=.01*cos(a*1.531);
                // Match the two lift schedules. Retain a short foam tail as the gate closes.
                if(p.x>3.85){
                    float cycle=frac((t+(p.x<4.62?0.:21.))/36.)*36.;
                    float head=smoothstep(4.,7.,cycle)-smoothstep(14.39,17.49,cycle);
                    p.y=lerp(-.12,p.y,head);
                }
            }
            if(_Type==20) {
                float k=v.c.a;
                p.x+=k*(.11*sin(t*1.55+3.*k)+.062*sin(t*2.5+k*7.));
                p.y+=.039*sin(t*3.411+p.y*4.49);
            }
            if(_Type==24){
                p.y+=1.27*sin(t*.37+v.uv.x*9.61+p.z*.25);
                p.x+=1.52*sin(t*.21+v.uv.x*5.51);
            }
            return p;
        }
        ENDHLSL
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            Blend [_Src] [_Dst]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma shader_feature_local _VEGETATION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varying{float4 p:SV_POSITION;float3 ws:TEXCOORD0;float3 norm:TEXCOORD1;float2 uv:TEXCOORD2;float4 col:TEXCOORD3;float4 link:TEXCOORD4;float2 chart:TEXCOORD5;};
            Varying Vert(Input v){
                Varying o;o.ws=World(v);o.norm=TransformObjectToWorldNormal(v.n);
                o.p=TransformWorldToHClip(o.ws);o.uv=v.uv;o.link=float4(v.ink,v.weight);o.chart=v.chart;
                o.col=float4(pow(max(v.c.rgb,.002),2.2),v.c.a);return o;
            }
            float4 grain(float2 q){return SAMPLE_TEXTURE2D(_Weather,sampler_Weather,q);}
            float3 mineral(float2 q){return SAMPLE_TEXTURE2D(_Cuts,sampler_Cuts,q).rgb;}
            float3 perturb(float3 n,float3 p,float h){
                float3 dx=ddx(p),dy=ddy(p),s=cross(dy,n),r=cross(n,dx);
                float d=dot(dx,s);float3 g=sign(d)*(ddx(h)*s+ddy(h)*r);
                return normalize(n-clamp(g/max(abs(d),1.e-7),-.63,.63));
            }
            float2 random2(float2 uv){
                float3 p=frac(uv.xyx*float3(.1031,.103,.0973));
                p+=dot(p,p.yzx+33.33);return frac((p.xx+p.yz)*p.zy);
            }
            float3 hdr(float3 r,float3 p,float mip){
                float2 q=float2(atan2(r.x,r.z)*.159154943+.5,asin(clamp(r.y,-1,1))*.318309886+.5);
                float3 a=SAMPLE_TEXTURE2D_LOD(_West,sampler_West,q,mip).rgb;
                float3 b=SAMPLE_TEXTURE2D_LOD(_East,sampler_East,q,mip).rgb;
                return min(lerp(a,b,smoothstep(-3.6,3.6,p.x)),6.);
            }
            float3 sky(float3 dir,float t){
                float2 d=dir.xy/max(.14,abs(dir.z));
                float4 q=grain(d*float2(.896,2.82)+float2(t*.0015,.26));
                float grain2=grain(d*float2(3.31,8.8)+t*.00094).r;
                if(_Winter<.5){
                    float3 bg=lerp(float3(1.09,1.31,1.58),float3(.206,.529,.986),smoothstep(-.04,.45,dir.y));
                    return lerp(bg,1.76,smoothstep(.568,.85,q.r+.237*grain2)*.568);
                }
                float alt=smoothstep(-.045,.256,dir.y);
                float3 col=lerp(float3(.272,.404,.907),float3(.008,.025,.112),pow(alt,.51));
                col+=float3(.046,.092,.193)*smoothstep(.41,.856,q.r)*.322;
                float2 band=float2(d.x*.327,(d.y-.311*d.x)*5.91);
                float cloud=grain(band+float2(.11*t*.001,.033*q.a)).r;
                col+=smoothstep(.539,.82,cloud*.69+q.a*.218+grain2*.168)*float3(.21,.213,.28)*saturate(1-alt);
                float2 star=d*172.;float2 seed=random2(floor(star));
                float b=1-smoothstep(.017,.198,length(frac(star)-seed));
                col+=(.62+.38*cos(t*2.77+seed.y*45))*step(.948,seed.x)*b*smoothstep(.07,.255,d.y)*float3(.939,1.16,1.73);
                return col;
            }
            float3 lampGlow(float3 p,float3 n,float3 at,float size){
                float3 q=at-p;float d=length(q);return float3(1,.394,.089)*pow(saturate(1-d/size),2)*(.27+.73*saturate(dot(n,q/max(d,.01))));
            }
            #include "WaterAndIce.hlsl"
            half4 Frag(Varying i):SV_Target{
                float3 p=i.ws,base=i.col.rgb,n=normalize(i.norm),v=normalize(GetWorldSpaceViewDir(p));
                if(dot(n,v)<0)n=-n;
                float2 uv=i.uv;float t=_Seconds;float typ=_Type;
                float2 q=p.xy+p.z*float2(.314,.587);
                float2 r=p.xz+float2(.485,.26)*p.y;
                float4 a=grain(q*.438),b=grain(r*1.812),g=grain(q*4.535+r*.215);
                float alpha=1;
                if(typ==19)return half4(sky(-v,t),1);
                if(typ==21) {
                    float3 lit=base*_Glow*float3(8.114,4.761,3.546);
                    return half4(lit,1.);
                }
                if(typ==22) {
                    float rim=pow(1.-saturate(dot(n,v)),1.84);
                    float lit=saturate(dot(n,normalize(float3(-1.0,.61,.278))));
                    float rock=grain(q*.071).r;
                    float3 moon=lerp(float3(.027,.064,.223),float3(1.42,1.16,1.092),pow(lit,2)*(.39+rock*.871));
                    return half4(moon+rim*float3(.462,.514,.858),1.);
                }
                if(typ==23)return half4(base*.93,(.146+.219*uv.y)*smoothstep(-.08,.074,-v.y));
                if(typ==24) {
                    float edge=smoothstep(0,.21,uv.y)*(1-smoothstep(.135,.98,uv.y));
                    float ribbon=smoothstep(.0,.26,uv.x)*(1-smoothstep(.78,1,uv.x));
                    float f=grain(float2(uv.x*2.61-.024*t,uv.y*.052)).r;
                    float glow=grain(float2(uv.x*10.743-.049*t,uv.y*.078+.181)).g;
                    return half4(base*float3(1.17,1.53,1.27)*_Glow,edge*ribbon*(.109+.634*f+.217*glow));
                }
                if(typ==20){
                    float2 c=uv*2.-1.;float k=grain(p.xy*1.43-float2(.172,.592)*t).r;
                    return half4(float3(.62,.723,.94),saturate(.918-length(c)+k*.31)*(.262-.149*i.col.a)*(.536+k));
                }
                if(typ==30){
                    float2 c=uv*2.-1;float r2=dot(c,c);
                    clip(.986-r2);
                    float bloom=1-smoothstep(.4,.915,r2);
                    return half4(base*(.856+.418*bloom),.87);
                }
                #if defined(_VEGETATION)
                float4 spread=SAMPLE_TEXTURE2D_BIAS(_Plants,sampler_Plants,i.uv,-.541);
                clip(spread.a-.421);
                base*=.31+spread.r*1.263;
                #endif
                Light light=GetMainLight(TransformWorldToShadowCoord(p));
                float3 l=light.direction;float3 h=normalize(l+v);
                float shadow=saturate(light.shadowAttenuation);
                float3 key=lerp(float3(1.453,1.326,1.098),float3(.634,.694,1.074),_Winter);
                float3 bounce=lerp(float3(.288,.344,.45),float3(.228,.263,.417),_Winter);
                float2 op=i.link.xy/max(.00001,i.link.z);
                float4 paint=SAMPLE_TEXTURE2D_BIAS(_Pigment,sampler_Pigment,op,-.56);
                float3 blurred=SAMPLE_TEXTURE2D_BIAS(_Pigment,sampler_Pigment,op,1.48).rgb;
                float3 pigment=max(.0002,paint.rgb+(paint.rgb-blurred)*.249);
                float weight=saturate(i.link.w*_Patina);
                float3 shine=0;float occ=1.;float haze=0.;
                float3 atmosphere=lerp(float3(.653,.814,.85),float3(.531,.64,.984),_Winter);
                [branch] if(typ==13 || typ==14) return half4(basin(p,v,shadow,pigment,weight,t),1);
                if(typ==15 || typ==17 || typ==16){
                    return FallsColor(i,p,t,base,shadow,typ);
                }
                if(typ==4){
                    float3 refl=hdr(reflect(-v,n),p,1.33);
                    float edge=pow(1-saturate(dot(n,v)),3.5);
                    float grime=grain(q*2.08).r;
                    float3 glass=base*.157+refl*(.314+edge*.561)*_Reflection+.016;
                    return half4(glass,_Winter>.5?.094+.161*edge:.42+.256*edge+.093*grime);
                }
                if(typ<=3){
                    float4 co=SAMPLE_TEXTURE2D(_Chart,sampler_Chart,i.chart);
                    float lip=co.a;
                    occ=lerp(1.,.279+.493*co.r+.228*co.g,_Cavity);
                    shadow*=.662+.338*co.b;
                    float4 w=grain(p.xy*float2(1.66,.267)+p.z*.521);
                    if(typ==1 || typ==2){
                        float chipped=(1-smoothstep(.02,.094,g.b))*smoothstep(.51,.672,b.a);
                        float rough=.786+.142*w.r+.119*g.g;
                        float scuff=lip*(.13+.265*g.a+.326*chipped)*_Wear;
                        base*=rough-.12*chipped;
                        base=lerp(base,float3(.56,.579,.606),scuff*.526);
                        n=perturb(n,p,(g.r*.44+w.r*.19-lip*.39)*.00054);
                        float ndv=saturate(dot(n,v));
                        float3 refl=hdr(reflect(-v,n),p,5.38-.91*lip);
                        refl=refl/(1.+.42*max(refl.r,max(refl.g,refl.b)));
                        float3 f0=lerp(float3(.071,.079,.087),base,.214);
                        float3 f=f0+(1-f0)*pow(1.-ndv,4);
                        shine+=_Reflection*refl*f*(typ==1?.78:.523);
                        shine+=key*(pow(saturate(dot(n,h)),57)*.386+.051*lip)*shadow;
                    }else if(typ==3){
                        float fiber=grain(q*float2(5.663,.372)+.031*w.a).r;
                        float strip=grain(q*float2(11.523,.291)+w.r*.014).a;
                        base*=.539+.586*fiber+.24*strip+.16*lip;
                        n=perturb(n,p,.0024*(fiber+strip*.33));shine+=.063*lip;
                    }else{
                        float crack=(1-smoothstep(.009,.045,b.b))*g.a;
                        base*=.736+.29*b.r+.18*g.g-.38*crack;
                        n=perturb(n,p,.0018*(g.r+.536*b.a-crack));shine+=.045*lip;
                    }
                }
                if(typ==5){
                    float4 wood=grain(i.uv*float2(1.74,.243)+a.r*.074);
                    float groove=smoothstep(.036,.13,wood.b);
                    base*=.51+.436*wood.a+.22*groove+.164*g.g;
                    n=perturb(n,p,.019*(wood.a+.26*groove+.08*g.g));
                    occ=.487+.513*smoothstep(0,.85,p.y);
                }
                if(typ>=6 && typ<=9){
                    float scatter=saturate(.46+.65*abs(dot(n,l)));
                    shadow=lerp(.316,1,shadow);
                    float lightness=smoothstep(.173,.699,a.r*.714+b.a*.286);
                    float3 lit=base*(bounce+(.18+.77*scatter)*shadow*key)*(.77+.382*lightness);
                    if(typ==7)lit=lit*.737+base*.284+float3(.042,.011,.015);
                    if(typ==9) lit*=float3(.82,.891,1.113);
                    if(typ==8)lit*=1.137;
                    if(typ==6 || typ==8)lit*=.392+.534*smoothstep(-.09,.499,p.y);
                    float fog=1.-exp(-.016*max(p.z-6,0));
                    return half4(lerp(lit,atmosphere,fog*.91),1.);
                }
                if(typ==10 || typ==11 || typ==25 || typ==27 || typ==28){
                    float4 strata=grain(q*float2(.406,1.305)+.061*a.ra);
                    float3 c=mineral(q*.492+float2(.039,.053)*a.ra);
                    float breakage=(1.-smoothstep(.014,.072,a.b))*smoothstep(.268,.597,b.a);
                    float fine=(1.-smoothstep(.012,.047,strata.b))*g.a;
                    float k=a.r+.46*b.a+.168*g.g-.286*breakage-.218*fine-.295*(1.-c.r);
                    float up=smoothstep(.39,.884,n.y+.51*(a.a-.5));
                    if(typ==10){
                        n=perturb(n,p,.018*(k-.16*g.g));
                        base*=.771+.41*k-.149*breakage-.142*fine;
                        float3 shale=SAMPLE_TEXTURE2D(_Pigment,sampler_Pigment,lerp(float2(.238,.523),float2(.45,.605),_Winter)+.030*(frac(q*.218+.062*a.ar)-.5)).rgb;
                        base=lerp(base,shale,.231);
                        base=lerp(base,float3(.175,.196,.034),up*.54*(1.-_Winter)*a.a);
                        shine+=.041*up+.08*pow(1-saturate(dot(n,v)),3)*b.r;
                    }
                    if(typ==11){
                        base*=.271+.648*a.r+.264*g.a; n=perturb(n,p,.013*k);
                    }
                    if(typ==25){
                        float rim=pow(1-saturate(dot(n,v)),2.83);
                        base*=.893+.144*a.r+.062*g.g;
                        n=perturb(n,p,.006*(k-.16*g.g));
                        shine+=float3(.08,.107,.172)*rim+.581*smoothstep(.81,.93,g.g)*shadow;
                    }
                    if(typ==27 || typ==28){
                        float frost=smoothstep(.609,.758,a.a+.287*g.r);
                        n=perturb(n,p,.008*(k-.16*g.g));
                        float rim=pow(1.-saturate(dot(n,v)),2.73);
                        base*=.581+.462*k;
                        base=lerp(base,float3(.398,.694,.963),.22*frost);
                        shine+=float3(.089,.323,.783)*(.462*rim+.204*breakage+.123*fine+.04);
                        shine+=min(1.6,hdr(reflect(-v,n),p,3.476))*(.051+.19*rim)*_Reflection;
                        shine+=.211*pow(saturate(dot(n,h)),46)*shadow;
                        if(typ==28)shine+=float3(.07,.105,.147);
                    }
                    occ=.59+.41*smoothstep(-.094,.195,p.y);
                }
                if(typ==12 || typ==18 || typ==26){
                    n=perturb(n,p,.107*(a.a+.42*b.r));
                    float lightness=dot(n,l)*.412+.581;
                    float3 terrain=base*(.436+.803*lightness)*(.566+.76*a.r);
                    if(_Winter<.5 && typ==18)terrain*=float3(.486,.654,.535)+.31*grain(q*.091).a;
                    if(typ==26)terrain*=float3(.97,1.112,.833);
                    float hill=smoothstep(6.,125.,p.z);
                    float veil=lerp(.119,.641,hill);
                    float wisps=grain(q*float2(.031,.163)+float2(t*.0049,0)).r;
                    float fog=smoothstep(.42,.762,wisps)*smoothstep(15.,49.,p.z);
                    float3 valley=lerp(terrain,atmosphere,veil);
                    valley=lerp(valley,pigment*(.913+.218*lightness),weight);
                    valley=lerp(valley,atmosphere,fog*.312);
                    return half4(valley,1.);
                }
                float ndl=saturate(dot(n,l));
                if(typ==25)ndl=.26+.62*ndl;
                float3 litColor=base*(bounce+key*shadow*ndl);
                litColor=lerp(litColor,pigment*(.746+.239*ndl*shadow+.161*shadow),weight);
                litColor=(litColor+min(shine,1.78))*occ;
                if(_Winter<.5 && p.z<8.){
                    float damp=exp(-abs(p.y)*5.)*(1.-smoothstep(1.491,2.21,p.z));
                    litColor*=1.-.347*damp;
                    litColor+=float3(.177,.091,.031)*pow(saturate(1.-abs(dot(n,v))),5.72)*shadow;
                    litColor+=lampGlow(p,n,float3(6.013,1.675,1.982),1.43)*(.13+.41*base);
                }
                if(_Winter>.5 && p.z<7.){
                    float3 warm=lampGlow(p,n,float3(-5.003,1.497,1.572),1.529)*1.133;
                    warm+=lampGlow(p,n,float3(-1.469,.714,1.664),.938);
                    warm+=lampGlow(p,n,float3(-4.327,.497,1.239),.779);
                    warm+=lampGlow(p,n,float3(-5.679,.497,1.239),.779);
                    warm+=lampGlow(p,n,float3(-7.51,1.23,3.17),2.213)*2.545;
                    float cabin=smoothstep(2.29,2.59,p.z)*(1.-smoothstep(5.14,5.89,p.z))*smoothstep(-9.05,-8.78,p.x)*(1.-smoothstep(-6.32,-6.01,p.x))*smoothstep(.52,.809,p.y)*(1.-smoothstep(1.669,1.81,p.y));
                    float port=exp(-pow(abs(p.x+7.48)*.721,4.)-pow(abs(p.y-1.224)*2.09,4.))*smoothstep(1.99,2.33,p.z);
                    float vestibule=exp(-pow(abs(p.x+5.001)*1.591,2.)-pow(abs(p.y-1.02)*1.592,2.))*smoothstep(1.201,1.817,p.z);
                    float3 bulb=float3(1.38,.587,.139);
                    float seam=smoothstep(.02,.16,p.y);
                    litColor*=.647+.353*seam;
                    litColor+=.132*cabin*(.082+base);
                    float3 spot=lampGlow(p,n,float3(-1.469,.677,1.585),.479)+lampGlow(p,n,float3(-4.327,.472,1.182),.421)+lampGlow(p,n,float3(-5.679,.472,1.182),.421);
                    litColor+=.76*spot;
                    litColor=lerp(litColor,litColor*float3(1.242,.769,.42),saturate(port+cabin+vestibule));
                    litColor+=warm*(base+.063)*occ+bulb*((.63*cabin+.11*port+.29*vestibule)*(.246+1.04*base));
                }
                haze=1.-exp(-.0149*max(p.z-4,0));
                return half4(lerp(litColor,atmosphere,haze*.853),alpha);
            }
            ENDHLSL
        }
        Pass
        {
            Tags {"LightMode"="ShadowCaster"}
            ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex Cast
            #pragma fragment Shadow
            #pragma shader_feature_local _VEGETATION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct CastOut{float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
            CastOut Cast(Input v){
                float3 n=TransformObjectToWorldNormal(v.n);
                if(dot(n,_LightDirection)<0)n=-n;
                CastOut o;o.p=TransformWorldToHClip(ApplyShadowBias(World(v),n,_LightDirection));o.uv=v.uv;return o;
            }
            half4 Shadow(CastOut i):SV_TARGET{
                #if defined(_VEGETATION)
                clip(SAMPLE_TEXTURE2D(_Plants,sampler_Plants,i.uv).a-.431);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
}