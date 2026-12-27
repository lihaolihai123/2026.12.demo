Shader "Hidden/BookProjectionLab/BoundPortrait" {
SubShader {
    HLSLINCLUDE
    #include "UnityCG.cginc"
    sampler2D _V2Light;
    float4 _Dye,_Part,_Red,_Green,_Blue,_Eye;
    float _Frame;
    float4 _Touch,_Tip,_BookFocus;
    float jitter(float2 p){float3 a=frac(p.xyx*.1031);a+=dot(a,a.yzx+33.33);return frac((a.x+a.y)*a.z);}
    sampler2D _Reality;
    float hash(float2 q){return frac(52.982*frac(dot(q,float2(.06711,.005837))));}
    float softNoise(float2 uv){
        float2 a=floor(uv),f=frac(uv);f=f*f*(3-2*f);
        return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
    }
    float3 motes(float2 p,float count,float scale,float t){
        float2 st=p*float2(1.778,1)*count+float2(t*.021,t*.04)*count;
        float2 a=floor(st);
        float j=jitter(a),w=jitter(a+42.17);
        float2 local=frac(st)-.5-.34*sin(float2(j,w)*125.66+t*float2(.72,1.18));
        float d=length(local)/scale;
        float flicker=pow(.5+.5*sin(t*2+j*33),2);
        return step(.81,w)*(.1+flicker)*(.65*exp(-d*d)+.07*exp(-d*.32))*float3(1,.58,.165);
    }
    sampler2D _Motion,_Drawing,_Albedo,_Filament;
    struct Input{float4 p:POSITION;float2 uv:TEXCOORD0;float2 texelUV:TEXCOORD1;float4 col:COLOR;};
    struct Out{float4 p:SV_POSITION;float3 w:TEXCOORD0;float2 uv:TEXCOORD1;float3 n:TEXCOORD2;float3 color:TEXCOORD3;float3 local:TEXCOORD4;};
    Out vert(Input i){
        Out o;
        o.uv=i.uv;
        o.color=i.col.rgb;
        o.w=mul(unity_ObjectToWorld,i.p).xyz;
        o.local=i.p.xyz;
        o.n=0;
        if(_Part.x>.5){
            float4 v=tex2Dlod(_Motion,float4(i.texelUV,0,0));
            o.w=v.xyz*3-float3(1.5,1.5,.45);
            uint pack=(uint)round(v.w*65535);
            float2 oct=float2(pack&255,pack>>8)/127.5-1;
            float3 n=float3(oct,1-abs(oct.x)-abs(oct.y));
            n.xy+=float2(n.x>=0?-1:1,n.y>=0?-1:1)*saturate(-n.z);
            o.n=normalize(n);
        }
        o.p=mul(UNITY_MATRIX_VP,float4(o.w,1));
        return o;
    }
    float3 sunSpace(float3 p){
        p-=float3(0,-.14,1.24);
        return float3(.5+dot(p,float3(.73,-.683,0))*.579,.5+dot(p,float3(.328,.35,.88))*.579,.5-dot(p,float3(-.6,-.641,.479))*.29);
    }
    Out cast(Input i){
        Out o=vert(i);
        float3 uv=sunSpace(o.w);
        #if defined(UNITY_REVERSED_Z)
            uv.z=1-uv.z;
        #endif
        o.p=float4(uv.xy*2-1,uv.z,1);
        #if UNITY_UV_STARTS_AT_TOP
            o.p.y=-o.p.y;
        #endif
        return o;
    }
    float4 depthOnly(Out i):SV_Target{return sunSpace(i.w).z;}
    v2f_img drawFilm(uint id:SV_VertexID){
        v2f_img o;
        o.uv=float2(id==1?2:0,id==2?2:0);
        o.pos=float4(o.uv*2-1,0,1);
        #if UNITY_UV_STARTS_AT_TOP
            o.uv.y=1-o.uv.y;
        #endif
        return o;
    }
    float exposure(float3 w,float3 n){
        float3 a=sunSpace(w);
        if(any(a.xy<0)||any(a.xy>1))return 1;
        float bias=.00044+.00046*(1-saturate(dot(n,float3(-.6,-.641,.479))));
        float light=0;
        [unroll]for(int x=-1;x<2;x++)[unroll]for(int y=-1;y<2;y++)
            light+=step(a.z-bias,tex2D(_V2Light,a.xy+float2(x,y)*.00058).r);
        return light/9.;
    }
    ENDHLSL
Pass {
    Cull Off ZWrite On ZTest LEqual
    HLSLPROGRAM
    #pragma target 4.0
    #pragma vertex vert
    #pragma fragment frag
    // Match the neutral highlight shoulder used by the project's EFStudio materials.
    float3 neutral(float3 c){
        c=max(c,0);float x=min(c.r,min(c.g,c.b));c-=x<.08?x-6.25*x*x:.04;
        float p=max(c.r,max(c.g,c.b));if(p<.76)return c;
        float y=1-.0576/(p-.52);
        return lerp(c*y/p,y,1-rcp(1+.15*(p-y)));
    }
    float4 frag(Out i):SV_Target{
        float3 v=normalize(_Eye.xyz-i.w);
        float3 l=normalize(float3(-.6,-.64,.48));
        float3 edge=normalize(float3(.72,.61,.331));
        float role=_Part.x;
        float sharp=1-saturate(abs(1-_BookFocus.x*i.p.w)*_BookFocus.y);
        if(_Frame>=203&&_Frame<=267)sharp=lerp(sharp,max(.913,sharp),smoothstep(214,227,_Frame));
        if(_Frame>=268&&_Frame<=300)sharp=max(sharp,.94);
        if(_Frame>=328&&_Frame<=357)sharp=max(sharp,.85);
        if(_Frame>=382&&role>.5)sharp=max(sharp,.945);
        float3 rgb=i.color;
        if(role<.5){
            float3 n=normalize(cross(ddx(i.w),ddy(i.w)));
            if(dot(n,v)<0)n=-n;
            float lit=.43+.7*saturate(dot(n,l))+.28*saturate(dot(n,edge));
            float3 base=_Dye.rgb*(_Dye.a>0?_Dye.a:lit);
            float page=_Part.z;
            if(_Part.w==1){
                float u=saturate(i.local.y+.5);
                float3 sky=float3(.029,.049,.101)*exp(-abs(u-.167)*11)+float3(.0009,.002,.007);
                sky+=float3(.064,.072,.109)*exp(-length((i.local.xy-float2(0,-.26))*float2(10,8)));
                float2 space=i.local.xy;
                sky+=motes(space,37,.038,_Frame/30)*.55;
                sky+=motes(space,12,.009,_Frame/36)*.44;
                sky+=float3(.043,.069,.157)*pow(softNoise(space*float2(9,24)+float2(_Frame*.0006,0)),3)*exp(-abs(u-.19)*11);
                return float4(sky,.65);
            }
            if(_Part.w==2){
                float u=saturate(i.local.y+.5);
                float3 ground=float3(.0045,.009,.022)+float3(.031,.04,.06)*exp(-abs(u-.333)*6);
                ground*=.81+.34*softNoise(i.local.xy*float2(90,750));
                float ring=length(i.w.xy);
                float lines=exp(-abs(ring-1.42)*47)+exp(-abs(ring-1.53)*88);
                ground+=float3(.028,.017,.009)*lines;
                ground+=float3(.023,.012,.006)*exp(-abs(i.w.x)*5)*exp(-abs(i.w.y+.92)*2);
                ground+=float3(.057,.023,.006)*exp(-abs(i.w.x)*3.0-abs(i.w.y)*.75);
                return float4(ground,.72);
            }
            if(page>.5 && i.local.z>.498 && _Frame<=47){
                float2 q=i.uv;
                float2 uv=(q-float2(.5,.475))/float2(.799,.313)+.5;
                float grain=jitter(floor(q*float2(1350,1890)));
                float fiber=softNoise(q*float2(148,704));
                float3 stock=float3(.964,.824,.598)*(.93+.057*grain+.047*fiber);
                float2 e=min(uv,1-uv);
                float2 margin=e*float2(1,.5625);
                float d=min(margin.x,margin.y);
                float ink=1-smoothstep(.015,.88,tex2Dbias(_Drawing,float4(saturate(uv),0,-.32)).r);
                float3 wash=tex2Dbias(_Reality,float4(saturate(uv),0,-.6)).rgb;
                float2 delta=(q-_Touch.xy)*float2(1,1.435);
                float reach=saturate(_Frame/47);
                float noise=softNoise(uv*float2(47,27))-.5;
                float edge=delta.x+.4*abs(delta.y)+.061*noise+.017*(grain-.5)-.06-.19*smoothstep(.8,1,reach);
                float show=(1-smoothstep(-.07,.045,edge))*smoothstep(0,5,_Frame);
                if(page==2)show=0;
                float3 print=lerp(stock*.216+pow(max(.0001,wash),.84)*.89,float3(.046,.023,.015)+.08*wash,ink*.89);
                float3 gold=float3(1,.54,.095);
                float frame=1-smoothstep(.0006,.0023,min(abs(d+.013),abs(d+.021)));
                float2 corner=margin+.013;
                float rosette=abs(dot(abs(corner),float2(1,1))-.026);
                frame=max(frame,1-smoothstep(.001,.003,rosette));
                float hot=exp(-abs(edge)*54);
                float path=exp(-length(delta)*25)+exp(-abs(delta.y)*275)*exp(-abs(delta.x)*9)*step(delta.x,0);
                base=lerp(stock,print,show*smoothstep(.0,.025,d+.013*noise));
                base=lerp(base,float3(.58,.279,.062),frame*.93);
                base+=gold*(4.5*path+hot*(.12+1.84*ink)*smoothstep(0,.01,d))*(page==1?smoothstep(0,4,_Frame):0.);
                base*=.8+.2*smoothstep(.0,.088,abs(q.x-(page==1?1:0)));
            }
            else if(page>.5 && i.local.z>.498){
                float2 uv=(i.uv-.5)/float2(.884,.707)+float2(.5,.514);
                float2 paperUV=uv;
                uv.x=uv.x*.5+(page==1?0:.5);
                float2 e=min(paperUV,1-paperUV);
                float d=min(e.x,e.y);
                float3 paper=tex2D(_Drawing,saturate(uv)).rgb;
                float opacity=(page==2?.075:.99)*(1-smoothstep(333,348,_Frame));
                if(_Frame>202)opacity*=.68;
                float reveal=1-smoothstep(.0,.043,-d);
                base=lerp(base,paper*float3(1.08,1.04,.96),opacity*reveal);
                if(abs(d+.014)<.002)base=lerp(base,float3(.56,.25,.046),opacity);
                if(abs(d+.027)<.00095)base=lerp(base,float3(.8,.54,.17),opacity);
                base*=1-.1*abs(i.local.y);
                base*=.84+.16*smoothstep(0,.12,abs(i.uv.x-(page==1?1:0)));
            }
            if(page==-7){
                float2 q=i.local.xz;
                float2 edge=.5-abs(q);
                float d=min(edge.x*.73,edge.y);
                float2 a=q*float2(.73,1);
                float phi=atan2(a.y,a.x);
                float r=length(a);
                float petal=.68+.32*cos(12*phi);
                float trace=min(abs(d-.03),abs(d-.053));
                trace=min(trace,min(abs(r-.139*petal),abs(r-.181)));
                trace=min(trace,abs(dot(abs(a),float2(1,.66))-.281));
                float3 foil=float3(1,.513,.094);
                float lines=1-smoothstep(.003,.012,trace);
                base=float3(.026,.008,.017)+foil*(.92*lines+exp(-d*75)+.12*exp(-r*4));
            }
            if(page==-8 && _Frame<377){
                float2 q=i.local.xy;
                float d=length(q);
                float a=atan2(q.y,q.x);
                float burst=exp(-d*12)+pow(abs(cos(9*a)),52)*exp(-d*9);
                base=float3(.005,.002,.002)+float3(1,.411,.089)*burst*1.85*(1-smoothstep(.195,.39,d));
                clip(.39-d);
            }
            if(page==-3){
                float da=abs(i.local.x);
                clip(.165-da);
                base=float3(1,.26,.035)*(.73+.6*abs(sin(75*i.local.y)))+float3(2.1,1.32,.62)*exp(-da*14);
            }
            if(page==-4){
                float da=abs(i.local.x);
                base=lerp(float3(.14,.05,.014),float3(1.5,.71,.135),exp(-da*9));
                base+=1.8*exp(-da*32);
            }
            if(page==-5){
                float foil=pow(1-saturate(dot(n,v)),3);
                base+=float3(.011,.005,.009)+float3(.127,.064,.031)*(foil+.18*max(0,dot(l,n)));
                base*=.88+.24*softNoise(i.local.xy*118);
            }
            if(page==-6){
                float striation=cos(i.local.z*270+sin(i.local.z*72));
                float divider=frac(i.local.z*19);
                base*=.935+.033*striation+.032*smoothstep(.0,.12,divider);
                base*=lerp(float3(.69,.49,.32),float3(.98,.956,.903),saturate(1.25-abs(i.local.z)*2.22));
            }
            if(page==-1){
                base*=lerp(float3(.62,.32,.11),float3(1.12,1.06,.9),saturate(.98-abs(i.local.z)*1.56));
                base*=.95+.06*cos(i.w.z*.94);
            }
            if(page==-2){
                float d=saturate(distance(i.w.xy,_Eye.xy)/24.);
                base+=float3(.017,.028,.043)*(.42+d+.18*sin(i.w.x*4+i.w.z));
                base+=float3(.06,.086,.106)*smoothstep(.41,.96,d);
            }
            if(_Part.w==0 && (_Frame<=47 || (_Frame>=203&&_Frame<=300)||_Frame>=328))
                base*=lerp(float3(.62,.6,.68),1,exposure(i.w,n));
            else if(_Dye.a==0)base*=1.3;
            if(_Dye.a>0 && _Part.w==3)base*=1.24;
            if(_Frame<=47)sharp=max(.85,sharp);
            return float4(neutral(base*.91),sharp);
        }
        float3 n=normalize(i.n);
        if(dot(n,v)<0)n=-n;
        float3 tex=tex2D(_Albedo,i.uv).rgb;
        if(_Part.y>.5)rgb=lerp(lerp(lerp(rgb,_Red.rgb,tex.r),_Green.rgb,tex.g),_Blue.rgb,tex.b);
        if(role==3||role==4||role==5)rgb=tex;
        if(role==6)rgb=_Dye.rgb;
        float front=saturate(dot(n,l)*.75+.25);
        float fill=saturate(dot(n,normalize(float3(.77,-.52,.35))));
        float back=saturate(dot(n,edge));
        float rim=pow(1-saturate(dot(n,v)),3);
        float3 warm=float3(1.12,1.01,.94),cool=float3(.72,.835,1.1);
        float3 lum=float3(.39,.41,.49)+warm*.67*front+cool*(.18*fill+.25*back);
        float3 sparkle=.032*pow(saturate(dot(normalize(v+l),n)),22);
        if(role==2||role==3||role==4){
            lum=float3(.70,.685,.75)+warm*.39*front+cool*.10*fill;
            if(role==3)lum=lerp(lum,float3(1,.991,1.05),.52);
            if(role==4)lum=1.16;
            sparkle*=.32;
        }else if(role==5){
            float4 fiber=tex2D(_Filament,i.uv);
            lum=(.63+.43*front+.13*fill)*warm+back*.27;
            sparkle=float3(.99,.55,.28)*(.18*pow(saturate(dot(n,normalize(v+l))),16)+.084*fiber.r);
        }else if(role==7){
            sparkle=(.47*pow(saturate(dot(normalize(v+l),n)),15)+.04)*warm;
        }
        float light=exposure(i.w,n);
        float factor=(role==3||role==4)?.17:(role==2?.27:.41);
        float3 c=(rgb*lum+sparkle)*(1-factor*(1-light)*float3(1,.99,.83))+rim*(.015+.23*back)*cool;
        float3 aureole=float3(1,.482,.139);
        float shaft=saturate(.6*n.z+.65*abs(n.x)+.42*n.y);
        c+=float3(1,.682,.362)*(.28*rim+.09*pow(saturate(dot(n,edge)),5))*shaft;
        if(role==5){
            float fiber=tex2D(_Filament,i.uv).r;
            float stripe=exp(-abs(n.z-.38)*9);
            c*=.79+.22*front;
            c+=aureole*(.55*rim*back+.19*stripe*(.34+fiber)*fill+.096*shaft);
        }
        if(role==2 && _Frame<=47){
            float dist=length(i.w-_Tip.xyz);
            c*=float3(1.08,.874,.827)*(.819+.23*saturate(front));
            c+=aureole*exp(-dist*93)*.89*smoothstep(0,5,_Frame);
            c+=.065*pow(saturate(dot(normalize(v+l),n)),44);
        }
        if(role==4)c=c*1.09+.012;
        if(_Frame>=382){
            c*=float3(.89,.862,.918);
            c+=aureole*(.34*rim*shaft+.08*back);
        }
        if(_Frame>=328&&_Frame<=357)c+=aureole*.25*smoothstep(341,357,_Frame)*exp(-abs(i.w.x)*7);
        return float4(neutral(c*.935),sharp);
    }
    ENDHLSL
}
Pass {
    Cull Off ZWrite Off ZTest Always
    HLSLPROGRAM
    #pragma target 3.5
    #pragma vertex sky
    #pragma fragment skyfrag
    struct Back{float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
    Back sky(uint id:SV_VertexID){
        Back o;o.uv=float2(id==1?2:0,id==2?2:0);
        o.p=float4(o.uv*2-1,0,1);
        #if UNITY_UV_STARTS_AT_TOP
            o.uv.y=1-o.uv.y;
        #endif
        return o;
    }
    float4 skyfrag(Back i):SV_Target{
        float2 p=i.uv;
        float t=_Frame/30.;
        if(_Frame>=358 && _Frame<382)return float4(.0004,.0006,.0015,1);
        float2 r=(p-.5)*float2(1.778,1);
        float3 night=float3(.004,.012,.042);
        float3 dusk=float3(.263,.062,.043);
        float3 blue=float3(.018,.061,.129);
        float3 gold=float3(.92,.39,.102);
        float3 c=lerp(lerp(dusk,blue,smoothstep(-.11,.55,p.y)),night,smoothstep(.24,1,p.y));
        float cloud=softNoise(p*float2(5,8)+float2(t*.035,0))+.39*softNoise(p*float2(11,23)+t*.027);
        float f=smoothstep(0,.9,p.y);
        c*=.65+.6*cloud;
        c+=float3(.044,.069,.12)*exp(-length(r)*2.75);
        c+=float3(.19,.076,.039)*exp(-abs(p.y-.28+.11*cloud)*9);
        float godray=softNoise(float2((p.x-.39)/(p.y+1.15)*31+t*.11,1));
        c+=float3(.075,.032,.029)*godray*pow(1-p.y,1.14);
        if(_Frame>=301&&_Frame<=327){
            c*=.238;
            c+=float3(.298,.067,.014)*exp(-abs(r.x)*19-abs(r.y-.32)*2);
            c+=motes(p,15,.029,t)*.43;
        }
        if(_Frame>=268&&_Frame<=300)c+=gold*.114*exp(-length(r-float2(-.35,-.21))*2.5);
        c+=motes(p,17,.024,t)*.73+motes(p,6,.029,t)*.27+motes(p,4,.084,t)*.066;
        return float4(c,.17);
    }
    ENDHLSL
}
Pass {
    Cull Off ZWrite On ZTest LEqual
    HLSLPROGRAM
    #pragma target 4.0
    #pragma vertex cast
    #pragma fragment depthOnly
    ENDHLSL
}
Pass {
    Cull Off ZWrite Off ZTest Always
    HLSLPROGRAM
    #pragma target 3.5
    #pragma vertex drawFilm
    #pragma fragment bright
    sampler2D _V2Color;

    float4 bright(v2f_img v):SV_Target{
        float3 c=0;
        [unroll]for(int x=-1;x<=1;x++)[unroll]for(int y=-1;y<=1;y++){
            float3 s=tex2D(_V2Color,v.uv+float2(x,y)*float2(.00062,.0011)*2).rgb;
            float w=smoothstep(.58,.985,s.r)*smoothstep(.12,.6,s.g);
            c+=s*w;
        }
        return float4(c/9,1);
    }
    ENDHLSL
}
Pass {
    Cull Off ZWrite Off ZTest Always
    HLSLPROGRAM
    #pragma target 3.5
    #pragma vertex drawFilm
    #pragma fragment finish
    sampler2D _V2Color,_V2Glow;
    float4 finish(v2f_img v):SV_Target{
        float2 uv=v.uv;
        float4 raw=tex2D(_V2Color,uv);
        float3 c=raw.rgb;
        // Alpha carries lens focus from the actual depth of each surface.
        float blur=1-raw.a;
        if(blur>.061){
            float2 radius=float2(.00213,.00379)*blur;
            float3 acc=c;float n=1;
            float a=jitter(floor(v.pos.xy))*1.24;
            [unroll]for(int j=1;j<=16;j++){
                float2 d=float2(cos(a),sin(a))*sqrt(j/16.);
                float4 other=tex2Dlod(_V2Color,float4(uv+d*radius,0,0));
                float weight=saturate(1.4-(other.a-raw.a)*3.);
                acc+=other.rgb*weight;n+=weight;
                a+=2.39996;
            }
            c=acc/n;
        }
        float3 halo=0;float weights=0;
        [unroll]for(int x=-2;x<=2;x++)[unroll]for(int y=-2;y<=2;y++){
            float d=exp(-.35*(x*x+y*y));weights+=d;
            halo+=d*tex2D(_V2Glow,uv+float2(x*.0044,y*.0078)).rgb;
        }
        float2 p=uv*2-1;
        float g=frac(52.982*frac(dot(v.pos.xy,float2(.06711,.005837))));
        float t=_Frame/30.;
        float2 r=float2(p.x*1.778,p.y);
        float3 bloom=halo/weights;
        float3 flare=0;
        [unroll]for(int j=1;j<=8;j++){
            float2 d=float2(j*.009,0);
            flare+=(tex2D(_V2Glow,uv+d).rgb+tex2D(_V2Glow,uv-d).rgb)*(.06-.005*j);
        }
        float3 gold=float3(1,.48,.122);
        float release=smoothstep(348,357,_Frame)*(1-smoothstep(357,358,_Frame));
        float flash=smoothstep(363,378,_Frame)*(1-smoothstep(382,391,_Frame));
        float3 haze=0;
        if(_Frame>202){
            haze+=motes(uv,9,.015,t)*.2+motes(uv,3,.075,t)*.059;
            if(_Frame>=358&&_Frame<=382)haze*=flash;
            if(_Frame<258)haze+=gold*.16*exp(-abs(p.x)*12)*saturate(1-(_Frame-203)*.043);
            if(_Frame>=382)haze+=gold*.098*exp(-length(r)*2.86)*(1-smoothstep(418,445,_Frame));
        }
        haze+=gold*release*(.26*exp(-length(r)*1.72)+.31*exp(-abs(p.y)*31-abs(p.x)*2));
        haze+=gold*flash*(.018+.085*exp(-length(r)*2));
        if(_Frame>360 && _Frame<378)haze+=gold*exp(-abs(p.x)*8)*.16;
        float3 glow=(bloom*.36+flare*float3(.116,.079,.062))*(1+release+flash);
        float luma=dot(c,float3(.231,.663,.106));
        c=lerp(luma.xxx,c,1.042);
        c=pow(max(.0001,c),float3(1.057,1.067,1.053));
        c+=float3(.0017,.0036,.009)*exp(-luma*8);
        c+=glow*(.72+.28*smoothstep(.03,.3,luma))*(1-c)+haze*(1-c);
        c*=1-(.17-.14*flash)*dot(p,p)*(.67+.18*dot(p,p));
        c+=.013*(g-.5)*sqrt(max(.003,c));
        return float4(c,1);
    }
    ENDHLSL
}
}
}
