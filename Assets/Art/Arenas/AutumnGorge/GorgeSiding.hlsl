// Siding materials. No camera-space projection. UV3 follows every moving component.
// Workshop channels hold short and long visibility, solar coverage and flange edges.
float4 WorkshopAt(float2 st) {
    if(st.x<.00001) return float4(1,1,1,0);
    return SAMPLE_TEXTURE2D_LOD(_Workshop,sampler_Workshop,st,0);
}
float2 ToLatitude(float3 dir) {
    float3 d=normalize(dir);
    return float2(.5+atan2(d.x,d.z)*.159154943, .5+asin(clamp(d.y,-.99999,.99999))*.318309886);
}
// Intersect local capture boxes so the reflections travel across the glass as the cabin moves.
float3 ParallaxRay(float3 r,float3 p,float3 origin,float3 extent) {
    float3 local=clamp(p-origin,-extent*.975,extent*.975);
    float3 ds=(extent-sign(r)*local)/max(abs(r),.0001);
    return normalize(local+r*min(ds.x,min(ds.y,ds.z)));
}
float3 GorgeSky(float3 p,float3 r,float travel,float lod,float shed) {
    float3 view=0;
    if (shed>.5) {
        float3 dir=ParallaxRay(r,p,float3(10.07,1.14,6.783),float3(3.62,1.36,4.59));
        view=SAMPLE_TEXTURE2D_LOD(_UnderEaves,sampler_UnderEaves,ToLatitude(dir),lod).rgb;
    }else{
    float3 dock=ParallaxRay(r,p,float3(-6.72,2.51,10.5),float3(5.66,2.517,6.383));
    float3 grove=ParallaxRay(r,p,float3(-5.91,2.51,15.45),float3(12.8,9.76,14.2));
    float3 valley=ParallaxRay(r,p,float3(2.81,2.4,42.21),float3(51.,32.,64.));
    float3 steel=SAMPLE_TEXTURE2D_LOD(_AtPlatform,sampler_AtPlatform,ToLatitude(dock),lod).rgb;
    float3 maple=SAMPLE_TEXTURE2D_LOD(_OverMaples,sampler_OverMaples,ToLatitude(grove),lod).rgb;
    float3 ridge=SAMPLE_TEXTURE2D_LOD(_InValley,sampler_InValley,ToLatitude(lerp(valley,r,smoothstep(45.,87.,travel))),lod).rgb;
    view=lerp(lerp(steel,maple,smoothstep(9.3,15.8,travel)),ridge,smoothstep(15.6,36.,travel));
    }
    return view;
}
// Distance to the luminous line of a fluorescent fitting, in reflection space.
float LightStrip(float3 p,float3 r,float3 a,float3 axis,float width) {
    float3 q=a-p;
    float c=dot(axis,r);
    float t=clamp((c*dot(r,q)-dot(axis,q))/max(.0001,dot(axis,axis)-c*c),-1.,1.);
    float3 e=q+t*axis;
    float along=dot(r,e);
    float3 delta=e-along*r;
    float w=width*(.79+.19*abs(along));
    return saturate(along*6.)*exp2(-1.6*dot(delta,delta)/(w*w))/(.68+.14*dot(e,e));
}
float WorkshopLamps(float3 p,float3 r,float softness){
    float3 a=float3(.233,0,.972);
    float3 b=float3(.972,0,-.233);
    float3 p0=float3(8.813,2.448,4.21);
    float sum=0;
    [unroll] for(int j=0;j<2;j++){
        float z=j>0?4.771:1.123;
        float3 row=p0+z*(a-float3(0,.026,0));
        [unroll]for(int i=0;i<3;i++){
            float3 l=row+b*(i==0?.646:(i==1?2.818:4.925));
            sum+=LightStrip(p,r,l,.487*a,softness);
        }
    }
    return sum;
}
float3 GorgeTint(float3 c,float d) {
    float aerial=smoothstep(39.,68.,d);
    float fog=aerial*(.108+.253*smoothstep(62.,164.,d));
    return lerp(c,float3(.294,.353,.598),fog);
}
// Sample in object space to keep imperfections attached to the enamel and glazing.
float2 ProcessUV(float3 p) {
    float3 q=TransformWorldToObject(p);
    return float2(q.x+.6724*q.z-.042*q.y,q.y+.174*q.z+.037*q.x);
}
half4 CoachGlass(Varying i,float3 v,float3 n,float3 sun){
    float3 p=i.ws;
    float d=TransformObjectToWorld(float3(0,0,0)).z;
    float depot=step(1.75,i.st.x);
    bool fixedPane=_Style==3;
    float4 occ=WorkshopAt(i.shop);
    float3 track=TransformWorldToObject(p);
    float2 st=depot>.5 ? float2(track.z+track.x*.62,track.y+.049*track.x) : ProcessUV(p);
    float4 wav=pattern(st*.349);
    float4 runoff=pattern(st*float2(2.411,.409));
    float4 fine=pattern(st*3.613);
    float rim=1.-saturate(dot(n,v));
    float fresnel=.044+.956*rim*rim*rim*rim*rim;
    float side=smoothstep(.32,.88,n.x);
    float3 normal=normalize(n+float3(wav.a-.53,wav.r-.461,runoff.g-.5)*lerp(.015,.008,depot));
    float3 r=reflect(-v,normal);
    float edge=saturate(1.7*(1.-occ.r)+.26*occ.a);
    float marks=smoothstep(.591,.762,runoff.a)*smoothstep(.424,.692,wav.r);
    float dust=saturate(.52*marks+.47*edge+.1*fine.g);
    float level=1.04+1.25*depot+1.46*dust+smoothstep(43.,112.,d)*1.9;
    float3 reflected=GorgeSky(p,r,d,level,depot);
    float3 env=reflected/(1.+.34*reflected);
    // A laminated pane has a faint, displaced second return. Rough backscatter
    // diffuses the sky at the top of the open bay while the rail stays legible.
    float3 backing=GorgeSky(p,normalize(r+normal*.015-float3(.004,.003,0)),d,level+1.085,depot);
    float3 lowPass=GorgeSky(p,r,d,level+2.62,depot);
    env=max(0.,env*1.35+.151*backing-.471*lowPass);
    float3 warm=float3(1.,.697,.442);
    float shade=lerp(1.,.48+.52*occ.r,_Cavity);
    float3 tint=lerp(float3(.007,.006,.011),float3(.077,.073,.102),side);
    float h=p.y-TransformObjectToWorld(float3(0.,0.,0.)).y+1.86;
    float valance=smoothstep(.32,.756,h);
    float grad=saturate(.625-.633*h);
    if(depot<.5) tint+=side*float3(.122,.117,.118)*grad;
    float strip=0;
    if(depot>.5){
        strip=WorkshopLamps(p,r,.068);
        tint=float3(.023,.021,.03)+float3(.014,.01,.008)*saturate(-n.z);
    } else {
        float platform=1.-smoothstep(10.67,17.8,d);
        strip=platform*LightStrip(p,r,float3(-8.916,3.406,6.6),float3(0,0,2.43),.086);
    }
    float through=saturate((occ.g-.3)*1.65);
    float glassLight=lerp(.062,.245,side)+.006*depot;
    float refl=_Reflection*(glassLight+1.08*fresnel)*(.634+.366*through);
    if (fixedPane)refl=.14*_Reflection;
    float3 castLight=lerp(float3(.84,.92,1.057),float3(.983,.944,.882),depot);
    float3 energy=env*refl*castLight;
    float3 upperSky=GorgeSky(p,normalize(r+normal*.006+float3(.003,.009,0)),d,1.91+dust,depot);
    float3 reflectedDetail=max(0.,upperSky-.68*lowPass);
    energy+=reflectedDetail*float3(.049,.046,.039)*(.457+.791*rim)*_Reflection;
    if(depot<.5 && !fixedPane){
        energy*=.531+.846*side;
        energy+=float3(.031,.025,.017)*smoothstep(-.2,.63,r.y+.043)*side;
        energy*=1.-.56*valance;
    }else if(depot>.5){
        energy*=float3(.594,.664,.745);
        energy+=float3(.02,.017,.011)*saturate(.834-n.z);
    }
    energy+=warm*(strip*(fixedPane?.058:.71)+3.61*pow(saturate(dot(r,sun)),529.))*_Reflection;
    energy+=float3(.24,.211,.174)*(marks*.065+edge*.033)*_Wear;
    float alpha=lerp(.685,.386,side)+.426*fresnel+.16*edge;
    alpha=lerp(alpha,.485+.165*rim+.193*edge,depot);
    alpha+=.046*side+.025*rim;
    if(depot<.5)alpha+=.035*(1.-side);
    alpha=lerp(alpha,.60,smoothstep(41.,85.,d));
    alpha=fixedPane?1.:clamp(alpha,.29,.885);
    float3 result=(energy/alpha+tint)*shade;
    if(fixedPane) result+=float3(.038,.022,.013)*(.32+.64*occ.g);
    if(!fixedPane&&depot<.5) result*=(1.-.51*valance)*float3(1.032,.955,.975);
    return half4(GorgeTint(result,d),alpha);
}
float3 BayFloor(Varying i,float3 n,float shadow) {
    float3 p=i.ws;
    float4 ao=WorkshopAt(i.shop);
    float4 grit=pattern(p.xz*.56);
    float4 joint=pattern(p.xz*1.76);
    float4 leaf=pattern(p.xz*.288+float2(0,_Time.y*.0013));
    float2 ground=p.xz-float2(8.687,4.617);
    float3 amber=float3(1,.684,.373);
    float gate=dot(p.xz-float2(8.813,4.21),float2(.233,.972));
    float outside=(1.-smoothstep(-.435,.157,gate+.24*(leaf.r-.58)));
    float branches=veinMap(p.xz*float2(.384,.441)+float2(.643,.535)).g;
    float openSun=smoothstep(.233,.874,.751*branches+.26*leaf.a+.181*grit.g+.041*joint.a);
    float3 c=i.rgb*(float3(.583,.614,.817)+amber*(.241*shadow+.18*ao.b+.62*outside));
    c*=.704+.345*grit.r+.36*joint.g;
    c*=.39+.41*ao.r+.2*ao.g;
    c+=float3(1.215,.832,.55)*outside*(.16+.84*openSun)*(.298+.59*grit.r+.126*joint.a)*saturate(n.y);
    c*=1.-.16*(1.-smoothstep(.01,.052,grit.b));
    c*=1.-.53*exp(-dot(ground*float2(3.6,4.2),ground*float2(3.6,4.2)));
    return c*lerp(.49,.971,saturate(n.y))+float3(.012,.008,.014);
}
// Microfacet lobe with a broadened source. Rougher brushed steel has a wide shoulder,
// while the clear top coat catches the small hot core of the sun.
float3 GGXSun(float3 n,float3 v,float3 l,float rough,float3 f0) {
    float3 h=normalize(v+l);
    float nh=saturate(dot(n,h));
    float nl=saturate(dot(n,l));
    float nv=saturate(dot(n,v));
    float vh=saturate(dot(v,h));
    float a=rough*rough,a2=a*a;
    float den=1.+(a2-1.)*nh*nh;
    float k=.125*(1.+rough)*(1.+rough);
    float geom=(nl*(1.-k)+k)*(nv*(1.-k)+k);
    float3 f=f0+(1.-f0)*pow(1.-vh,5.);
    return f*nl*.0795775*a2/max(.000001,den*den*geom);
}
float3 SidingFinish(Varying i,float3 v,float3 n,float3 sun,float shadow){
    float3 p=i.ws;
    float3 base=i.rgb;
    float tag=i.st.x;
    float3 center=TransformObjectToWorld(float3(0.,0.,0.));
    float rolling=step(1.12,tag)*(1.-step(1.32,tag));
    float pulley=step(1.34,tag)*(1.-step(1.56,tag));
    float parked=step(2.51,tag)*(1.-step(3.41,tag));
    float depot=step(1.75,tag);
    float bay=step(1.75,tag)*(1.-step(2.51,tag));
    float d=lerp(p.z,center.z,rolling);
    float2 st=ProcessUV(p);
    float4 roll=pattern(st*float2(.613,.832));
    float4 nick=pattern(st*1.991);
    float4 fine=pattern(st*float2(.94,8.81));
    float4 rain=pattern(st*float2(2.68,.323));
    float4 map=WorkshopAt(i.shop);
    float contact=lerp(1.,(.35+.65*map.r)*(.65+.35*map.g),_Cavity);
    float edge=map.a;
    float yellow=smoothstep(.178,.41,base.r-base.b)*smoothstep(.094,.29,base.r-base.g);
    float lum=dot(base,float3(.2126,.7152,.0722));
    float silver=smoothstep(.109,.396,lum)*(1.-yellow);
    float seal=1.-smoothstep(.016,.067,lum);
    float upper=saturate(n.y);
    float along=saturate(n.x*.969+n.z*.096);
    float rim=1.-saturate(dot(n,v));
    float3 amber=float3(1.,.702,.421),cream=float3(1.,.829,.615);
    float3 N=normalize(n+(float3(nick.r,roll.r,fine.g)-.5)*float3(.013,.027,.011));
    float3 r=reflect(-v,N);
    float brushed=smoothstep(.482,.733,fine.g);
    float reveal=(1.-smoothstep(.005,.054,nick.b))*smoothstep(.526,.691,roll.a);
    float scuff=reveal*.35+edge*smoothstep(.553,.69,nick.g)*.22;
    float wear=saturate(scuff*(.21+.69*map.r)*_Wear);
    float rough=clamp(.324+.134*seal+.092*bay+.046*parked+.161*(roll.r-.44)-.152*edge-.063*brushed,.145,.636);
    float3 sky=GorgeSky(p,r,d,2.23+7.36*rough,depot);
    float3 env=sky/(1.+sky*.40);
    float fresnel=.038+.344*pow(rim,4.5);
    float3 sunGloss=GGXSun(N,v,sun,rough,lerp(float3(.042,.046,.052),float3(.151,.128,.09),silver*.57+wear*.33));
    float illumination=lerp(shadow,map.b,.473);
    float smallOcclusion=.46+.54*map.r;
    float sunFac=saturate(dot(n,sun));
    float side=saturate(dot(n,normalize(float3(.834,.219,-.467))));
    float3 c=0;
    float grime=1.-.195*smoothstep(.533,.765,rain.a)*smoothstep(.425,.643,roll.r);
    float textureLight=.854+.135*roll.a+.107*nick.r+.081*fine.g;
    base*=textureLight*grime;
    float3 exposed=float3(.383,.324,.271);
    base=lerp(base,exposed,wear*.53);
    float3 returnLight=env*_Reflection*(fresnel+.104*silver+.012*brushed)*(.57+.43*map.g);
    float3 glint=(cream*sunGloss*2.4+amber*pow(side,51.)*.109)*illumination;
    float3 edgeFlash=(cream*(.008+.031*upper+.035*along+.039*side)+env*(.04+.192*silver))*edge*map.r*(.636+.67*nick.g);
    if(rolling>.5){
        float h=p.y-center.y+1.86;
        float shoulder=smoothstep(.083,.89,n.x+.289*n.y);
        float sill=1.-smoothstep(-.455,-.388,h);
        float roof=smoothstep(.737,.864,h);
        float endFace=1.-smoothstep(-.29,.58,n.x);
        float caseLight=smoothstep(.104,.184,base.r)*smoothstep(-.423,-.322,h)*(1.-smoothstep(.475,.638,h));
        float direct=saturate(.47*shadow+.376*map.b+.267*smoothstep(10.,14.,d));
        float specular=.47*direct+.53*map.b;
        float3 shade=float3(.369,.394,.537)+cream*(.34*shoulder+.154*upper);
        float3 paint=base*lerp(float3(1.02,1.035,1.091),float3(1.199,1.091,.997),yellow);
        float3 key=float3(1.524,1.245,.911)*sunFac*direct;
        c=paint*(shade+key);
        c+=base*caseLight*(.33+.314*shoulder)*float3(1.,.913,.847);
        c+=base*(.129+.119*shoulder+.21*upper);
        c+=yellow*float3(.142,.068,.008)*(.394+.66*shoulder+.373*upper);
        c+=float3(.024,.019,.016)*sill*(.39+.71*endFace);
        c*=lerp(1.,.763,roof*endFace);
        c*=lerp(.756,1.072,shoulder+.17*upper);
        c*=.477+.523*contact;
        c+=returnLight*(.487+shoulder*.649+.21*upper)+edgeFlash*(.471+.72*shoulder);
        c+=glint*1.09+.587*sunGloss*cream*specular;
        c+=cream*pow(side,21)*(.182+.186*roof)*(.431+.593*map.r);
        c+=float3(.015,.012,.017)*(.563+.531*map.g);
        c+=float3(.048,.033,.013)*smoothstep(.24,.48,base.r)*smoothstep(-.45,-.39,h)*(1.-smoothstep(.42,.619,h));
        c+=amber*edge*(.048+.081*nick.g)*yellow;
        float flank=smoothstep(.26,.92,n.x);
        float3 goldPaint=c*float3(1.01,.783,.619);
        float chroma=smoothstep(.177,.34,i.rgb.r-i.rgb.g)*smoothstep(.205,.42,i.rgb.r-i.rgb.b);
        goldPaint=goldPaint/(1.+goldPaint*float3(.425,.521,.619));
        goldPaint+=float3(.081,.021,.008)*flank;
        goldPaint+=float3(.217,.174,.12)*roof*flank;
        c=lerp(c,goldPaint,chroma*.991);
        c*=lerp(float3(.852,.718,.668),float3(1.111,1.069,1.086),flank);
        c*=float3(1.026,.981,.942);
        c*=1.-.112*roof*(1.-.58*flank);
        c*=1.-.173*saturate(h+.89)*endFace*(1.-step(.2,chroma));
        c+=float3(.043,.022,.001)*yellow*flank;
        c+=float3(.033,.026,.024)*smoothstep(.76,.94,n.x)*smoothstep(-.747,-.311,h)*saturate(1.-h);
        float3 glaze=c*float3(1.,.967,.924)/(1.+float3(.093,.296,.196)*c);
        c=lerp(c,glaze,roof*yellow*.835);
        c+=cream*pow(saturate(.156+rim),9.)*map.r*.139;
        c+=float3(.028,.017,.007)*caseLight*(1.-endFace);
        // Keep pale luggage in the shadow of the roof. Roll off highlights before
        // they reach the transparent panes, to preserve straps and bevels.
        c=lerp(c,c/(1.+c*float3(.519,.601,.619)),caseLight*(1.-yellow));
        float shadowBand=1.-smoothstep(.592,.762,h);
        float enamelBelt=smoothstep(-.834,-.756,h)*(1.-smoothstep(-.456,-.382,h))*chroma;
        c+=float3(.069,.037,.004)*enamelBelt*flank;
        c*=1.-enamelBelt*float3(.0,.079,.154);
        c*=1.-.121*endFace*(1.-shoulder);
        c*=1.-.121*smoothstep(.75,.92,h);
        c*=1.-.071*saturate(-h-.32);
        c+=cream*(.044+.069*brushed)*upper*edge*map.r;
        c+=float3(.031,.018,.007)*side*(.32+.69*nick.g)*shadowBand;
        c+=float3(.036,.034,.036)*saturate(upper+.039)*roof*(1.-yellow)*map.r;
        float3 cool=float3(.088,.112,.175)*pow(saturate(dot(r,normalize(float3(-.712,.245,-.659)))),23.);
        c+=cool*endFace*roof*(1.-yellow)*(.41+.57*map.g);
        c*=1.-.13*sill*(1.-chroma)*smoothstep(.035,.123,lum);
        c+=float3(.018,.018,.02)*.94*edge*map.r;
        // Desaturate the shadows by aerial distance, keeping the sun-facing rivets.
        float distanceTint=smoothstep(37.,72.,d);
        c=lerp(c,c*float3(1.23,1.36,1.219)+yellow*float3(.216,.102,.007),distanceTint);
        c+=float3(.129,.106,.093)*pow(side,9.)*(.179+.76*roof)*silver;
        c+=float3(.023,.012,.004)*sill*(.439+.58*shoulder);
        c*=lerp(1.,.67,smoothstep(43.,79.,d));
        c+=float3(.022,.013,.006)*smoothstep(47.,91.,d);
        c=GorgeTint(c,d);
    }else if(depot>.5){
        float across=dot(p.xz-float2(8.813,4.21),float2(.972,-.233));
        float into=dot(p.xz-float2(8.813,4.21),float2(.233,.972));
        float facing=saturate(-n.x*.861-n.z*.324+.272*n.y);
        float under=smoothstep(1.83,2.345,p.y)*saturate(-n.y);
        float spot=WorkshopLamps(p,r,.093+rough*.32);
        float alongRow=exp(-abs(across-.648)*1.516-abs(2.414-p.y)*1.237);
        float fixture=alongRow*(.551+.331*cos((into-1.123)*1.722));
        float foot=smoothstep(.099,.486,p.y);
        float opening=1.-smoothstep(-.267,1.124,across);
        float strip=saturate(.27+.51*upper+.453*facing);
        float3 bounce=float3(.549,.557,.684)+float3(.491,.422,.337)*strip;
        float3 luminaire=float3(1.,.702,.401);
        float3 shell=lerp(base,lerp(float3(.573,.273,.004),float3(.991,.447,.012),strip),yellow*.77);
        if(parked>.5){
            float end=.68+.26*max(facing,upper)+.118*saturate(-n.z);
            float lamp=exp(-abs(2.25-p.y)*1.4)*(.61+.33*cos(1.722*(into-1.123)));
            float pale=smoothstep(.128,.334,lum);
            shell=lerp(shell,lerp(shell,lum*float3(1.054,.986,.972),.47),silver);
            c=shell*(bounce*end+.225*cream*lamp+.103*luminaire*facing);
            c+=luminaire*yellow*(.069+.143*facing)+.027*cream*upper;
            c*=1.-.237*(1.-smoothstep(.264,.721,p.y));
            c*=lerp(.881,1.056,smoothstep(4.59,9.1,p.z));
            c+=float3(.035,.028,.024)*pale*strip;
            c+=.051*cream*lamp*pale;
            c*=lerp(float3(.864,.831,.882),float3(.976,.92,.906),yellow);
        }else{
            float shadowSun=illumination*sunFac;
            c=shell*(bounce*.964+.831*cream*shadowSun+.184*opening);
            c+=luminaire*(.024*fixture+.017*opening+.044*yellow*strip);
            c+=luminaire*under*(.027+.122*fixture);
            c+=float3(.012,.008,.004)*smoothstep(1.88,2.42,p.y);
        }
        c*=.52+.48*contact;
        c+=returnLight*(.489+.62*silver+.112*strip)*smallOcclusion;
        c+=edgeFlash*(.54+.35*silver)+glint*.57;
        c+=luminaire*(spot*(.104+.47*silver+.27*rim)+.034*fixture*upper)*smallOcclusion;
        c+=float3(.011,.008,.012)+smoothstep(7.,11.,p.z)*float3(.021,.016,.024);
        c*=.723+.277*foot;
        
        float bulge=exp(-abs(across-.65)*3.16-abs(2.414-p.y)*3.947);
        float fluorescent=bulge*(exp(-pow(abs(into-1.123)*1.428,2.))+exp(-pow(abs(into-4.771)*1.428,2.)));
        c*=1.-bay*(.437+.192*under);
        c+=bay*float3(.647,.362,.148)*fluorescent*(.344+.656*under);
        c+=cream*fixture*.064*under;
        float warmth=.048*exp(-abs(2.412-p.y)*4.6);
        c+=float3(1.,.611,.289)*warmth*fixture;
        c*=1.-.073*parked*(1.-yellow);
        c*=1.-.159*parked;
        c*=1.-parked*.16*smoothstep(.287,.71,lum);
        c+=parked*float3(.022,.018,.014)*smoothstep(.12,.283,lum)*saturate(.591-p.y);
        c+=float3(.027,.025,.038)*step(3.5,tag)*(1.-yellow)*smoothstep(.16,.241,lum);
        c+=.013*float3(.81,.832,1.)*smoothstep(.13,.283,lum)*(1.-bay);
        c+=parked*(1.-yellow)*float3(.012,.009,.007)*smoothstep(1.16,1.34,p.y);
        c+=parked*edgeFlash*.35;
        c+=float3(.024,.019,.015)*parked*max(0.,dot(float3(-.37,.78,-.44),n))*(.34+.77*roll.r);
        c+=float3(.062,.027,.006)*yellow*(1.-step(2.12,p.y));
        c*=1.+.107*(fine.g-.5);
        }else{
    float fixture=exp(-1.88*abs(p.y-3.557)-.314*abs(p.z-4.65));
    float direct=saturate(.55*shadow+.46*map.b);
    float under=saturate(.74-.62*n.y);
    float soft=saturate(.629*upper+.527*along+.179*saturate(-n.z));
    float3 key=float3(1.782,1.399,.827);
    float3 bounce=float3(.371,.401,.52)+cream*(.287*soft+.081*under);
    float3 color=lerp(base,base*float3(1.24,1.034,.67),yellow);
    c=color*(bounce+key*sunFac*direct+.318*fixture*cream);
    c+=float3(.097,.042,.003)*yellow*(.577+soft+.53*direct);
    c+=float3(.026,.019,.014)*(.257+.711*under+.279*fixture);
    c+=cream*(.018*upper+.076*fixture*under);
    c*=.398+.602*contact;
    c+=returnLight*(.63+.513*silver+.326*pulley)*smallOcclusion;
    c+=glint+edgeFlash*(.482+.366*soft);
    c+=cream*pow(side,17)*(.119+.176*pulley)*(.349+.651*map.g);
    c+=float3(.009,.007,.011);
    c*=float3(.989,.946,.93)*(.732+.49*smoothstep(.029,.194,lum)+.165*pulley);
    c+=cream*(.018*edge+.057*yellow)*saturate(pulley+.345*soft);
    c*=1.-pulley*.421;
    c*=1.-.213*yellow*upper*pulley;
    c+=float3(.026,.023,.02)*smoothstep(1.,1.29,p.y)*(1.-smoothstep(2.411,3.37,p.y))*saturate(-n.z+.274);
    c+=float3(.069,.044,.013)*yellow*direct*(1.-pulley);
    c*=float3(1.016,1.032,1.053);
    c*=1.-.296*smoothstep(3.68,4.26,p.y)*(1.-yellow);
    c+=float3(.013,.013,.014)*smoothstep(.129,.241,lum)*(1.-step(3.711,p.y));
    }
    return c;
}
half4 WorkshopFinish(Varying i){
    float3 p=i.ws;
    float3 v=normalize(GetWorldSpaceViewDir(p)),n=normalize(i.norm);
    if(dot(n,v)<0)n=-n;
    Light ml=GetMainLight(TransformWorldToShadowCoord(p));
    float shadow=saturate((ml.shadowAttenuation-.091)*1.11);
    float3 sun=normalize(ml.direction);
    half4 res=0;
    if(_Style==15||_Style==3)res=CoachGlass(i,v,n,sun);
    else if(_Style==1)res=half4(BayFloor(i,n,shadow),1.);
    else if(i.st.x>4.75){
        float3 cable=lerp(float3(.026,.022,.024),float3(.105,.089,.085),saturate(n.y+.181));
        float strand=.73+.27*cos((p.z+p.x*.22)*71.37);
        float roll=pow(saturate(dot(n,normalize(float3(.31,.97,-.26)))),8.);
        cable*=strand;
        cable+=float3(.413,.281,.189)*roll*(.39+.66*shadow)*strand;
        res=half4(lerp(cable,float3(.246,.272,.408),.038+.317*smoothstep(17.,156.,p.z)),1);
    }
    else res=half4(SidingFinish(i,v,n,sun,shadow),1.);
    return res;
}
