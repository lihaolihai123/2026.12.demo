using System;
using Cd.Combat;
using Cd.Combat.PlanV1;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using MoveId = Cd.Combat.PlanV1.MoveId;

namespace Cd.Duel
{
    /// <summary>Plan V1 fixed-tick rules presented with the project's existing fighter, stage and HUD.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class PlanV1DuelController : MonoBehaviour
    {
        const float TickSeconds = 1f / GamePlanV1.FramesPerSecond;
        [FormerlySerializedAs("fighter"), SerializeField] GameObject fighterPrefab;
        [SerializeField] GameObject rivalPrefab;
        [SerializeField] MeshRenderer backdrop;
        [SerializeField] DuelHud hud;
        [SerializeField] CloudeDuel legacyNetworkDriver;
        [SerializeField] bool useLegacyNetwork;
        [SerializeField] bool cpuOpponent;
        DuelV1Simulator match;
        CloudeView one, two;
        Camera lens;
        MaterialPropertyBlock stageData;
        double accumulator;
        bool help, paused;
        float finish;
        MoveId? pendingOne, pendingTwo;
        DuelInput sampledOne, sampledTwo;

        void Awake()
        {
            if (!useLegacyNetwork && Array.IndexOf(Environment.GetCommandLineArgs(), "-duelOnline") < 0) return;
            enabled = false;
            if (legacyNetworkDriver)
                legacyNetworkDriver.StartLegacyNetwork();
            else
                Debug.LogError("-duelOnline was requested in PlanV1Duel, but the legacy CloudeDuel network driver is not assigned.", this);
        }

        public void Configure(GameObject fighter, GameObject rival, MeshRenderer stage, DuelHud duelHud)
        { fighterPrefab = fighter; rivalPrefab = rival; backdrop = stage; hud = duelHud; }

        void Start()
        {
            if (!fighterPrefab)
                throw new InvalidOperationException("PlanV1DuelController is missing the Cloude fighter prefab. Recreate the Plan V1 scene from Tools > AI娘计划案 > Create Plan V1 Scene, or assign Assets/Prefabs/Characters/Cloude.prefab in the Inspector.");
            if (!rivalPrefab) rivalPrefab = fighterPrefab;
            lens = GetComponent<Camera>();
            lens.orthographic = true;
            var sharedAnimations = fighterPrefab.GetComponentInChildren<Animator>()?.runtimeAnimatorController;
            if (!sharedAnimations) sharedAnimations = rivalPrefab.GetComponentInChildren<Animator>()?.runtimeAnimatorController;
            one = new CloudeView(fighterPrefab, "P1 · Cloude", sharedAnimations);
            two = new CloudeView(rivalPrefab, "P2", sharedAnimations);
            stageData = new MaterialPropertyBlock();
            match = new DuelV1Simulator(430, 1170);
            if (hud)
            {
                hud.healthMaximum = GamePlanV1.StartingHealth;
                hud.pulseLength = (float)(GamePlanV1.GetMove(MoveId.R01).Far / 200.0);
                hud.Begin(cpuOpponent, ToSnapshot(match.State));
            }
            Present(0);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || match == null) return;
            if (keyboard.rKey.wasPressedThisFrame) { Restart(false); return; }
            if (keyboard.tabKey.wasPressedThisFrame) { cpuOpponent = !cpuOpponent; Restart(false); return; }
            if (!paused && match.State.Phase == DuelPhase.RoundEnded && keyboard.nKey.wasPressedThisFrame)
            {
                match.StartNextRound(); accumulator = 0; finish = 0;
                if (hud) hud.Begin(cpuOpponent, ToSnapshot(match.State));
            }
            if (keyboard.f1Key.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)
            {
                paused = !paused;
                help = paused;
                if (hud && hud.instructions) hud.instructions.SetActive(help);
                sampledOne = sampledTwo = default; pendingOne = pendingTwo = null; accumulator = 0;
            }
            if (!paused && match.State.Phase == DuelPhase.Playing)
            {
                Sample(keyboard);
                accumulator += Math.Min(Time.deltaTime, .1f);
                while (accumulator >= TickSeconds && match.State.Phase == DuelPhase.Playing)
                {
                    var a = Merge(sampledOne, pendingOne);
                    var b = cpuOpponent ? SparInput() : Merge(sampledTwo, pendingTwo);
                    match.Step(a, b);
                    pendingOne = pendingTwo = null;
                    sampledOne = sampledTwo = default;
                    accumulator -= TickSeconds;
                    PresentEvents();
                }
            }
            if (match.State.Phase == DuelPhase.RoundEnded || match.State.Phase == DuelPhase.MatchEnded)
                finish += Time.deltaTime;
            if (hud) hud.Advance(Time.deltaTime);
            Present(Time.deltaTime);
        }

        void Sample(Keyboard k)
        {
            // Preserve the former CloudeDuel keyboard layout. Press edges remain queued until a logic tick.
            int h1 = Axis(k.aKey.isPressed, k.dKey.isPressed);
            int h2 = Axis(k.leftArrowKey.isPressed, k.rightArrowKey.isPressed);
            var p1 = new DuelInput(h1, k.sKey.isPressed, k.hKey.isPressed,
                k.wKey.wasPressedThisFrame, k.qKey.isPressed, k.eKey.isPressed);
            var p2 = new DuelInput(h2, k.downArrowKey.isPressed,
                k.digit0Key.isPressed || k.numpad0Key.isPressed,
                    k.upArrowKey.wasPressedThisFrame, k.rightShiftKey.isPressed,
                k.enterKey.isPressed || k.numpadEnterKey.isPressed);
            sampledOne = Merge(p1, pendingOne);
            sampledTwo = Merge(p2, pendingTwo);
            if (k.jKey.wasPressedThisFrame) pendingOne = Resolve(k, false, true);
            if (k.kKey.wasPressedThisFrame) pendingOne = Resolve(k, false, false);
            if (k.uKey.wasPressedThisFrame) pendingOne = k.sKey.isPressed ? MoveId.P03 : MoveId.P02;
            if (k.iKey.wasPressedThisFrame) pendingOne = k.sKey.isPressed ? MoveId.K03 : MoveId.K02;
            if (k.spaceKey.wasPressedThisFrame) pendingOne = match.State.Player.Y > 0 ? MoveId.R02 : MoveId.R01;
            if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) pendingTwo = Resolve(k, true, true);
            if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) pendingTwo = Resolve(k, true, false);
            if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) pendingTwo = k.downArrowKey.isPressed ? MoveId.P03 : MoveId.P02;
            if (k.digit5Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame) pendingTwo = k.downArrowKey.isPressed ? MoveId.K03 : MoveId.K02;
            if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) pendingTwo = match.State.Rival.Y > 0 ? MoveId.R02 : MoveId.R01;
        }

        MoveId Resolve(Keyboard k, bool second, bool punch)
        {
            bool crouch = second ? k.downArrowKey.isPressed : k.sKey.isPressed;
            bool up = second ? k.upArrowKey.isPressed : k.wKey.isPressed;
            bool down = second ? k.downArrowKey.isPressed : k.sKey.isPressed;
            int horizontal = second ? Axis(k.leftArrowKey.isPressed, k.rightArrowKey.isPressed) : Axis(k.aKey.isPressed, k.dKey.isPressed);
            int toward = second ? -1 : 1;
            bool air = (second ? match.State.Rival : match.State.Player).Y > 0;
            if (punch) return air ? MoveId.P07 : crouch ? MoveId.P06 : up ? MoveId.P02 : down ? MoveId.P03 :
                horizontal == toward ? MoveId.P04 : horizontal == -toward ? MoveId.P05 : MoveId.P01;
            return air ? MoveId.K07 : crouch ? MoveId.K06 : up ? MoveId.K02 : down ? MoveId.K03 :
                horizontal == toward ? MoveId.K04 : horizontal == -toward ? MoveId.K05 : MoveId.K01;
        }

        static int Axis(bool negative, bool positive) => negative == positive ? 0 : positive ? 1 : -1;
        static DuelInput Merge(DuelInput input, MoveId? move) => move.HasValue
            ? new DuelInput(input.Horizontal, input.Crouch, input.Guard, input.JumpPressed,
                input.ChargeHeld, input.BreakthroughHeld, move) : input;

        DuelInput SparInput()
        {
            var s = match.State;
            double distance = s.Player.X - s.Rival.X;
            if (Math.Abs(distance) > 250) return new DuelInput(horizontal: distance > 0 ? 1 : -1);
            int phase = s.Frame % 180;
            if (phase < 30) return new DuelInput(guard: true);
            if (phase < 42) return new DuelInput(move: MoveId.P02);
            if (phase is >= 90 and < 102) return new DuelInput(move: MoveId.K04);
            return default;
        }

        void PresentEvents()
        {
            var events = match.Events;
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Kind == DuelEventKind.Clash)
                {
                    if (hud) { hud.left.outcome.text = hud.right.outcome.text = "同招抵消"; }
                    continue;
                }
                if (e.Kind != DuelEventKind.Hit && e.Kind != DuelEventKind.Blocked && e.Kind != DuelEventKind.GuardBroken) continue;
                var source = e.PlayerSource ? FighterId.Player : FighterId.Rival;
                var target = e.PlayerSource ? FighterId.Rival : FighterId.Player;
                var kind = e.Kind == DuelEventKind.Hit ? CombatEventKind.Hit :
                    e.Kind == DuelEventKind.Blocked ? CombatEventKind.Blocked : CombatEventKind.GuardBroken;
                var move = ToOldMove(e.Move);
                var targetFrame = e.PlayerSource ? match.State.Rival : match.State.Player;
                if (hud) hud.Impact(new Vector3((float)targetFrame.X, 1.1f, 0),
                    new CombatEvent(kind, e.Frame, match.State.RoundNumber, source, target, e.Damage, move));
            }
        }

        void Present(float dt)
        {
            var f = match.State;
            var a = ToFighter(f.Player); var b = ToFighter(f.Rival);
            one.Apply(a, b, finish); two.Apply(b, a, finish);
            if (backdrop)
            {
                stageData.SetVector("_Feet", new Vector4((float)a.X, (float)a.Y, (float)b.X, (float)b.Y));
                stageData.SetVector("_RingStrength", new Vector4(f.Player.Level, f.Rival.Level, 0, 0));
                backdrop.SetPropertyBlock(stageData);
            }
            if (hud) hud.Show(lens, ToSnapshot(f), dt, finish);
        }

        static MatchSnapshot ToSnapshot(DuelFrame f) => new MatchSnapshot(
            f.Phase == DuelPhase.Playing ? MatchPhase.Playing : f.Phase == DuelPhase.RoundEnded ? MatchPhase.RoundEnded : MatchPhase.MatchEnded,
            f.Frame, f.RoundNumber, f.RemainingFrames, ToFighter(f.Player), ToFighter(f.Rival), f.PlayerWins, f.RivalWins);

        static FighterSnapshot ToFighter(DuelFighterFrame f)
        {
            FighterStateType state = f.Action switch
            {
                FighterAction.Walk => FighterStateType.Move,
                FighterAction.Crouch or FighterAction.Prone or FighterAction.Falling or FighterAction.Rising => FighterStateType.Crouch,
                FighterAction.Jump => FighterStateType.Jump,
                FighterAction.Guard => FighterStateType.Guard,
                FighterAction.Breakthrough => FighterStateType.Breakthrough,
                FighterAction.Attack => FighterStateType.Attack,
                FighterAction.Hit => FighterStateType.HitStun,
                FighterAction.Dead => FighterStateType.Dead,
                _ => FighterStateType.Idle
            };
            int poseFrame = f.ActionFrame;
            Cd.Combat.MoveId oldMove = ToOldMove(f.Move);
            if (f.Action == FighterAction.Attack)
            {
                var spec = GamePlanV1.GetMove(f.Move).AtLevel(f.Level);
                var old = Strike.Get(oldMove);
                poseFrame = f.ActionFrame < spec.Startup
                    ? Mathf.RoundToInt(Mathf.Lerp(1, old.First, f.ActionFrame / (float)spec.Startup))
                    : f.ActionFrame < spec.Startup + spec.Active
                        ? old.First + Mathf.FloorToInt((f.ActionFrame - spec.Startup) / (float)spec.Active * (old.Last - old.First + 1))
                        : Mathf.RoundToInt(Mathf.Lerp(old.Last, old.Frames, (f.ActionFrame - spec.Startup - spec.Active) / (float)Math.Max(1, spec.Recovery)));
            }
            return new FighterSnapshot(f.X / 200.0 - 4, f.Y / 200.0, f.Facing, state,
                f.Health, f.Defense, f.Token, oldMove, poseFrame, Math.Max(0, f.Level - 1),
                breakthroughSeconds: f.ChargeProgress * 3,
                direction: f.Direction, comboHits: f.ComboHits);
        }

        static Cd.Combat.MoveId ToOldMove(Cd.Combat.PlanV1.MoveId move) => move switch
        {
            Cd.Combat.PlanV1.MoveId.P02 or Cd.Combat.PlanV1.MoveId.P03 => Cd.Combat.MoveId.Heavy,
            Cd.Combat.PlanV1.MoveId.K01 or Cd.Combat.PlanV1.MoveId.K04 or Cd.Combat.PlanV1.MoveId.K05 or Cd.Combat.PlanV1.MoveId.K06 or Cd.Combat.PlanV1.MoveId.K07 => Cd.Combat.MoveId.Kick,
            Cd.Combat.PlanV1.MoveId.K02 or Cd.Combat.PlanV1.MoveId.K03 => Cd.Combat.MoveId.Roundhouse,
            Cd.Combat.PlanV1.MoveId.R01 or Cd.Combat.PlanV1.MoveId.R02 => Cd.Combat.MoveId.Ultimate,
            _ => Cd.Combat.MoveId.Normal
        };

        void Restart(bool ignored)
        {
            match = new DuelV1Simulator(430, 1170);
            accumulator = finish = 0; paused = help = false; pendingOne = pendingTwo = null;
            sampledOne = sampledTwo = default;
            if (hud) { hud.instructions.SetActive(false); hud.Begin(cpuOpponent, ToSnapshot(match.State)); }
            Present(0);
        }
    }
}
