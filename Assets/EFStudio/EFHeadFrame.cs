using UnityEngine;
namespace EFStudio {
 [ExecuteAlways,DisallowMultipleComponent]
 public sealed class EFHeadFrame : MonoBehaviour {
    public Transform head;
    public Quaternion rest;
    public Renderer[] targets;
    MaterialPropertyBlock block;
    void LateUpdate() => Apply();
    public void Apply(){
        if(!head||targets==null)return;
        block ??= new MaterialPropertyBlock();
        var rotation=head.rotation*Quaternion.Inverse(rest);
        foreach(var r in targets){
            if(!r)continue;
            r.GetPropertyBlock(block);
            block.SetVector("_Head",head.position);
            block.SetVector("_Front",rotation*Vector3.back);
            block.SetVector("_Up",rotation*Vector3.up);
            r.SetPropertyBlock(block);
        }
    }
 }
}
