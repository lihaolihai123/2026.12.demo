// Bank reflection captured across Y=0. Lookups stay fixed to the actual water plane during jump framing.
float2 mirrorCoord(float3 p){
    float z=7.1+p.z;
    float depth=z*.998536+1.65*.054079;
    return .5+float2(p.x/2.8,1.65*.998536-z*.054079)/(.932615*depth);
}
float ringWave(float4 w,float2 p,float t){
    float r=length(p-float2(w.x,0.0));float d=r-w.y*1.52;
    return w.z*exp(-d*d*49.-w.y*3.32)*sin(d*36.4);
}
float3 basin(float3 p,float3 v,float shadow,float3 pigment,float weight,float t){
    float2 q=p.xz;float time=t*_Flow;
    float4 a=grain(q*float2(.264,.32));
    float4 b=grain(q*float2(.738,1.12)+a.rg*.025);
    float4 c=grain(q*float2(2.34,1.52));
    float3 bed=0;float2 offset=0;
    float2 uv=mirrorCoord(p);float height=0;float wave=0;
    float3 caustic=0;
    float2 shift=float2(0.,time*.157);
    float4 f=grain(q*float2(.391,1.274)+shift);
    float4 k=grain(q*float2(.748,2.896)-shift*.643+.041*f.ar);
    float4 r=grain(q*float2(1.184,4.736)+shift*1.428);
    float snow=_Winter;
    if(_Winter<.5) {
        wave=ringWave(_WakeA,q,t)+ringWave(_WakeB,q,t);
        float2 flow=f.ar-.5+(k.ar-.5)*.57+(r.ar-.5)*.19;
        float2 small=q+.034*flow+wave*.016;
        float4 pebbles=grain(small*float2(.673,.758));
        float3 cut=mineral(small*.796);
        float border=smoothstep(.022,.163,pebbles.b);
        float luster=pow(saturate(pebbles.r*.56+.491*b.a+.192*c.g),2);
        bed=lerp(float3(.06,.092,.107),float3(.538,.397,.23),luster)*(.496+.667*border)*(.802+.37*cut.r);
        bed=lerp(bed,pigment,weight)*(.61+.423*shadow);
        height=f.r*.0065+k.a*.0035+r.r*.0013+wave*.0084;
        offset=flow*float2(.0096,.059)+float2(.002,.017)*wave;
        float brightSeam=1-smoothstep(.012,.093,grain(small*.542+flow*.068+shift*.085).b);
        float sun=exp(-pow(abs(q.x+3.183)*.864,2)-pow(abs(q.y+.681)*1.164,2));
        caustic=float3(1.336,.623,.183)*sun*(.117+1.076*brightSeam)*(.816+.312*r.r);
    }else{
        float3 cut=mineral(q*.261+.037*a.ra);
        float4 seams=grain(q*float2(.192,.126)+.013*b.rr);
        float hair=(1-smoothstep(.004,.033,seams.b))*smoothstep(.374,.592,b.r);
        float crack=1.-cut.r;
        float bubbles=smoothstep(.72,.872,c.a)*smoothstep(.386,.658,b.a);
        float vein=hair*.288+.179*crack+.253*bubbles;
        float3 cobalt=lerp(float3(.048,.126,.236),float3(.264,.456,.732),a.r*.81+.261*b.r);
        bed=lerp(cobalt,pigment,weight)*(.731+.269*shadow);
        bed+=float3(.47,.701,.911)*vein;
        height=.0021*(a.a+.319*b.r+.09*c.g-.523*hair);
        offset=float2(.002,.019)*(b.ra-.5)+float2(.001,.014)*(c.ra-.5);
        caustic=(.07+.23*c.r)*smoothstep(.813,.937,c.g);
    }
    float3 normal=perturb(float3(0,1,0),p,height);
    float fresnel=pow(saturate(1.-dot(normal,v)),3.55);
    float3 reflection=SAMPLE_TEXTURE2D_LOD(_Basin,sampler_Basin,uv+offset,lerp(1.92,1.137,snow)).rgb;
    reflection=min(4.7,reflection);
    float3 color=lerp(bed,reflection,saturate((.081+fresnel*.398)*_Reflection));
    if(snow>.5){
        float2 span=q*float2(1,1.398);
        float d=abs(q.x+.104*(b.r-.5)+1.469*(q.y+7.1)/8.764);
        float gate=abs(q.x+.136*(b.a-.5)+4.327*(q.y+7.1)/8.339);
        float glow=(exp(-13.36*d)+.817*exp(-12.*gate))*smoothstep(.226,.775,b.r+.103*c.g)*.51;
        color+=float3(1.087,.489,.128)*glow;
    }else{
        float foam=smoothstep(1.02,1.584,p.z+.396*(r.a-.51))*(1.-smoothstep(2.51,2.64,abs(p.x-.318)));
        color+=float3(.637,.816,.941)*foam*(.38+.874*k.r);
        color+=pow(saturate(dot(normal,normalize(v+float3(-.381,.273,1.)))),114)*float3(.695,.611,.424);
        color+=abs(wave)*float3(.182,.244,.293);
    }
    color+=caustic;
    for(int j=0;j<2;j++){
        float2 foot=j==0?_Contact.xy:_Contact.zw;
        float2 delta=(q-float2(foot.x,0))/float2(.481,.327);
        float strength=exp(-dot(delta,delta)*1.58)*saturate(1.-foot.y*.65);
        color*=1.-strength*.61;
    }
    return color;
}
float whorl(float2 p){
    float2 q=floor(p);float2 f=frac(p);
    f=f*f*(3.-2.*f);
    return lerp(lerp(random2(q).x,random2(q+float2(1,0)).x,f.x),lerp(random2(q+float2(0,1)).x,random2(q+1).x,f.x),f.y);
}
half4 FallsColor(Varying input,float3 p,float t,float3 c,float shadow,float typ){
    float2 uv=input.uv;
    float2 fall=float2(p.x*29.,uv.y*3.74-3.34*t*_Flow);
    float warp=whorl(fall*.49+float2(0,t*.37));
    fall.x+=.78*warp+uv.y*.45*sin(p.x*38.+t);
    float a=whorl(fall);float b=whorl(fall*float2(1.8,2.2)-float2(0,t));
    float k=whorl(fall*float2(3.15,3.13)+b*.59);
    float thread=smoothstep(.488,.792,a*.464+b*.332+k*.252);
    float cap=1-smoothstep(.0,.177,uv.y);float spray=smoothstep(.83,1.18,uv.y+.125*a);
    float lace=saturate(thread*.97+.439*cap+spray*.671);
    float3 stream=lerp(float3(.051,.119,.174),float3(.843,.976,1.151),lace);
    float2 sampleUV=float2(lerp(838.,933.,saturate(uv.x*.94+.04+warp*.023))/2144.,1.-lerp(376.,450.,uv.y)/603.);
    float3 wash=SAMPLE_TEXTURE2D(_Pigment,sampler_Pigment,sampleUV+float2(.0018,.0086)*(float2(b,k)-.5)).rgb;
    stream=lerp(stream,wash,.378);
    float4 result=float4(stream*(.752+.248*shadow),.723+.275*lace);
    if(typ==16){
        float flash=whorl(p.xy*27.-t*3.49);
        result=float4(float3(.712,.818,.947)*(.621+.623*flash+.133*shadow),1.);
    }
    if(typ==17){
        float2 q=p.xz*float2(2.,1.47)+p.y*float2(.04,1.)+float2(0,t*.73);
        float rough=grain(q).r;float cell=grain(q*float2(2.6,.6)).a;
        float rim=pow(saturate(1.-abs(dot(normalize(input.norm),normalize(GetWorldSpaceViewDir(p))))),2.63);
        float3 jet=lerp(float3(.041,.132,.146),float3(.829,.967,1.16),saturate(rim+.064+rough*.257+.28*cell));
        if(p.z>1.93)jet=float3(.022,.063,.061)+float3(.048,.117,.106)*rough+.085*cell;
        result=float4(jet,.927);
    }
    return half4(result);
}