using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace InfiniteRice
{
    /// <summary>Local controls for the standalone preview scene only.</summary>
    [RequireComponent(typeof(RiceFinisher)),DisallowMultipleComponent]
    public sealed class RicePreviewInput : MonoBehaviour
    {
        RiceFinisher show;
#if UNITY_STANDALONE && !UNITY_EDITOR
        int previousRate;
        void OnEnable()
        {
            show=GetComponent<RiceFinisher>();
            previousRate=Application.targetFrameRate;
            Application.targetFrameRate=60;
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-rice-once")<0)return;
            show.repeat=false;
            show.Completed+=Exit;
        }
        void Exit()
        {
            Debug.Log($"Infinite Rice finished at {show.Seconds:F3} s, tracks={show.ActiveTracks}, target children={show.targetAnchor.childCount}.");
            Application.Quit();
        }
        void OnDisable()
        {
            Application.targetFrameRate=previousRate;
            if(show)show.Completed-=Exit;
        }
#else
        void OnEnable()=>show=GetComponent<RiceFinisher>();
#endif
        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var keys=Keyboard.current;
            if(keys==null||!show.isActiveAndEnabled)return;
            if(keys.rKey.wasPressedThisFrame)show.Play();
            if(keys.spaceKey.wasPressedThisFrame){
                if(show.Playing)show.Pause();else show.Resume();
            }
            int step=(keys.rightArrowKey.wasPressedThisFrame?1:0)-(keys.leftArrowKey.wasPressedThisFrame?1:0);
            if(step!=0){show.Pause();show.Seek(show.Seconds+step/60f);}
#if UNITY_STANDALONE && !UNITY_EDITOR
            if(keys.escapeKey.wasPressedThisFrame)Application.Quit();
#endif
#endif
        }
    }
}
