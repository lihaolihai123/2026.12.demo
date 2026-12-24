using System.Collections.Generic;
using Cd.Combat;
using InfiniteRice;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Cd.Duel
{
    // The battle clock is the sole owner of the timeline, including during pause and restart.
    internal sealed class RicePlayback
    {
        const int StageLayer = 30;
        readonly Camera arena;
        readonly Canvas hud;
        readonly RiceFinisher prefab;
        readonly List<Light> arenaLights = new();
        RiceFinisher shot;
        Transform victim;
        FighterMotion reaction;
        int lastTick;

        public RicePlayback(Camera camera, DuelHud display, RiceFinisher source)
        {
            arena = camera;
            hud = display ? display.GetComponent<Canvas>() : null;
            prefab = source;
        }

        public void Sample(int tick, GameObject target, bool targetFish)
        {
            if (tick == 0) { Close(); return; }
            if (!shot)
            {
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.isActiveAndEnabled && light.gameObject.scene == arena.gameObject.scene)
                    {
                        arenaLights.Add(light);
                        light.enabled = false;
                    }
                shot = Object.Instantiate(prefab);
                shot.playOnStart = false;
                shot.Prepare();
                victim = new GameObject("Impact target").transform;
                victim.SetParent(shot.targetAnchor, false);
                reaction = new FighterMotion(Object.Instantiate(target,victim).transform, targetFish);
                foreach (Transform t in shot.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = StageLayer;
                shot.Lens.cullingMask = 1 << StageLayer;
                shot.Lens.GetUniversalAdditionalCameraData().volumeLayerMask = 1 << StageLayer;
                arena.enabled = false;
                if (hud) hud.enabled = false;
            }
            if (lastTick == tick) return;
            lastTick = tick;
            shot.Seek(tick / 60f);
            // The first two sets have no opponent. Only the impact court uses TargetAnchor.
            bool visible = shot.Frame >= 289 && shot.Frame < 333;
            victim.gameObject.SetActive(visible);
            if (!visible) return;
            var guard = new FighterSnapshot(0,0,-1,FighterStateType.Guard,1,100,0,actionFrame:12);
            reaction.Apply(guard,tick,false,0,false,12);
            var toward = shot.Lens.transform.position - victim.position;
            toward.y = 0;
            if (toward.sqrMagnitude > .01f)
                victim.rotation = Quaternion.LookRotation(toward) * Quaternion.Euler(0,90,0);
        }

        public void Close()
        {
            if (!shot) return;
            shot.gameObject.SetActive(false);
            Object.Destroy(shot.gameObject);
            shot = null;
            reaction = null;
            victim = null;
            lastTick = 0;
            foreach (var light in arenaLights) if (light) light.enabled = true;
            arenaLights.Clear();
            if (arena) arena.enabled = true;
            if (hud) hud.enabled = true;
        }
    }
}
