using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRice
{
    // A single stereo bus. The Unity thread projects each emitter through the shot
    // camera. Only decoded clip data and numeric coefficients reach the mixer.
    [RequireComponent(typeof(AudioSource)),DisallowMultipleComponent]
    public sealed class RiceStereo : MonoBehaviour
    {
        RiceFinisher owner;
        AudioSource output;
        Mixer mixer;
        int hz;
        bool running;
        readonly object gate=new object();
        double cursor;
        float rate;
        float previousTime;

        internal void Bind(RiceFinisher show,AudioSource source){
            owner=show;output=source;
            var bank=new Mixer();
            output.clip=bank.coast;
            hz=AudioSettings.outputSampleRate;
            lock(gate)mixer=bank;
        }

        void LateUpdate(){
            if(!owner || !output)return;
            bool live=owner.AudioPlaying && owner.speed>0 && owner.soundLevel>0;
            if(!live){
                if(running){output.Stop();running=false;}
                return;
            }
            mixer.Project(owner);
            lock(gate){
                var now=owner.Seconds;
                if(!running || now<previousTime || Math.Abs(cursor-now)>.085*Math.Max(1,owner.speed)){
                    cursor=now;
                    mixer.Reset();
                }
                previousTime=now;
                rate=owner.speed;
                mixer.Publish();
            }
            if(!running){output.Play();running=true;}
        }

        void OnAudioFilterRead(float[] data,int channels){
            Array.Clear(data,0,data.Length);
            lock(gate){
                if(mixer==null || rate<=0 || hz<=0)return;
                mixer.Render(data,channels,cursor,rate/(double)hz);
                cursor+=data.Length/channels*rate/(double)hz;
            }
        }

        // Render the same film mix into an interleaved stereo buffer for frame capture.
        // No AudioSource, listener or playback is required for an offline capture.
        public sealed class Mixer
        {
            sealed class Sound {
                internal readonly float[] pcm;
                internal readonly int hz,channels;
                internal readonly AudioClip clip;
                public Sound(string name){
                    clip=Resources.Load<AudioClip>("RiceFoley/"+name);
                    if(!clip)throw new InvalidOperationException("Missing RiceFoley/"+name);
                    hz=clip.frequency;channels=clip.channels;
                    pcm=new float[clip.samples*channels];
                    if(!clip.GetData(pcm,0))throw new InvalidOperationException("Cannot read "+name);
                }
                internal float Read(double p,int side){
                    if(p<0)return 0;
                    int i=(int)p;
                    float f=(float)(p-i);
                    i=i*channels+(channels>1?side:0);
                    if(i+channels>=pcm.Length)return 0;
                    return pcm[i]+(pcm[i+channels]-pcm[i])*f;
                }
            }
            struct Space { internal float left,right,delay,tone,echo; }
            struct State { internal Space last; internal float l,r; internal bool active; }
            static RiceCueSound[] Cues=>RiceSoundCuts.List;
            readonly Sound[] clips=new Sound[Cues.Length];
            Space[] current=new Space[Cues.Length],next=new Space[Cues.Length];
            readonly State[] memory=new State[Cues.Length];
            internal AudioClip coast=>clips[0].clip;
            public Mixer(){
                var cache=new Dictionary<string,Sound>();
                for(int i=0;i<clips.Length;i++){
                    var key=Cues[i].clip;
                    if(!cache.TryGetValue(key,out var source))cache.Add(key,source=new Sound(key));
                    clips[i]=source;
                }
            }
            static float Ramp(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            internal void Project(RiceFinisher show){
                float t=show.Seconds;
                for(int i=0;i<Cues.Length;i++){
                    var c=Cues[i];
                    if(t<c.start-.33f||t>c.start+c.span+.33f)continue;
                    float u=Ramp(0,c.span,t-c.start);
                    float pan=Mathf.Lerp(c.x0,c.x1,u),distance=Mathf.Lerp(c.d0,c.d1,u);
                    show.Locate(c.target,ref pan,ref distance);
                    if(i==0){
                        // The listener leaves the shore and returns. Make room for close foley.
                        distance+=10*(Ramp(3.57f,4.99f,t)-Ramp(7.88f,8.44f,t))
                             +2.2f*(Ramp(8.88f,9.43f,t)-Ramp(11.66f,12.21f,t))
                             +4*(Ramp(12.3f,13.2f,t)-Ramp(14.27f,15.2f,t));
                    }
                    pan=Mathf.Clamp(pan*1.14f,-.97f,.97f);
                    float attenuation=1/(.43f+.57f*distance);
                    float volume=show.soundLevel*c.level*attenuation;
                    // Equal-power stereo, up to 0.48 ms interaural difference. More
                    // distant objects lose high frequencies before the reflected tail.
                    next[i]=new Space{
                        left=volume*Mathf.Sqrt(.5f-.47f*pan),
                        right=volume*Mathf.Sqrt(.5f+.47f*pan),
                        delay=.00048f*pan*clips[i].hz*c.rate,
                        tone=Mathf.Clamp(1.22f/(.52f+distance),.092f,.98f),
                        echo=Mathf.Clamp(.055f*distance,.035f,.23f)
                    };
                }
            }
            internal void Publish(){var temp=current;current=next;next=temp;}
            public void Reset()=>Array.Clear(memory,0,memory.Length);
            public void Capture(RiceFinisher show,float[] stereo,int sampleRate){
                Array.Clear(stereo,0,stereo.Length);
                Project(show);Publish();
                Render(stereo,2,show.Seconds,1.0/sampleRate);
            }

            internal void Render(float[] buffer,int channels,double time,double step){
                int frames=buffer.Length/channels;
                for(int j=0;j<Cues.Length;j++){
                    var cue=Cues[j];
                    double start=time-cue.start;
                    if(start>=cue.span||start+frames*step<=0){memory[j].active=false;continue;}
                    ref var state=ref memory[j];
                    var s=clips[j];
                    var to=current[j];
                    var from=state.active?state.last:to;
                    state.last=to;state.active=true;
                    double speed=s.hz*cue.rate;
                    float inv=1f/frames;
                    for(int i=0;i<frames;i++){
                        double t=start+i*step;
                        if(t<0||t>=cue.span)continue;
                        float w=(i+1)*inv;
                        float delay=from.delay+(to.delay-from.delay)*w;
                        float tone=from.tone+(to.tone-from.tone)*w;
                        float reflection=from.echo+(to.echo-from.echo)*w;
                        float gl=from.left+(to.left-from.left)*w;
                        float gr=from.right+(to.right-from.right)*w;
                        float envelope=Math.Min(1,Math.Min((float)t/cue.fadeIn,(cue.span-(float)t)/cue.fadeOut));
                        double p=t*speed;
                        float l=s.Read(p-Math.Max(0,delay),0);
                        float r=s.Read(p+Math.Min(0,delay),1);
                        state.l+=tone*(l-state.l);
                        state.r+=tone*(r-state.r);
                        l=envelope*(gl*state.l+gr*reflection*s.Read(p-speed*.037,1));
                        r=envelope*(gr*state.r+gl*reflection*s.Read(p-speed*.057,0));
                        int k=i*channels;
                        if(channels==1)buffer[k]+=.5f*(l+r);
                        else {buffer[k]+=l;buffer[k+1]+=r;}
                    }
                }
                for(int k=0;k<buffer.Length;k++){
                    float v=buffer[k]*1.38f;
                    buffer[k]=v/(1+.52f*v*v);
                }
            }
        }
    }
}
