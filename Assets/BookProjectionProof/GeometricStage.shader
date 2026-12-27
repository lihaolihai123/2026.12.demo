Shader "Hidden/BookProjectionLab/GeometricStage"
{
    SubShader {
    Cull Off ZWrite On ZTest LEqual
    HLSLINCLUDE
    #include "UnityCG.cginc"
    float4x4 _ToPage,_BookToWorld,_ToSpine;
    float _Placement;
    float4 _BookFocus;
    sampler2D _Grain,_Paint,_Leaf,_Details,_Diffuse,_LightMapBook;
    float4 _Bend,_Category,_Params,_Tint,_DiffuseST;
    float4x4 _BattleVP,_BattleView,_WideVP,_WideView;
    sampler2D _BattleRGB,_BattleRange,_WideRGB,_WideRange;
    float4 _Match;
    struct Input {
        float4 pos:POSITION; float3 norm:NORMAL; float4 col:COLOR;
        float2 uv:TEXCOORD0; float2 ref:TEXCOORD1; float2 weight:TEXCOORD2; float2 detail:TEXCOORD3;
    };
    struct V {
        float4 pos:SV_POSITION;
        float3 unfolded:TEXCOORD0; float3 w:TEXCOORD1; float3 n:TEXCOORD2; float3 rgb:TEXCOORD3;
        float4 st:TEXCOORD4; float4 link:TEXCOORD5; float3 level:TEXCOORD6;float2 gutter:TEXCOORD7;
    };
    float3 lightSpace(float3 p){
        return float3(.5+(p.x+.56*p.y)/5,.5+(p.z+.44*p.y)/4,.72-p.y*.34);
    }
    float2 rotatePage(float2 v){
        float s=_Bend.x*_Bend.z,c=_Bend.y;
        return float2(c*v.x-s*v.y,s*v.x+c*v.y);
    }
    V stage(Input i){
        V o;
        o.level=mul(unity_ObjectToWorld,i.pos).xyz;
        float3 q=mul(_ToPage,float4(o.level,1)).xyz;
        // Depth foreshortening for distant scenery. The close combat strip stays in metric proportion.
        float rawZ=q.z;
        float dz=max(0,q.z-.72);
        float perspective=1/(1+dz*.92);
        q.z=(min(q.z,.72)+.635)*.77-.695+dz*.50/(1+dz*1.03);
        q.x*=perspective;
        q.y*=perspective*(1-.52*smoothstep(.23,1.79,rawZ));
        float peak=max(q.y-.5,0);
        q.y=min(q.y,.5)+peak/(1+peak*2.3);
        q.y=q.y<0?.012+.022/(1-22*q.y):.034+q.y;
        if(_Category.x<0)q=o.level;
        o.unfolded=q;
        float3 n=normalize(mul((float3x3)_ToPage,UnityObjectToWorldNormal(i.norm)));
        // The common world-to-book transform preserves rigid silhouettes until closing.
        q.y=q.y*_Bend.w+.0015;
        q.xy=rotatePage(q.xy);
        n.y/=max(.05,_Bend.w);n.xy=rotatePage(n.xy);
        o.w=q;o.n=normalize(n);
        float3 local=q;
        o.gutter=float2(.3,.3);
        if(_Placement==1){
            local=float3(q.x*11.2,q.z*6.58,q.y*8);
        }else if(_Placement==2){
            // The moving miniature roots already carry each cover's angle and scale.
            local=float3(.137*q.x,.129*q.z,.112*q.y+.00019);
            float3 spine=mul(_ToSpine,float4(local,1)).xyz;
            o.gutter=spine.xy;
        }else if(_Placement==3){
            local=float3(-_Bend.x*(.038+min(.80+2.38*abs(q.x),q.y*7.58)),1.25+12.8*q.z,12*q.x*_Bend.x);
        }
        o.pos=mul(UNITY_MATRIX_VP,mul(_BookToWorld,float4(local,1)));
        o.st=float4(_Category.x==0?i.uv*_DiffuseST.xy+_DiffuseST.zw:i.uv,i.detail);
        o.link=float4(i.ref,i.weight);
        o.rgb=lerp(1,pow(max(.002,i.col.rgb),2.2),_Params.z);
        return o;
    }
    V lightVert(Input i){
        V o=stage(i);
        float3 suv=lightSpace(o.w);
        #if defined(UNITY_REVERSED_Z)
            suv.z=1-suv.z;
        #endif
        o.pos=float4(suv.xy*2-1,suv.z,1);
        #if UNITY_UV_STARTS_AT_TOP
            o.pos.y=-o.pos.y;
        #endif
        return o;
    }
    float coverage(V v){
        float attenuation=1;
        float3 p=v.unfolded;
        clip(float4(1.305-abs(p.x),.904-abs(p.z),p.y,p.x*_Bend.x));
        clip(v.w.x*_Bend.x-.00028);
        if(_Placement==2){
            clip(v.gutter.x*_Bend.x-.00035);
            if(v.gutter.y<.006)clip(abs(v.gutter.x)-.0105);
        }
        if(_Bend.w<.18)clip(_Bend.w/.18-frac(52.982*frac(dot(v.pos.xy,float2(.06711,.005837)))));
        if(_Category.z>.5){
            bool distantGrove=(_Category.x==1 && _Category.y==10);
            float4 leaf=tex2Dbias(_Leaf,float4(v.st.xy,0,distantGrove?-1.16:-.54));
            clip(leaf.a-(distantGrove?.544:(_Category.x==1?.442:.421)));
            attenuation=.31+leaf.r*1.26;
        }
        else if(_Category.x==0 && _Params.w>0)clip(tex2D(_Diffuse,v.st.xy).a*_Tint.a-_Params.w);
        return attenuation;
    }
    float4 shadowFrag(V v):SV_Target{
        coverage(v);
        return lightSpace(v.w).z;
    }
    float visibility(float3 p,float ndl){
        float3 proj=lightSpace(p);
        proj.z-=.00056+.0012*(1-saturate(ndl));
        float lit=0;
        [unroll]for(int i=-1;i<=1;i++)[unroll]for(int j=-1;j<=1;j++)
            lit+=step(proj.z,tex2D(_LightMapBook,proj.xy+float2(i,j)*.00058).r);
        return lit/9;
    }
    float hash21(float2 p){return frac(sin(dot(p,float2(41.31,67.811)))*2354.33);}
    // SourceVP uses Unity's camera projection before GPU render-target flipping.
    // Range stores 6 / (eye depth + 4). Compare in metres, allowing for RHalf
    // quantisation at distance and fading gracefully at discontinuities.
    float4 sampleCapture(float3 level,float4x4 vp,float4x4 view,sampler2D rgbTex,sampler2D rangeTex){
        float4 world=float4(level,1);
        float4 h=mul(vp,world);
        float z=-mul(view,world).z;
        if(h.w<=.0001 || z<=.01)return 0;
        float2 uv=.5+.5*h.xy/h.w;
        float2 room=min(uv,1-uv);
        float border=smoothstep(.006,.055,min(room.x,room.y));
        if(border<=0)return 0;
        float depth=tex2Dlod(rangeTex,float4(uv,0,0)).r;
        float delta=abs(6.0/max(depth,.0001)-(z+4.0));
        float tolerance=.065+.0035*z;
        float confidence=border*(1-smoothstep(tolerance*.29,tolerance,delta));
        return float4(tex2Dbias(rgbTex,float4(uv,0,-.4)).rgb,confidence);
    }
    float4 paint(V v):SV_Target{
        float leaves=coverage(v);
        float sharpness=1-saturate(abs(1-_BookFocus.x*v.pos.w)*_BookFocus.y*.56);
        float3 n=normalize(v.n);
        float family=_Category.x,k=_Category.y,cold=_Category.w;
        float3 base=v.rgb;
        float2 u=v.link.xy/max(v.link.z,.00001);
        float2 margin=min(u,1-u);
        float mask=saturate(v.link.w*_Params.y);
        if(family==1) mask*=smoothstep(0,.006,margin.x)*smoothstep(0,.031,margin.y);
        float3 pigment=tex2Dbias(_Paint,float4(u,0,family==1?-.46:-.56)).rgb;
        float3 softPaint=family==1?tex2Dlod(_Paint,float4(saturate(u),0,2.49)).rgb:tex2Dbias(_Paint,float4(u,0,1.48)).rgb;
        pigment=max(.0002,pigment+(pigment-softPaint)*(family==1?.151:.249));
        float4 chart=tex2D(_Details,v.st.zw);
        if(family<.5)base*=tex2D(_Diffuse,v.st.xy).rgb*_Tint.rgb;
        else if(family==1)base=lerp(base,pigment,mask*.76);
        float3 L=normalize(float3(-.56,1,-.44));
        float nl=dot(n,L);
        float lit=visibility(v.w,nl);
        if(family<0){
            float2 pos=v.unfolded.xz;
            float2 rim=float2(1.304,.903)-abs(pos);
            float3 c0=k<.5?float3(.195,.132,.085):k<1.5?float3(.18,.225,.115):float3(.45,.59,.82);
            float2 q=pos*float2(17,23);
            if(_Match.x>.5){
                float2 edgeUV=float2(.5+pos.x*.312,.085+pos.y*.076);
                float3 textureEdge=tex2D(_BattleRGB,edgeUV).rgb;
                c0=lerp(c0,textureEdge,.83);
            }
            c0*=.93+.052*sin(q.y+sin(2*q.x+q.y*.8))+.08*hash21(floor(pos*683));
            if(v.unfolded.y<.0129)c0=float3(.17,.072,.025);
            if(min(rim.x,rim.y)<.0024)c0=float3(.83,.42,.09);
            return float4(c0*(.55+.44*lit)*(.61+.39*smoothstep(0,.1,abs(pos.x))),1);
        }
        float3 tint=lerp(float3(1.19,1.1,.93),float3(.87,.987,1.16),cold);
        float3 ambient=lerp(float3(.43,.51,.64),float3(.33,.46,.68),cold);
        float3 light=ambient*(.82+.2*n.y)+tint*(.038+max(0,nl)*lit);
        if(_Category.z>.5)light=ambient*.89+tint*(.14+(.28+abs(nl)*.55)*lit);
        float ao=1;
        bool machine=(family==2 && k<=3)||(family==1 && (k==0||k==3||k==15));
        if(machine)ao=lerp(1,.3+.46*chart.r+.24*chart.g,.79);
        bool water=family==2 && (k==13||k==14);
        bool falls=family==2 && (k==15||k==16||k==17);
        if(water){
            float2 q=v.level.xz;
            float4 noise=tex2D(_Grain,q*.47);
            float s=(noise.r+noise.g-1)*.83+sin(q.x*11+sin(q.y*12)+_Params.x*.4)*sin(q.y*22+noise.b*6)*.28;
            float ripple=pow(saturate(.5+.5*s),13);
            float3 sea=lerp(float3(.081,.106,.124),float3(.41,.327,.199),.5+s*.20);
            float3 ice=lerp(float3(.13,.31,.54),float3(.41,.68,.87),.43+s*.08);
            base=lerp(lerp(sea,ice,cold),pigment,.32*mask)+ripple*.125;
            if(_Match.x>.5){
                float2 bed=float2(.5+v.unfolded.x*.363,.11+v.unfolded.z*.087+.015*s);
                float3 wet=tex2D(_BattleRGB,bed).rgb;
                base=lerp(base,wet,.63)+ripple*.11;
            }
        }
        if(falls){
            float2 q=v.level.xy;
            float a=sin(q.x*55+_Params.x+sin(q.x*12)*5+sin(q.y*6));
            base=lerp(float3(.15,.39,.51),float3(.94,1,1),.53+.36*a);
            light=light*.64+.38;
        }
        if((family==1&&(k==3||k==15))||(family==2&&k==4))
            base=lerp(base,float3(.075,.21,.29)+.21*saturate(n.y),.60);
        if(family==2 && k==25)base=lerp(base,float3(.91,.937,1.),.42);
        if(family==2 && k==27)base=lerp(base,float3(.19,.395,.728),.36);
        float3 col=base*light*ao*leaves;
        // The lower face of the distant gorge is hidden in the flat game camera.
        // Use the original material's painted cliff and strata in compressed page space.
        if(family==1 && k==9){
            float2 q=float2(v.unfolded.x*.72+v.unfolded.z*.13,v.unfolded.z+v.unfolded.y);
            float4 broad=tex2D(_Grain,q*1.14);
            float4 cut=tex2D(_Grain,q*float2(6,2)+broad.ra*.042);
            float4 strata=tex2D(_Grain,float2(q.x+.021*broad.g,q.y-.13*q.x)*float2(1.1,9.2));
            float2 mountUV=float2(.558+.164*tanh(v.unfolded.x*2.32),.42+.397*v.unfolded.z+.29*v.unfolded.y);
            mountUV.y=clamp(mountUV.y,.016,.986);
            float3 cliff=tex2D(_Paint,mountUV).rgb;
            float3 strataTint=lerp(float3(.068,.077,.169),float3(.57,.291,.166),saturate(.55*cut.r+.49*strata.a));
            float3 rock=lerp(strataTint,cliff,.69);
            rock*=.54+.34*broad.r+.32*strata.r+.30*cut.g-.21*(1-smoothstep(.01,.075,cut.b));
            col=lerp(rock*float3(.93,.962,1.035),col,.78*mask);
        }
        if(family==2 && !water && !falls)
            col=lerp(col,pigment*(.746+.239*saturate(nl)*lit+.161*lit),mask);
        if((family==1&&k==4)||(family==2&&k==21)) col=base*float3(3.1,2.45,1.6)+float3(.44,.162,.031);
        if(family==1 && k==5){
            float4 g=tex2D(_Grain,v.level.xz*float2(.2,.48));
            col*=.41+.32*g.a+.13*g.g+.05*hash21(floor(v.level.xz*24));
        }
        if(family==1 && (k==9||k==10))col=lerp(col,float3(.282,.205,.28),.089);
        col=col/(.8+.43*col);
        col=lerp(dot(col,float3(.22,.7,.08)).xxx,col,1.105);
        // Reproject the original, unbent vertex positions. The two calibrated
        // views share geometry, so an occluded face keeps its own surface.
        float4 mainShot=0,wideShot=0;
        if(_Match.x>.5)mainShot=sampleCapture(v.level,_BattleVP,_BattleView,_BattleRGB,_BattleRange);
        if(_Match.y>.5 && mainShot.a<.999)wideShot=sampleCapture(v.level,_WideVP,_WideView,_WideRGB,_WideRange);
        float fill=wideShot.a*(1-mainShot.a)*.89;
        float coverageRGB=mainShot.a+fill;
        float strength=_Category.z>.5?.51:(falls?.54:(water?.88:.84));
        float3 actual=mainShot.rgb*mainShot.a+wideShot.rgb*fill;
        col=col*(1-strength*coverageRGB)+actual*strength*(.87+.13*lit);
        float seam=1-smoothstep(.0,.035,abs(v.w.x));
        col*=1-.42*seam;
        if(_Placement==2){
            float glint=exp(-abs(v.gutter.x)*49);
            col+=float3(.32,.147,.027)*glint;
        }
        if(_Placement==3){
            float bounce=pow(saturate(1-abs(v.unfolded.x)*.58),3);
            col=col*float3(.59,.64,.75)+float3(.006,.015,.031)+bounce*float3(.246,.087,.019);
            if(v.unfolded.z<-.872)col+=float3(.33,.14,.025);
        }
        return float4(max(.001,col),sharpness);
    }
    ENDHLSL
    Pass {
        Name "FoldShadow"
        HLSLPROGRAM
        #pragma target 4.0
        #pragma vertex lightVert
        #pragma fragment shadowFrag
        ENDHLSL
    }
    Pass {
        Name "FoldColor"
        HLSLPROGRAM
        #pragma target 4.0
        #pragma vertex stage
        #pragma fragment paint
        ENDHLSL
    }
    }
}
