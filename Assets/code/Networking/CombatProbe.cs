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
        int roundKey, lastA, lastB, priorLevel, powerAt;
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
                        // Guard damage no longer builds meter. Earn it with
                        // clean contacts before trying the 180-tick charge.
                        if (t >= 350 && current.First.Level == 0)
                        {
                            if (current.First.Token >= MatchRules.MaxEnergy) keys.Press(Key.E);
                            else if ((t - 350) % 63 < 6) keys.Press(Key.I);
                        }
                        if (current.First.Level > 0)
                        {
                            int since = t - powerAt;
                            if (since is >= 15 and < 21) keys.Press(Key.Space);
                            if (since is >= 95 and < 101) keys.Press(Key.U);
                            if (since is >= 180 and < 186) keys.Press(Key.K);
                            if (since >= 250 && (since - 250) % 63 < 6) keys.Press(Key.I);
                        }
                    }
                    else
                    {
                        // Leave the first exchange to P2, then try two different four-hit routes.
                        if (t is >= 210 and < 213 or >= 216 and < 219 or >= 350 and < 354) keys.Press(Key.J);
                        if (t is >= 221 and < 225 or >= 357 and < 361) keys.Press(Key.K);
                        if (t is >= 228 and < 232 || t >= 480 && (t-480)%82 < 6) keys.Press(Key.I);
                        if (t is >= 364 and < 368) keys.Press(Key.U);
                        if (t is >= 372 and < 376) keys.Press(Key.Space);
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
                    if (t is >= 69 and < 74) keys.Press(Key.J);
                    if (t is >= 76 and < 81) keys.Press(Key.U);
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
                lastA = lastB = powerAt = 0;
                priorLevel = state.First.Level;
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
                powerAt = DuelMovement.Rules.RoundFrames - state.Remaining;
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
            Debug.Log($"[Fight] {action} round={current.Round} score={current.Wins1}-{current.Wins2} hp={a.HpUnits},{b.HpUnits} energy={a.Token},{b.Token} defense={a.Defense:F0},{b.Defense:F0} level={a.Level},{b.Level} remaining={current.Remaining} stop={current.HitStop}");
        }
    }
}
