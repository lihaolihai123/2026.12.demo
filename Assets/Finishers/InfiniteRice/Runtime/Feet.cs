using Q = UnityEngine.Quaternion;
using V = UnityEngine.Vector3;

namespace InfiniteRice
{
    internal sealed partial class V7Performance
    {
        // Source frame, thigh pitch, shin pitch, ankle flexion relative to the shin.
        // The far shoe swings out while the near heel draws back. The ankle follows
        // the change of direction a few ticks later, without reversing the leg order.
        static readonly float[,] NearLeg={
            {245,68,5,16}, {246,68,2,17}, {248.6f,72,-10,14}, {249.2f,72,-9,14},
            {251,71,1,16}, {253,69,8,20}, {255,68,4,19}
        };
        static readonly float[,] FarLeg={
            {245,67,21,21}, {246,67,15,19}, {248.4f,70,31,24}, {249,70,32,25},
            {251,70,21,21}, {253,69,13,18}, {255,68,16,18}
        };
        readonly Q[,] hanging=new Q[2,2];

        void BindSeatedLegs(){
            for(int i=0;i<2;i++){
                string s=i==0?".L":".R";
                legs[i,0]=rig["足"+s];legs[i,1]=rig["ひざ"+s];legs[i,2]=rig["足首"+s];
                for(int j=0;j<2;j++){
                    var t=legs[i,j];
                    hanging[i,j]=Q.FromToRotation(legs[i,j+1].position-t.position,V.down)*t.rotation;
                }
            }
        }

        void SeatFeet(float f){
            for(int i=0;i<2;i++){
                var track=i==0?NearLeg:FarLeg;
                float shin=Curve(track,f,2);
                float point=Curve(track,f-.24f,3);
                Q outward=Q.AngleAxis(i==0?-1.5f:1.5f,V.up);
                legs[i,0].rotation=outward*Q.AngleAxis(Curve(track,f),V.right)*hanging[i,0];
                legs[i,1].rotation=outward*Q.AngleAxis(shin,V.right)*hanging[i,1];
                legs[i,2].rotation=outward*Q.AngleAxis(shin-point,V.right)*flat[i];
            }
        }
    }
}
