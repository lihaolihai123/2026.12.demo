Shader "Cloude/Moon Court"
{
 SubShader
 {
  Tags { "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Cull Off ZWrite Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
   struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
   Varyings vert(float3 vertex:POSITION,float2 uv:TEXCOORD0)
   {
       Varyings o;
       o.pos=TransformObjectToHClip(vertex);
       o.uv=uv;
       return o;
   }
   float4 _View, _Feet, _Power;
   float hash(float2 p)
   {
       float3 q=frac(p.xyx*float3(.1031,.103,.0973));
       q+=dot(q,q.yzx+33.33);
       return frac((q.x+q.y)*q.z);
   }
   float valueNoise(float2 p)
   {
       float2 i=floor(p), f=frac(p);
       f=f*f*(3.-2.*f);
       return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                   lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
   }
   float stroke(float d,float w) {return 1.-smoothstep(w,w+.0015,abs(d));}
   float3 ridge(float3 sky,float2 p,float seed,float3 ink)
   {
       float x=p.x+seed;
       float h=.18*valueNoise(float2(x*6,seed))+.065*valueNoise(float2(x*18,seed))+
               .028*valueNoise(float2(x*44,seed))+.014*valueNoise(float2(x*134,seed));
       return lerp(sky,ink+max(0,h-p.y)*.41,1-smoothstep(h,h+.001,p.y));
   }
   float3 tower(float3 sky,float2 p)
   {
       float x=abs(p.x);
       if (x>.125 || p.y<0 || p.y>.43) return sky;
       float level=floor(p.y/.064), t=frac(p.y/.064);
       float r=.105-level*.011;
       if(level<5)
       {
           float roof=.52+.31*pow(saturate(x/r),3)+.34*max(0,1-x/r*2);
           if(x<r*.48 && t<.87)
           {
               sky=float3(.106,.107,.205);
               if(t>.12 && t<.38 && frac(x*143)>.36) sky=float3(.99,.59,.28)*(.68+.32*hash(float2(floor(x*143),level)));
           }
           if (x<r && abs(t-roof)<.22*(1-x/r)+.04)
               sky=t>roof+.13*(1-x/r)?float3(.52,.31,.29):float3(.09,.09,.17);
       }
       else if(x<max(.0018,.054-(p.y-.32)*.90)) sky=float3(.095,.095,.18);
       if(x<.002 && p.y>.3) sky=float3(.11,.1,.18);
       return sky;
   }

   float3 court(float2 p,float3 col)
   {
       float x=p.x, y=p.y;
       float3 gold=float3(.99,.66,.32);
       // Lacquer rail and repeating lantern posts.
       float post=abs(frac(x/3.62)-.5)*3.62;
       if (y>.31 && y<.67)
       {
           if (abs(y-.52)<.026 || abs(y-.38)<.018 ||
               (frac(x*4)>.88 && y<.52)) col=float3(.16,.104,.185);
           if (abs(y-.545)<.004 || abs(y-.40)<.003) col=gold*.75;
           if(post<.065) col=float3(.12,.09,.16);
           if(post<.08 && (abs(y-.62)<.018 || abs(y-.36)<.022)) col=gold*.76;
       }
       float2 lamp=float2(post,y-.77);
       col+=float3(1,.39,.105)*.78*exp(-length(lamp)*10);
       if(abs(lamp.y)<.115 && post<.068) col=lerp(gold,float3(1,1,.81),1-post*13);
       if(abs(abs(lamp.y)-.115)<.014 && post<.087) col=.16;
       if(abs(lamp.y-.153+post*.55)<.019 && post<.116) col=float3(.12,.09,.16);
       if(y>.31) return col;

       float2 tile=float2(x/(1.-.42*y),y*5);
       tile.x+=floor(tile.y+.5)*.5;
       float2 edge=abs(frac(tile+.5)-.5);
       float g=valueNoise(float2(x*6,y*160));
       col=lerp(float3(.07,.067,.14),float3(.26,.22,.35),saturate(y+.7));
       col+=.04*g+.024*hash(floor(tile+.5));
       col+=gold*.29*exp(-abs(x)*1.8)*(.5+g)*saturate(y+.65);
       col*=1.-smoothstep(.486,.5,max(edge.x,edge.y))*.47;
       col+=gold*(stroke(y-.285,.006)+stroke(y+.38,.004)+stroke(y+.403,.002))*.7;
       float2 ring=float2(x,y*5.2);
       float r=length(ring);
       float angle=atan2(ring.y,ring.x);
       float petals=cos(8.*angle);
       col+=gold*.57*(stroke(r-1.63,.009)+stroke(r-1.70,.005)+stroke(r-.47,.011)
                     +stroke(r-1.04-petals*.39,.011)+stroke(r-.81+petals*.29,.009));
       col+=gold*.34*stroke(abs(x)-3.25,.009);
       [unroll] for(int i=0;i<2;i++)
       {
           float px=x-(i==0?_Feet.x:_Feet.z);
           float h=i==0?_Feet.y:_Feet.w;
           float rad=length(float2(px,y*5.4));
           col*=1-.81*exp(-rad*rad*6)/(1+h);
           float3 team=i==0?float3(1,.55,.14):float3(.19,.82,1);
           col+=team*(stroke(rad-.42,.01)*.63+.16*exp(-rad*2))*(1+_Power[i]);
       }
       return col;
   }

   half4 frag(Varyings i):SV_Target
   {
       float2 v=i.uv;
       float2 p=(v-.5)*float2(_View.z,1);
       float2 world=p*_View.w+_View.xy;
       p.x+=_View.x*.021;
       float2 moon=p-float2(0,.048);
       float radius=length(moon);
       float3 col=lerp(float3(1,.55,.37),float3(.31,.28,.52),smoothstep(-.24,.24,p.y));
       col=lerp(col,float3(.055,.065,.185),smoothstep(.1,.49,p.y));
       col+=float3(1,.48,.19)*.37*exp(-4*radius);
       float2 stars=p*93;
       float shine=hash(floor(stars)+18.324);
       col+=step(.94,shine)*exp(-length(frac(stars)-.5)*12)*(.65+.34*sin(_Time.y*1.7+shine*180));
       col+=float3(1,.76,.43)*(.46*stroke(radius-.187,.0003)+.26*stroke(radius-.203,.0002));
       float clouds=valueNoise(p*float2(7,70)+_Time.y*.021)+.4*valueNoise(p*float2(21,180));
       col=lerp(col,float3(1,.89,.62)+.11*clouds,1-smoothstep(.154,.155,radius));
       col=lerp(col,float3(.98,.55,.48),smoothstep(.77,1.29,clouds)*.47*saturate(.8-2*p.y));
       col=ridge(col,p+float2(0,.222),13,float3(.48,.31,.45));
       col=ridge(col,p+float2(_View.x*.016,.304),4,float3(.30,.24,.385));
       col=tower(col,float2(abs(p.x+_View.x*.026)-.527,p.y+.224));
       col=ridge(col,p+float2(_View.x*.036,.393),7,float3(.145,.13,.24));
       col=court(world,col);
       float2 dust=p*float2(16,11)+float2(_Time.y*.13,-_Time.y*.24);
       float n=hash(floor(dust));
       float2 mote=frac(dust)-.5+float2(.27*sin(n*20+_Time.y),n*.5-.25);
       col+=float3(1,.62,.19)*step(.68,n)*exp(-length(mote)*36);
       col*=saturate(1.1-.53*dot(v-.5,v-.5)-.64*smoothstep(.29,.52,abs(v.y-.5)));
       col+=(hash(floor(i.pos.xy))-.5)*.018;
       #ifndef UNITY_COLORSPACE_GAMMA
       col=SRGBToLinear(saturate(col));
       #endif
       return half4(col,1);
   }
   ENDHLSL
  }
 }
}
