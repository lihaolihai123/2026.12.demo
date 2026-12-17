using System;
using Cd.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ArenaDemo.Networking
{
    // Virtual keyboards for a two-process smoke test. No direct control over damage or the clock.
    internal sealed class CombatProbe : IDisposable
    {
        public readonly Keyboard Device = InputSystem.AddDevice<Keyboard>();
        DuelMovement.CombatFrame current;
        int roundKey, lastA, lastB, priorLevel;
        bool ended, sawFinal, finished;

        public void Dispose()
        {
            if (Device.added) InputSystem.RemoveDevice(Device);
        }

        public void QueueKeys(bool host)
        {
            var keys = new KeyboardState();
            int t = DuelMovement.Rules.RoundFrames - current.Remaining;
            if (current.Phase == MatchPhase.MatchEnded)
            {
                if (host && current.EndTicks >= 90) keys.Press(Key.R);
            }
            else if (!finished && current.Phase == MatchPhase.Playing)
            {
                if (host)
                {
                    keys.Press(Key.D);
                    if (current.Round == 1)
                    {
                        if (t is >= 60 and < 210 && (t-60)%40 < 6) keys.Press(Key.J);
                        if (t is >= 350 and < 550) keys.Press(Key.E);
                        if (t is >= 560 and < 566) keys.Press(Key.Space);
                        if (t is >= 640 and < 646) keys.Press(Key.U);
                        if (t is >= 710 and < 716) keys.Press(Key.K);
                        if (t >= 780 && (t-780)%82 < 6) keys.Press(Key.I);
                    }
                    else
                    {
                        // Leave the first exchange to P2, then try two different four-hit routes.
                        if (t is >= 210 and < 214 or >= 226 and < 230 or >= 350 and < 354) keys.Press(Key.J);
                        if (t is >= 240 and < 244 or >= 366 and < 370) keys.Press(Key.K);
                        if (t is >= 254 and < 258 || t >= 480 && (t-480)%82 < 6) keys.Press(Key.I);
                        if (t is >= 382 and < 386) keys.Press(Key.U);
                        if (t is >= 398 and < 402) keys.Press(Key.Space);
                    }
                }
                else if (current.Round == 1)
                {
                    if (t < 215) keys.Press(Key.H);
                    if (t is >= 282 and < 294) keys.Press(Key.K);
                }
                else
                {
                    if (t is >= 60 and < 65) keys.Press(Key.K);
                    if (t is >= 82 and < 87) keys.Press(Key.J);
                    if (t is >= 96 and < 101) keys.Press(Key.U);
                }
            }
            InputSystem.QueueStateEvent(Device, keys);
        }

        public void Trace(DuelMovement.CombatFrame state)
        {
            current = state;
            if (finished) return;
            if (roundKey != state.RoundKey)
            {
                roundKey = state.RoundKey;
                lastA = lastB = priorLevel = 0;
                ended = false;
                Write(sawFinal ? "rematch" : "start");
                if (sawFinal) { finished = true; return; }
            }
            if (state.FirstHit.Frame > lastA)
            {
                lastA = state.FirstHit.Frame;
                WriteHit("P1", state.FirstHit);
            }
            if (state.SecondHit.Frame > lastB)
            {
                lastB = state.SecondHit.Frame;
                WriteHit("P2", state.SecondHit);
            }
            if (priorLevel != state.First.Level)
            {
                priorLevel = state.First.Level;
                Write("power");
            }
            if (!ended && state.View().IsRoundOver && state.EndTicks > 35)
            {
                ended = true;
                sawFinal = state.Phase == MatchPhase.MatchEnded;
                Write(state.Phase.ToString());
            }
        }

        void WriteHit(string who, DuelMovement.Contact hit)
        {
            Write($"{who} {hit.Kind} {hit.Move} hit={hit.Frame} combo={hit.ComboHits} total={hit.ComboDamageUnits}");
        }

        void Write(string action)
        {
            var a = current.First;
            var b = current.Second;
            Debug.Log($"[Fight] {action} round={current.Round} score={current.Wins1}-{current.Wins2} hp={a.HpUnits},{b.HpUnits} energy={a.Energy},{b.Energy} defense={a.Defense:F0},{b.Defense:F0} level={a.Level},{b.Level} remaining={current.Remaining} stop={current.HitStop}");
        }
    }
}
