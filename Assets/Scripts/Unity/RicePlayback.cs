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
        internal Camera Lens => shot ? shot.Lens : null;
        Transform victim;
        FighterMotion reaction;
        int lastTick;
        bool paused, showing, wasEnabled, hudWasEnabled;

        public RicePlayback(Camera camera, DuelHud display, RiceFinisher source)
        {
            arena = camera;
            hud = display ? display.GetComponent<Canvas>() : null;
            prefab = source;
        }

        // Slide along the visible arc of the actual gold ring in Porcelain.Bowl.
        // Project after SampleBattle has applied both the handheld lens and vessel.
        internal Vector2 RimViewport(float travel)
        {
            if (!shot || !shot.Vessel || !shot.Lens) return new Vector2(.67f, .28f);
            var pot = shot.Vessel;
            var camera = shot.Lens;
            Vector3 front = pot.InverseTransformPoint(camera.transform.position);
            front.y = 0;
            front.Normalize();
            Vector3 side = Vector3.Cross(front, Vector3.up);
            if (Vector3.Dot(pot.TransformDirection(side), camera.transform.right) < 0) side = -side;
            float angle = Mathf.Lerp(-1.08f, 1.08f, travel);
            Vector3 rim = Vector3.up * .148f + .188f * (front * Mathf.Cos(angle) + side * Mathf.Sin(angle));
            return camera.WorldToViewportPoint(pot.TransformPoint(rim));
        }

        public void SetPaused(bool paused)
        {
            this.paused = paused;
            if (shot) shot.soundLevel = paused ? 0 : DuelEffects.Volume;
        }

        public void Sample(int tick, GameObject target, bool targetFish)
        {
            if (tick == 0) { Close(); return; }
            if (!shot)
            {
                if (!prefab) throw new System.InvalidOperationException("缺少无量白饭演出预制体。");
                wasEnabled = arena.enabled;
                hudWasEnabled = hud && hud.enabled;
                showing = true;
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
            // The mixer needs every rendered frame, even when the battle tick repeats.
            shot.SampleBattle(tick / (float)MatchRules.FramesPerSecond, paused ? 0 : DuelEffects.Volume);
            if (lastTick == tick) return;
            lastTick = tick;
            bool visible = shot.TargetVisible;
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
            if (!showing) return;
            showing = false;
            if (shot)
            {
                shot.gameObject.SetActive(false);
                Object.Destroy(shot.gameObject);
            }
            shot = null;
            reaction = null;
            victim = null;
            lastTick = 0;
            foreach (var light in arenaLights) if (light) light.enabled = true;
            arenaLights.Clear();
            if (arena) arena.enabled = wasEnabled;
            if (hud) hud.enabled = hudWasEnabled;
        }
    }
}
