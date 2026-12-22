Shader "AutumnGorge/Landscape"
{
    Properties
    {
        [HideInInspector]_Src("Source",Float)=1
        [HideInInspector]_Dst("Target",Float)=0
        [HideInInspector]_Write("Depth",Float)=1
        [NoScaleOffset]_Fault("Joint relief and skylight",2D)="white"{}
        [NoScaleOffset]_Pigment("Local mineral and foliage colour",2D)="white"{}
        [NoScaleOffset]_Weather("Strata and roughness",2D)="white"{}
        [NoScaleOffset]_Canopy("Leaf masks",2D)="white"{}
        [NoScaleOffset]_Workshop("Workshop  /  contact, shelter, sun, rolled edges",2D)="white"{}
        [NoScaleOffset]_AtPlatform("Station reflections",2D)="black"{}
        [NoScaleOffset]_OverMaples("Maple reflections",2D)="black"{}
        [NoScaleOffset]_InValley("Valley reflections",2D)="black"{}
        [NoScaleOffset]_UnderEaves("Maintenance bay reflections",2D)="black"{}
        _Reflection("Local reflection strength",Range(0,2))=1
        _Wear("Enamel wear",Range(0,2))=1
        _Cavity("Contact shading",Range(0,1))=1
        _Style("Surface",Float)=0
        _Pulse("Signal",Color)=(1,1,1,1)
        _Wake("Local wind",Vector)=(0,0,0,0)
        _Contact("Ground contact",Vector)=(0,8,0,8)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Fault); SAMPLER(sampler_Fault);
        TEXTURE2D(_Pigment); SAMPLER(sampler_Pigment);
        TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
        TEXTURE2D(_Canopy); SAMPLER(sampler_Canopy);
        TEXTURE2D(_Workshop); SAMPLER(sampler_Workshop);
        TEXTURE2D(_AtPlatform); SAMPLER(sampler_AtPlatform);
        TEXTURE2D(_OverMaples); SAMPLER(sampler_OverMaples);
        TEXTURE2D(_InValley); SAMPLER(sampler_InValley);
        TEXTURE2D(_UnderEaves); SAMPLER(sampler_UnderEaves);
        CBUFFER_START(UnityPerMaterial)
        float _Reflection, _Wear, _Cavity;
        float _Style;
        float4 _Pulse, _Wake, _Contact;
        CBUFFER_END
        struct Mesh {float4 pos:POSITION;float3 norm:NORMAL;float4 color:COLOR;float2 st:TEXCOORD0;float2 binding:TEXCOORD1;float2 mask:TEXCOORD2;float2 shop:TEXCOORD3;};
        float3 World(Mesh v) {
            float3 p=TransformObjectToWorld(v.pos.xyz);
            if(_Style==7 || _Style==8 || _Style==12 || _Style==13 || _Style==16) {
                float a=p.x*2.85+p.z*1.38-_Time.y*2.4;
                float wind=sin(a)*.029+sin(a*2.61+p.y*4)*.012+.014;
                float d=p.x-_Wake.x;
                float blast=sign(d)*_Wake.y*saturate(1-abs(d)*.57)*saturate(1-abs(p.z)*.31);
                p.x+=v.color.a*(wind+blast*.41);
                p.y-=v.color.a*(wind*.26+abs(blast)*.13);
            }
            return p;
        }
        ENDHLSL
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            ZWrite [_Write]
            Blend [_Src] [_Dst]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma shader_feature_local _CANOPY
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varying {float4 pos:SV_POSITION;float3 ws:TEXCOORD0;float3 norm:TEXCOORD1;float3 rgb:TEXCOORD2;float2 st:TEXCOORD3;float4 link:TEXCOORD4;float2 shop:TEXCOORD5;};
            Varying Vert(Mesh v){
                Varying o;
                o.ws=World(v);o.shop=v.shop;o.st=v.st;o.link=float4(v.binding,v.mask);
                if(_Style==9) o.st.x=v.color.a;
                o.pos=TransformWorldToHClip(o.ws);
                o.norm=TransformObjectToWorldNormal(v.norm);
                o.rgb=pow(max(v.color.rgb,.002),2.2);
                return o;
            }

            // Texture packing: large features, grit, fracture distance, canopy noise.
            float4 pattern(float2 uv) {return SAMPLE_TEXTURE2D(_Weather,sampler_Weather,uv);}
            float3 veinMap(float2 st){return SAMPLE_TEXTURE2D(_Fault,sampler_Fault,st).rgb;}
            float3 roughNormal(float3 n,float3 p,float ht){
                float3 dx=ddx(p),dy=ddy(p);
                float3 s=cross(dy,n),t=cross(n,dx);
                float det=dot(dx,s);
                float3 delta=sign(det)*(ddx(ht)*s+ddy(ht)*t);
                return normalize(n-clamp(delta/max(abs(det),.0000001),-.57,.57));
            }
            #include "GorgeSiding.hlsl"
            float3 FragColor(Varying i) {
                float3 p=i.ws,v=normalize(GetWorldSpaceViewDir(p)),n=normalize(i.norm);
                float3 base=i.rgb;
                float dist=max(0,p.z-5);
                float2 uv=p.xz+float2(.31,.83)*p.y;
                float2 rockUV=p.xy+float2(.62,.131)*p.z;
                float steep=smoothstep(.33,.91,abs(n.y));
                float3 sky=float3(.53,.69,1);
                float3 result=0;
                if(_Style==11) {
                    float2 st=-v.xy/max(.13,abs(v.z));
                    float2 drift=float2(_Time.y*.0018,.6);
                    float cloud=pattern(st*float2(1.12,3.06)+drift).r;
                    cloud+=.17*pattern(st*float2(3.6,8.2)+drift).a;
                    sky=lerp(float3(1.012,1.059,1.49),float3(.309,.468,1.307),smoothstep(-.265,.303,st.y));
                    result=lerp(sky,float3(1.27,1.395,1.675),smoothstep(.599,.84,cloud)*.351);
                }
                else if(_Style==4) {
                    float lamp=smoothstep(.68,.88,i.rgb.g)*smoothstep(.31,.38,i.rgb.b);
                    float fluorescent=step(1.5,p.y)*step(p.z,11.6)*smoothstep(6.81,8.11,abs(p.x))*lamp;
                    result=base*_Pulse.rgb*lerp(float3(5.45,3.196,2.197),float3(18.16,10.91,5.531),fluorescent);
                }else{
                Light L=GetMainLight(TransformWorldToShadowCoord(p));
                float3 sun=normalize(L.direction);
                float shadow=saturate((L.shadowAttenuation-.09)*1.1);
                float directLight=shadow;
                float3 h=normalize(sun+v);
                float3 bounce=float3(.331,.347,.472);
                float3 key=float3(1.51,1.233,.937);
                float3 shine=0;
                float occ=1;
                
                float3 indirect=0;
                float3 fog=float3(.278,.317,.528);
                float haze=0;
                float br=1;
                #if defined(_CANOPY)
                    half4 blade=SAMPLE_TEXTURE2D_BIAS(_Canopy,sampler_Canopy,i.st,_Style==10?-1.16:-.538);
                    clip(blade.a-(_Style==10?.544:.442));
                    br=blade.r*1.4+.16;
                #endif
                if(_Style==1) {
                    float2 q=p.xy+float2(.61,.44)*p.z;
                    float4 metal=pattern(q*.48),pit=pattern(q*1.73);
                    float g=metal.r*.59+metal.a*.28+pit.g*.13;
                    float rain=smoothstep(.55,.86,pattern(q*float2(3.42,.41)).a);
                    float erode=1.-smoothstep(.028,.088,metal.b);
                    base*=.68+.51*g+.21*pit.g;
                    float chin=smoothstep(-.35,.1,n.y);
                    occ*=.64+chin*.36;
                        float edge=(1-smoothstep(.017,.04,metal.b))*smoothstep(.44,.62,pit.a);
                        base*=1.09-.34*rain-.37*edge;
                        n=roughNormal(n,p,.0036*(pit.g-edge*.64+metal.a));
                        if(p.y>1.092 && p.x<-5){
                            base*=1.32;
                            indirect+=float3(.278,.216,.173)*(.467+.54*max(0,n.x));
                        }
                        if(p.x> -8 && p.x< -4 && p.y<1.095) {
                            base*=lerp(.698,1.37,saturate(n.y));
                            base*=.77+.38*metal.r;
                        }
                }
                if(_Style==2 || _Style==9){
                    bool nearby=_Style==2;
                    float factor=nearby?1.:.112;
                    float2 q=rockUV*factor;
                    float2 bed=nearby && abs(i.st.x)>.001 ? i.st:float2(q.x,q.y-.06*q.x);
                    float4 coarse=pattern(q*.32);
                    float4 mineral=pattern(q*.865+coarse.r*.039);
                    float4 chip=pattern(q*2.62);
                    float2 warped=bed+float2(.036,.089)*(coarse.ra-.5)+.012*mineral.ag;
                    float4 band=pattern(warped*float2(.152,1.19));
                    float4 fracture=pattern(q*float2(.245,.318)+.028*mineral.ra);
                    float cracks=(1-smoothstep(.007,.072,fracture.b))*smoothstep(.25,.569,coarse.a);
                    float fine=(1-smoothstep(.014,.055,mineral.b))*smoothstep(.421,.62,chip.a);
                    float fault=1-smoothstep(.012,.081,band.b);
                    float rib=smoothstep(.52,.63,band.r+.103*(mineral.r-.5));
                    float edge=smoothstep(.39,.59,band.a)*fault;
                    float strain=smoothstep(.536,.618,band.a+mineral.r*.083);
                    float speck=smoothstep(.66,.81,chip.a);
                    float height=coarse.r*.57+mineral.r*.296+chip.g*.148+band.r*.24-.47*cracks-.1*fine-.31*edge-.114*strain;
                    float3 baseN=n;
                    
                    if(nearby){
                        // Layer-space joint relief. The red and blue channels are a cut and its upturned lip.
                        float2 jointCoord=bed*float2(.348,.49)+.017*(mineral.ra-.5)+.006*chip.gr;
                        float3 joint=veinMap(jointCoord);
                        float3 crossJoint=veinMap(q*.718+.013*mineral.ra);
                        float veins=1.-joint.r;
                        float lip=saturate(joint.b-.864*veins);
                        float iron=step(.001,i.st.x);
                        float strata=bed.y+.038*(coarse.a-.5)+.016*(mineral.r-.5)+.008*chip.g;
                        float shelf=max(1.-smoothstep(.004,.019,abs(strata-1.063)),.84*(1-smoothstep(.002,.021,abs(strata-.839))));
                        float serration=1-smoothstep(.014,.069,fracture.b);
                        float teeth=(1-smoothstep(.022,.132,coarse.b))*smoothstep(.34,.53,mineral.r);
                        float ledge=smoothstep(1.057,1.092,strata);
                        float cap=steep*(.54+.42*mineral.r);
                        float3 oxide=base*float3(1.167,.806,.676);
                        float3 dust=base*float3(1.089,1.16,1.236);
                        float vein=smoothstep(.46,.55,band.r+.18*(coarse.r-.5)+.043*chip.a);
                        float3 sediment=lerp(oxide,dust,saturate(.27*vein+.65*ledge+.32*cap));
                        base=lerp(base*float3(1.15,1.12,1.19),sediment,iron);
                        float pale=smoothstep(.036,.061,abs(strata-1.172+.028*coarse.a));
                        base*=1.+iron*(.44-.48*pale);
                        float sed=frac(strata*6.18+.193*mineral.r+.126*coarse.a);
                        base*=lerp(1.,.55+.332*smoothstep(.016,.109,sed)+.28*sed,iron*.83);
                        base*=.536+.643*coarse.r+.277*chip.g+.162*band.a;
                        float growth=smoothstep(.682,.768,coarse.a*.53+mineral.a*.22+chip.a*.19+cap*.287);
                        float lichen=smoothstep(.649,.729,mineral.r*.682+chip.a*.268+chip.g*.074);
                        float moss=lerp(.47,1.43,chip.g)*(.64+coarse.r*.56);
                        base=lerp(base,float3(.125,.088,.012)*moss,growth);
                        base=lerp(base,float3(.411,.364,.201),lichen*smoothstep(.485,.63,mineral.a)*.788);
                        base+=float3(.154,.129,.076)*speck*smoothstep(.49,.61,chip.r);
                        float bevel=lip*.958+.32*crossJoint.b;
                        float cut=saturate(veins+.28*(1-crossJoint.r)+.77*shelf*iron+.49*teeth);
                        height+=bevel*.31-.73*cut-.17*serration;
                        n=roughNormal(n,p,.0072*height);
                        float patina=.638+.37*chip.g;
                        base*=1.-.181*strain-.093*serration;
                        float shelfEdge=1.-smoothstep(.015,.031,abs(strata-1.102));
                        base+=iron*float3(.136,.112,.091)*shelfEdge*mineral.a;
                        float chips=smoothstep(.618,.756,chip.a+.077*mineral.r)*smoothstep(.592,.807,chip.g);
                        base+=chips*float3(.217,.156,.084);
                        base*=1.+bevel*.54;
                        occ*=.58+.42*smoothstep(.012,.41,p.y);
                        occ*=1.-.697*cut;
                        float rim=pow(saturate(1.-abs(dot(v,n))),3.23);
                        float brow=saturate(.09+.91*n.y+.39*n.x);
                        shine=.232*pow(saturate(dot(h,n)),23)*float3(1,.74,.54)*(.51+chip.a);
                        float terrace=1.-smoothstep(-3.43,-.61,p.x);
                        float skylight=saturate(.59+.69*n.y+.23*n.x);
                        bounce=lerp(float3(.394,.397,.484),float3(.597,.522,.569),terrace);
                        bounce*=.68+.66*skylight;
                        key=float3(1.513,1.269,.987);
                        float hot=terrace*.082+.092;
                        shadow=lerp(shadow,1.,hot);
                        indirect+=float3(.016,.009,.005)*saturate(1.-baseN.y);
                        indirect+=float3(.529,.394,.251)*brow*patina*(.71*rim+.347*bevel+.34*smoothstep(.828,.951,dot(n,h)));
                        indirect+=float3(.179,.133,.083)*pow(saturate(dot(n,normalize(float3(.98,.48,-.55)))),9)*terrace*patina;
                    }else {
                        n=roughNormal(n,p,.048*height);
                        base=lerp(base*float3(.717,.753,.82),base*float3(1.184,1.109,1.027),rib);
                        base*=.53+.36*coarse.a+.19*chip.a;
                        float slant=pattern(q*float2(.61,.087)+.016*coarse.a).a;
                        float shelf=pattern(q*float2(.25,1.974)+.016*coarse.r).a;
                        float4 columns=pattern(q*float2(.41,.236)+.017*chip.g);
                        float recess=1.-smoothstep(.018,.126,columns.b);
                        float crest=1.-smoothstep(.016,.156,abs(columns.b-.195));
                        base*=1.-.491*recess-.236*smoothstep(.598,.678,shelf);
                        base+=float3(.19,.103,.061)*crest*smoothstep(.434,.656,coarse.a);
                        if(p.z>140) indirect+=float3(.041,.021,.015)*smoothstep(.641,.713,slant);
                        base*=.61+.661*slant;
                        float3 beds=veinMap(q*float2(.189,.257)+.017*coarse.a);
                        base*=1.-.63*(1.-beds.r)+.47*beds.b;
                        if(i.st.x>.78){
                            base*=1.048;
                            float facets=smoothstep(.21,.643,n.x+n.y*.71);
                            indirect+=float3(.305,.174,.107)*facets*(.26+.79*chip.r);
                        }
                        if(p.z>30. && p.z<80.)base+=float3(.096,.052,.032)*smoothstep(.615,.78,coarse.a);
                        occ*=.729+.436*smoothstep(.36,.57,slant);
                        if(i.st.x>.78)occ*=.874+.16*max(0,n.x);
                    }
                    occ*=saturate(1.-.61*cracks-.234*fine-.56*edge);
                }
                if(_Style==14){
                    // Smooth variation on the cushion scale and a separate fine-grain layer. Avoid projected
                    // streaks on the cap by interpolating three world-aligned projections.
                    float3 a=abs(n);a*=a;a/=max(.0001,dot(a,float3(1,1,1)));
                    float4 cushion=pattern(p.xy*.963)*a.z+pattern(p.zy*.963)*a.x+pattern(p.xz*.963)*a.y;
                    float4 grain=pattern(p.xy*3.35)*a.z+pattern(p.zy*3.35)*a.x+pattern(p.xz*3.35)*a.y;
                    float3 flat=base;
                    base*=.49+.57*cushion.r+.37*cushion.a+.263*grain.a;
                    float light=pow(saturate(1-abs(dot(n,v))),2.3);
                    bounce=float3(.467,.453,.532);
                    key=float3(1.54,1.25,.823);
                    shadow=lerp(shadow,1.,.317);
                    if(flat.b>.064){base=flat*(1.08+.66*grain.g);}
                    indirect+=float3(.269,.186,.064)*light*saturate(n.y+.32*n.x)*(.63+grain.g);
                    indirect+=float3(.018,.011,.002)*grain.a;
                    occ*=.81+.17*n.y;
                }
                if(_Style==5) {
                    float2 q=p.xz;
                    float4 loam=pattern(q*.278);
                    float4 scuff=pattern(q*float2(.588,1.83)+loam.g*.02);
                    float4 dust=pattern(q*2.49);
                    float grit=pattern(q*6.61).r;
                    float chip=(1-smoothstep(.018,.109,scuff.b))*smoothstep(.34,.56,loam.a);
                    float stone=smoothstep(.57,.731,scuff.a*.43+dust.r*.43+loam.r*.19);
                    float sand=smoothstep(.48,.71,loam.a*.6+scuff.a*.39);
                    n=roughNormal(n,p,.0012*(scuff.g*.45+dust.a*.34-chip*.71+stone*.54+grit*.38));
                    base=lerp(base*float3(.81,.696,.65),base*float3(1.24,1.12,1.02),loam.r);
                    base=lerp(base,float3(.211,.135,.108),sand*.48);
                    base=lerp(base,float3(.287,.178,.152)*(.717+.49*grit),stone*.51);
                    base*=(.83+dust.g*.17+scuff.g*.15)*(.914+.142*grit)*(1-.22*chip);
                    float2 drift=float2(.0031*sin(_Time.y*.572+q.y),.0017*sin(_Time.y*.873+q.x));
                    float2 slope=float2(q.x-.342*q.y,q.y+.082*q.x);
                    float mottling=pattern(slope*float2(.159,.186)+drift).r;
                    float gaps=veinMap(slope*float2(.17,.189)+float2(.317,.387)+drift).g;
                    float tips=veinMap(slope*float2(.372,.282)+float2(.136,.63)+drift*2.7).g;
                    float shafts=smoothstep(.449,.711,mottling);
                    float sprays=saturate(.697*gaps+.467*tips);
                    float dapples=smoothstep(.393,.792,sprays+.035*shafts);
                    float laneEdge=smoothstep(.583,1.233,q.y);
                    float pools=smoothstep(.281,.761,mottling+.311*gaps+.096*tips);
                    float indirectSun=saturate(.951*dapples+.088*shafts+.147*tips)*(.643+.357*pools);
                    shadow*=saturate(.016+indirectSun+laneEdge*laneEdge*.969);
                    occ*=1-.328*smoothstep(1.04,1.393,q.y);
                    occ*=.617+.383*directLight;
                    [unroll]for(int m=0;m<2;m++){
                        float2 foot=m==0?_Contact.xy:_Contact.zw;
                        float2 d=(q-float2(foot.x-.078,0))*float2(1.6,3.7);
                        occ*=1.-.43*exp(-dot(d,d)*2.5)*saturate(1-foot.y*3.);
                    }
                    float track=pattern(q*float2(.432,1.109)).a;
                    base*=.76+.346*track;
                    float smallGaps=veinMap(q*float2(.372,.296)+.53+drift*1.56).g;
                    shadow=lerp(shadow,directLight,saturate(.369*smallGaps*shafts+.326*laneEdge));
                    float thin=1.-smoothstep(.007,.046,pattern(q*float2(.131,.351)+.021*scuff.r).b);
                    base*=1.-thin*.34*smoothstep(.41,.573,dust.a);
                    base*=1.-.31*smoothstep(.672,.719,track)*smoothstep(.38,.67,loam.r);
                    float glint=smoothstep(.651,.759,dust.r)*smoothstep(.565,.71,scuff.g);
                    base+=glint*float3(.134,.101,.069);
                    bounce=float3(.296,.326,.451);
                    key=float3(3.681,3.331,2.734);
                    shine=.083*pow(saturate(dot(n,h)),10);
                }
                if(_Style==6) {
                    float2 q=abs(i.st.x)>.001?i.st:float2((p.x+p.z*.63),p.y);
                    float4 coarse=pattern(q*float2(1.31,.29));
                    float4 bark=pattern(q*float2(4.6,.59)+coarse.rr*.115);
                    float4 grain=pattern(q*float2(9.93,1.21)+bark.rr*.064);
                    float split=(1-smoothstep(.011,.176,bark.b))*smoothstep(.29,.671,coarse.a);
                    n=roughNormal(n,p,.009*(coarse.r+bark.a*.49+.31*grain.r-.64*split));
                    base*=.54+1.58*bark.r+.533*grain.a;
                    float rim=pow(1.-saturate(abs(dot(n,v))),3.2);
                    indirect+=float3(.273,.193,.121)*saturate(.34+n.x+n.y)*rim*(grain.r+.44);
                    if(p.y>.947 && p.x<2.)indirect+=float3(.036,.027,.017)*step(.24,bark.a);
                    base*=1-.63*split;
                    float lichen=smoothstep(.53,.74,coarse.a*.69+grain.a*.38)*saturate(1.77-p.y);
                    base=lerp(base,float3(.087,.069,.01),lichen);
                    shine=float3(.277,.191,.092)*pow(saturate(dot(h,n)),14)*bark.r;
                    indirect+=float3(.089,.067,.043)*smoothstep(.52,.845,grain.a)*bark.g;
                    if(p.y>.61 && p.x>2.)indirect+=float3(.226,.153,.055)*smoothstep(.64,.889,grain.r)*saturate(rim+.26*n.x);
                    
                    occ*=.67+.33*smoothstep(0,.58,p.y);
                }
                if(_Style==1) {
                    float front=saturate(-n.z);
                    float right=saturate(n.x);
                    float top=saturate(n.y);
                    float fresnel=pow(1-saturate(abs(dot(n,v))),3);
                    float3 amber=float3(1,.721,.493);
                    float3 led=float3(1,.812,.682);
                    float canopy=1.-smoothstep(6.3,11,p.z);
                    float wall=1.-smoothstep(-7.5,-5.,p.x);
                    float roof=saturate(.7+.39*front-.18*n.y);
                    float longLight=exp(-1.671*abs(p.y-3.668)-.357*abs(p.z-4.04));
                    float south=exp(-1.863*abs(p.y-2.428)-.33*abs(p.z-5.611));
                    float lamps=roof*(longLight*wall+south*smoothstep(7.3,9.87,p.x));
                    float4 grain=pattern((p.xy+p.z*.434)*.728);
                    float3 patina=.71+.537*grain.g;
                    float rim=saturate(.061+.97*right+.62*top);
                    bounce*=1.136;
                        float pool=smoothstep(.017,1.066,p.y)*wall;
                        indirect+=led*(.106*lamps+.111*rim*pool)*patina;
                        if(p.y<1.132 && p.x< -2.51){
                            indirect+=amber*(.041+.179*top+.132*right)*(.352+1.039*grain.r);
                            base*=float3(1.198,1.116,1.09)*(.711+.534*grain.a);
                            if(p.z>2.85)base*=.683;
                        }
                        if(p.y>1.126 && p.x< -5.61){
                            base*=float3(1.072,1.062,1.084);
                            indirect+=led*(.203*right+.034*front);
                        }
                }
                float lit=saturate(dot(sun,n));
                if(_Style==7 || _Style==8 || _Style==10 || _Style==12 || _Style==13){
                    float fl=abs(dot(sun,n));
                    shadow=lerp(.231,1,shadow);
                    lit=.34+.46*fl;
                    
                    if(_Style==10){
                        float2 canopy=p.xy/(p.z+7.1);
                        float d=pattern(canopy*8.78).a;
                        float light=pattern(canopy*17.22).r;
                        br*=.738+.432*light;
                        float tips=saturate((br-.373)*1.68);
                        indirect+=float3(.089,.053,.022)*tips;
                        lit=.177+.871*smoothstep(.296,.702,d);
                        shadow=1;
                        bounce=float3(.287,.296,.417);
                        base*=float3(1.584,1.546,1.176);
                    }
                    if(_Style==13 || _Style==8){
                        lit=.405+.366*fl;
                        float height=smoothstep(.014,.33,p.y);
                        occ*=.437+.64*height;
                        if(_Style==13 && i.st.x>.75 && i.st.y<.5)br*=.967;
                        if(_Style==13 && i.st.x>.25 && i.st.x<.5 && i.st.y>.75){occ*=.63;br*=.83;}
                        base*=float3(1.213,1.045,.975);
                        if(i.st.y>.75 && i.st.x<.25)indirect+=float3(.046,.035,.026)*smoothstep(.529,.963,br)*height*br;
                        if(_Style==8 || (_Style==13&&i.st.y>=.25&&i.st.y<.5)){
                            float field=smoothstep(.18,.69,pattern(rockUV*.23).a);
                            float stem=pow(saturate(height),2.721);
                            indirect+=float3(.182,.122,.068)*field*br*stem;
                            lit*=.583+.61*field;
                            float life=smoothstep(.124,.796,p.y);
                            base=lerp(base*float3(.631,.491,.392),base*float3(1.195,1.147,1.051),life);
                            if(_Style==8)indirect+=life*float3(.113,.083,.046)*fl;
                        }
                    }
                    if(_Style==12 || _Style==7){
                        if(i.st.y>.23 || i.st.x>.5)lit+=.24;
                        float back=pattern(rockUV*.44).r;
                        lit*=.57+.74*back;
                        if(p.z>2.6 && p.y>1.3){
                            indirect+=float3(.035,.016,.013)*br;
                            base*=float3(1,.86,.92);
                        }
                        if(p.y<.07){lit=.78;shadow*=.69+.31*smoothstep(-1.,1.4,p.z);}
                        base*=float3(.938,1.039,1.073);
                        float leaf=smoothstep(.44,.761,back)*saturate(n.y*.389+.77);
                        indirect+=float3(.061,.043,.028)*br*leaf;
                        if(p.y<.7 && p.z<2.)base*=float3(.501,.706,.709);
                    }
                    base*=br;
                    shine+=.081*base*(1-fl);
                }
                if(_Style==16) {
                    float along=abs(dot(n,sun));
                    float area=pattern(p.xy*.34+p.z*.053).r;
                    float flare=pow(saturate(dot(v,reflect(sun,n))),14);
                    float side=dot(n,float3(.25,.434,-.316));
                    float amber=smoothstep(.085,.269,base.g);
                    float scatter=smoothstep(.226,.757,area);
                    lit=(.271+.39*along+.21*scatter+.183*side)*(.89+.224*amber);
                    shadow=.546+.454*shadow;
                    key=float3(1.51,1.193,.931);
                    bounce=float3(.391,.429,.537);
                    shine+=float3(.423,.271,.146)*flare;
                    indirect+=float3(.039,.019,.013)*scatter;
                    base*=lerp(float3(1.073,1.189,1.115),float3(1.164,1.237,.965),amber);
                }
                float3 color=base*(bounce*(.84+n.y*.16)+key*lit*shadow)+shine*shadow+indirect;
                color*=occ;
                if(_Style==9 || _Style==10 || dist>8) {
                    float altitude=(p.y-1.65)/(p.z+7.1);
                    float low=1.-smoothstep(-.143,.134,altitude);
                    float farRidge=smoothstep(45,157,dist);
                    float backlight=1.-smoothstep(.174,.5,abs(p.x/(p.z+7.1)-.13));
                    fog=lerp(float3(.271,.316,.517),float3(.336,.427,.847),farRidge);
                    fog=lerp(fog,float3(.435,.551,.971),smoothstep(175,279,dist));
                    haze=.144+.283*smoothstep(6,48,dist)+.171*smoothstep(52,127,dist)+.273*smoothstep(181,269,dist);
                    if(_Style==9||_Style==10){
                        if(_Style==9 && i.st.x>.78){
                            haze=.384+.113*smoothstep(141,217,dist);
                            fog=float3(.266,.293,.484);
                            fog+=float3(.231,.215,.244)*low;
                        }else if(dist>70. && dist<130.){
                            fog+=float3(.063,.043,.046);
                        }
                        if(_Style==10)haze=max(.276,haze*.891);
                        if(_Style==9 && i.st.x>.32 && i.st.x<.716){
                            haze=.607; fog=float3(.351,.479,1.124);
                            color+=float3(.286,.166,.059)*smoothstep(.056,.821,n.y+n.x*.317);
                        }
                        if(_Style==9 && i.st.x>.32 && i.st.x<.716 && p.z>171.)haze=.741;
                        color=lerp(color,fog,haze);
                        color+=float3(.068,.057,.064)*low*backlight;
                    }else{
                        if(_Style<5 || _Style==15)haze*=.253+.284*smoothstep(21,72,dist);
                        color=lerp(color,fog,haze);
                    }
                }
                float lift=1.-smoothstep(.025,.4,dot(color,float3(.33,.39,.28)));
                color+=float3(.011,.008,.012)*lift;
                color*=1.113;
                float3 litColor=1.115*color+max(0.,color-.467)*.23;
                // Pigment is bound to mesh UVs at the bind pose. Moving parts and wind retain their local patterns.
                float2 st1=i.link.xy/max(.001,i.link.z);
                float2 atPixel=float2(st1.x*2144,(1.-st1.y)*603);
                float mixAmount=i.link.w*smoothstep(0,.006,min(st1.x,1-st1.x))*smoothstep(0,.031,min(st1.y,1-st1.y));
                float3 swatch=SAMPLE_TEXTURE2D_BIAS(_Pigment,sampler_Pigment,st1,-.46).rgb;
                float3 avg=SAMPLE_TEXTURE2D_LOD(_Pigment,sampler_Pigment,saturate(st1),2.49).rgb;
                float3 ink=max(.001,swatch+(swatch-avg)*.151);
                float red=swatch.r,green=swatch.g,blue=swatch.b;
                float value=dot(swatch,float3(.26,.63,.11));
                float warmth=red-blue;
                float3 originalN=normalize(i.norm);
                float crest=saturate(dot(originalN,sun));
                float strength=1;
                float3 dLight=1;
                float gold=smoothstep(.047,.131,green-blue);
                float treeRed=smoothstep(.066,.19,red-green*2.06);
                float reflected=.078+.29*saturate(originalN.y);
                if(_Style==2 || _Style==14){
                    float alpine=smoothstep(1106,1251,atPixel.x);
                    float edge=smoothstep(.029,.84,saturate(originalN.y*.97+originalN.x*.317));
                    float rim=pow(1-saturate(abs(dot(originalN,v))),4.06);
                    float chip=smoothstep(.17,.53,value)*(.219+.777*edge);
                    float3 fleck=float3(1,.788,.524);
                    mixAmount*=1-smoothstep(.026,.099,blue-red);
                    mixAmount*=1-.774*smoothstep(.117,.33,abs(swatch.g-avg.g))*gold*(1-alpine);
                    mixAmount*=1-.63*smoothstep(431,463,atPixel.y);
                    float up=smoothstep(-.71,.991,originalN.y+.51*originalN.x);
                    strength=.879+.171*up+.101*crest+.117*directLight;
                    if(_Style==14){
                        strength=.792+.227*up+.147*directLight+.132*crest;
                        ink*=float3(.962,.947,1.);
                        mixAmount=min(.781,mixAmount);
                        litColor=litColor*.771+fleck*(.142*rim*edge+.071*chip);
                    }else{
                        ink*=float3(1.036,1.021,1.026);
                        litColor=min(litColor,float3(1.777,1.555,1.333));
                    }
                    ink+=fleck*(.047*chip+.067*edge*rim);
                    dLight*=.834+.209*smoothstep(.059,.98,occ);
                    float4 grit=pattern(rockUV*2.737);
                    float4 flecks=pattern(rockUV*.971+.017*grit.ra);
                    float seam=(1.-smoothstep(.014,.063,flecks.b))*smoothstep(.282,.644,grit.r);
                    float pale=smoothstep(.582,.763,grit.a)*smoothstep(.37,.674,flecks.a);
                    ink+=float3(.088,.072,.052)*pale;
                    ink*=.79+.346*grit.g+.149*flecks.g-.24*seam;
                }else if(_Style==5){
                    mixAmount*=smoothstep(461,482,atPixel.y)*(1.-smoothstep(537,585,atPixel.y)*max(1-smoothstep(200,359,atPixel.x),smoothstep(1864,2077,atPixel.x)));
                    float local=directLight;
                    [unroll]for(int j=0;j<2;j++){
                        float2 foot=j==0?_Contact.xy:_Contact.zw;
                        float2 dist2=(p.xz-float2(foot.x-.07,0))*float2(1.41,3.78);
                        local*=1.-.86*exp(-dot(dist2,dist2)*1.996)*saturate(1-foot.y*2.94);
                    }
                    float2 cast=p.xz*float2(.179,.254);
                    float breeze=.009*sin(p.x*1.67+_Time.y*.87);
                    float scatter=veinMap(cast+breeze).g-veinMap(cast).g;
                    strength=(.524+.623*local)*(.981+scatter*.326+.081*shadow);
                    dLight*=float3(1.019,1.015,1.016);
                }else if(_Style==9 || _Style==10){
                    // Non-landscape colours and rigging are excluded from the mineral and crown palettes.
                    float x=atPixel.x,y=atPixel.y;
                    float moving=1-smoothstep(0.,17.,max(568.-x,max(x-816.,max(80.-y,y-289.))));
                    float skyRig=1.-smoothstep(0.,18.,max(1217.-x,max(x-1477.,max(124.-y,y-249.))));
                    float wires=smoothstep(13.,29.,abs(y-lerp(98.+(x-720.)*.24,204.,smoothstep(940.,1218.,x))));
                    mixAmount*=(1.-max(moving,skyRig))*lerp(wires,1,smoothstep(1253,1294,x));
                    mixAmount*=1.-smoothstep(1113.,1153.,x)*(1.-smoothstep(31.,64.,y));
                    mixAmount*=1.-smoothstep(1388.,1415.,x)*(1.-smoothstep(138.,163.,y));
                    mixAmount*=1.-smoothstep(1431.,1527.,x);
                    mixAmount*=smoothstep(691.,734.,x);
                    mixAmount*=1.-smoothstep(368.,418.,y);
                    if(x<1042 && y>288)mixAmount=0;
                    if(x<813 && y<133)mixAmount=0;
                    float line1=97+(x-734)*.283;
                    float line2=117+(x-734)*.186;
                    float noCable=smoothstep(3.,14.,min(abs(y-line1),abs(y-line2)));
                    if(x>693 && x<1242)mixAmount*=lerp(noCable,smoothstep(2.,14.,abs(y-192)),smoothstep(895,1131,x));
                    if(x>1211 && x<1488 && y<220 && y>151)mixAmount*=smoothstep(.044,.181,value);
                    mixAmount*=1.-treeRed;
                    if(x>1398&&y<184)mixAmount*=1.-gold;
                    if(y<153 && x<965)mixAmount*=1-smoothstep(.14,.325,blue-red);
                    if(x>1173 && x<1560 && y<293 && y>95 && blue>.495)mixAmount*=.14;
                    if(value<.052)mixAmount*=.116;
                    if(_Style==10)mixAmount*=.68+.28*gold;
                    strength=1.071+.094*crest;
                    litColor*=float3(.941,.96,1.006);
                }else if(_Style==6){
                    mixAmount*=1-smoothstep(.032,.137,blue-red);
                    mixAmount*=1-.7*gold;
                    mixAmount*=1-.64*treeRed;
                    strength=.933+.186*crest+.131*shadow;
                }else if(_Style==8 || _Style==13 || _Style==12 || _Style==16){
                    if(_Style==12 || _Style==16)mixAmount*=max(gold,treeRed);
                    else mixAmount*=smoothstep(.004,.092,warmth);
                    strength=.77+.38*br+.139*crest;
                }else if(_Style==1){
                    float4 cavity=WorkshopAt(i.shop);
                    litColor*=.679+.224*cavity.r+.097*cavity.g;
                    mixAmount=0;
                    if(p.z>8.81 && p.x< -2.99){
                        float saffron=smoothstep(.116,.326,i.rgb.r-i.rgb.b);
                        litColor=litColor/(1.+.523*litColor);
                        litColor*=float3(.98,.834,.754)+float3(.112,.124,.188)*(1.-saffron);
                        litColor+=float3(.027,.018,.007)*pow(1-saturate(abs(dot(n,v))),3);
                    }
                    if(p.x>8.2)litColor/=(1.+.726*litColor);
                    if(_Style==1 && p.x< -5.51){
                        float4 spatter=pattern(p.xy*1.267+p.z*.624);
                        float4 aggregate=pattern(p.xy*2.836+p.z*.218);
                        float join=(1.-smoothstep(.019,.136,spatter.b))*smoothstep(.391,.576,aggregate.g);
                        float cracked=1.-veinMap(p.xy*float2(.216,.264)+.011*spatter.ra).r;
                        litColor*=.672+.366*spatter.g+.279*aggregate.g-.334*join;
                        litColor*=1.-.197*cracked;
                        if(p.y<1.135)litColor*=float3(1.124,1.078,1.065);
                    }
                }
                // Preserve the model's key light, bounce and cast shadows, and add its surface-specific patina.
                float3 finish=ink*strength*dLight;
                float3 light=lerp(litColor,finish,saturate(mixAmount));
                // Keep the warm key off the walls of the gorge. The sky lights the shadow side.
                if(_Style==9||_Style==10){
                    float high=smoothstep(-.094,.086,(p.y-1.65)/(p.z+7.1));
                    float sunPatch=smoothstep(.29,.691,value)*gold;
                    float3 valley=light*float3(.838,.971,1.072)+float3(.012,.008,.044);
                    float3 ridges=light*float3(1.056,1.071,1.163)+float3(.007,.011,.033);
                    light=lerp(valley,ridges,high);
                    light+=float3(.083,.058,.041)*sunPatch;
                }
                if(_Style==16||_Style==13||_Style==12||_Style==8||_Style==7){
                    float crown=smoothstep(1.333,3.,p.y)*smoothstep(2.13,5.01,p.x);
                    float copper=smoothstep(.059,.157,light.r-light.g);
                    float orchard=1.-smoothstep(.32,2.91,p.x);
                    float crimson=orchard*copper*smoothstep(.574,1.193,p.y);
                    float back=saturate(.62+.45*n.x+.16*n.y);
                    float lum=dot(light,float3(.27,.62,.11));
                    light*=lerp(float3(1,1,1),float3(1.435,1.392,.872),crown);
                    light+=float3(.194,.091,.014)*crown*back*smoothstep(.165,.463,lum);
                    float mottled=smoothstep(.233,.741,pattern(p.xy*.419+p.z*.253).r*.882+directLight*.243);
                    light=lerp(light,light*float3(1.156,1.092,1.179)*(.697+.619*mottled)+float3(.017,.011,.025),crimson);
                    light+=float3(.061,.024,.009)*crimson*smoothstep(.641,.929,br)*mottled;
                }
                if(_Style==6){
                    light*=float3(1.019,.997,.862);
                    float streak=smoothstep(.43,.69,pattern(float2(p.x*1.1,p.y*.411)+p.z*.395).r);
                    light+=float3(.037,.026,.009)*streak*smoothstep(5.5,7.839,p.x)*saturate(1.43-dot(n,v)*1.34)*saturate(n.y+.259);
                }
                if(_Style==5){
                    light*=float3(1.028,1.041,1.022);
                    // Feather the sunlit threshold into the ground beyond the metal sill.
                    float2 d=p.xz-float2(8.533,3.662);
                    float gate=exp(-dot(d*float2(1.73,2.74),d*float2(1.73,2.74)));
                    float openings=veinMap(p.xz*float2(.384,.441)+float2(.643,.535)).g;
                    light+=float3(1.273,.799,.517)*gate*smoothstep(.18,.838,openings+.112)*saturate(n.y);
                }
                if(_Style==1)light*=float3(1.022,1.021,1.049);
                result=min(light,5.8);
                }
                return result;
            }
            half4 Frag(Varying i):SV_Target {
                half4 target=0;
                [branch]if(_Style==0||_Style==15||_Style==3||(_Style==1&&i.st.x>1.75))
                    target=WorkshopFinish(i);
                else target=half4(FragColor(i),1.);
                return target;
            }
            ENDHLSL
        }
        Pass
        {
            Tags {"LightMode"="ShadowCaster"}
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Cast
            #pragma shader_feature_local _CANOPY
            #pragma fragment Shadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct CastOut{float4 pos:SV_POSITION;float2 st:TEXCOORD0;};
            CastOut Cast(Mesh v){
                float3 n=TransformObjectToWorldNormal(v.norm);
                CastOut o;o.pos=TransformWorldToHClip(ApplyShadowBias(World(v),n,_LightDirection));o.st=v.st;return o;
            }
            half4 Shadow(CastOut i):SV_TARGET{
                #if defined(_CANOPY)
                clip(SAMPLE_TEXTURE2D(_Canopy,sampler_Canopy,i.st).a-.43);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
}
