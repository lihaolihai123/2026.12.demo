#ifndef RICE_WAVE_INCLUDED
#define RICE_WAVE_INCLUDED
// 3.125 rounds to the same rice material as the free grains (3), retaining UV.y.
float3 RiceWave(float3 p,float2 uv){
    if(uv.x!=3.125)return p;
    float h=saturate(p.y*7.25);
    if(F>=117. && F<189.){
        // Depth dependent lag through the half roll. Keep the roots below the rim.
        float lag=pulse(F-176.5,3.3)-.44*pulse(F-181.2,2.0);
        p.x+=.017*lag*h*h;
        p.y+=.018*lag*(p.x/.17)*h;
    }else if(F>333.){
        // Compression front travels up through the pile. Lateral release reaches
        // the outer kernels a little later than the centre.
        float t=F-334.;
        float r=saturate(length(p.xz)/.174);
        float load=smoothstep(0.,5.,t-2.4*h)*(1.-smoothstep(11.,19.,t-2.1*r));
        float rise=pulse(t-19.8-3.6*r,3.4)-.29*pulse(t-26.-3.*r,3.5)+.08*pulse(t-32.-2.*r,3.8);
        float ripple=sin(14.*r-.76*t+3.*p.x)*pulse(t-16.,11.);
        p.y+=h*(.014*rise-.012*load+.004*ripple);
        p.xz*=1.+h*(.089*load-.058*rise+.021*ripple);
    }
    return p;
}
#endif
