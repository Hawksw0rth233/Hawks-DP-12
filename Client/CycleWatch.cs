using System;
using System.Collections.Generic;
using EFT.InventoryLogic;
using FC = EFT.Player.FirearmController;

namespace Hawks.DP12
{
    public sealed partial class Cycle
    {
        // Only track operations started by the DP-12 patches. EFT pools operations,
        // so starting the same object again must replace its previous watch.
        static readonly List<Watch> Active = new();

        sealed class Watch
        {
            public FC.FirearmOperation Operation;
            public float Stalled;
            public int Loaded = -1;
            public bool SawReload;
        }

        static void Track(FC.FirearmOperation op)
        {
            Active.RemoveAll(w => ReferenceEquals(w.Operation, op));
            Active.Add(new Watch { Operation = op });
        }

        void LateUpdate()
        {
            if (Active.Count == 0 || UnityEngine.Time.deltaTime <= 0) return;
            for (int i = Active.Count - 1; i >= 0 && i < Active.Count; --i)
            {
                var watch = Active[i];
                var op = watch.Operation;
                try
                {
                    if (op.Controller != null && ReferenceEquals(op.Controller.CurrentOperation, op) &&
                        Match(op.Weapon) && op.Weapon.MalfState.State == Weapon.EMalfunctionState.None)
                    {
                        watch.Stalled += UnityEngine.Time.deltaTime;
                        if (op is FC.FireOperation fire && Shots.TryGetValue(fire, out var phase))
                        {
                            if (CheckShot(fire, phase, watch.Stalled)) continue;
                        }
                        else if (op is FC.ReloadInternalMagOperation reload && CheckReload(reload, watch)) continue;
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogError(ex);
                }
                Active.Remove(watch);
            }
        }

        static bool CheckShot(FC.FireOperation op, Phase phase, float elapsed)
        {
            var a = op.FirearmsAnimator;
            var animator = a.Animator;
            var state = animator.GetCurrentAnimatorStateInfo(1);
            bool firing = state.fullPathHash == animator.StringToHash(
                phase.Pump ? a.FullFireStateName : a.FullSemiFireStateName);
            // FiringBullet is at frame zero. Only replay a missed callback inside
            // the requested shot, never during a later reload or idle.
            if (firing && !op._isShotFired && elapsed < .25f && state.normalizedTime < .45f) op.OnFireEvent();
            if (op._isShotFired)
            {
                if (firing && phase.Pump && !phase.Fed && state.normalizedTime >= .65f)
                    op.OnAddAmmoInChamber();
                if ((op._secondShotPlanned && op._canQueueSecondShot) ||
                    (firing && state.normalizedTime >= .999f) ||
                    (elapsed > .1f && state.fullPathHash == animator.StringToHash(a.FullIdleStateName)))
                    op._readyToExit = true;
                if (op._readyToExit) return false;
            }
            if (elapsed < 2f) return true;

            // The inventory step reserves a shell before the shot event.
            // A cancelled shot must return that same item, never create a replacement.
            if (!op._isShotFired)
            {
                var slot = op.Weapon.Chambers[phase.Barrel];
                var shell = op._singleShotData.AmmoToFire;
                if (slot.ContainedItem == null && shell != null && shell.CurrentAddress == null)
                {
                    shell.IsUsed = false;
                    if (!slot.Add(shell, false, true).Succeeded)
                        UnityEngine.Debug.LogError("[Hawks DP12] Failed to restore reserved shell");
                }
            }
            UnityEngine.Debug.LogWarning("[Hawks DP12] Interrupted fire cycle, returning to idle");
            op._secondShotPlanned = false;
            op.Controller.IsTriggerPressed = false;
            a.SetFire(false);
            animator.Play(a.FullIdleStateName, 1, 0f);
            op.ExitOperation();
            return false;
        }

        static bool CheckReload(FC.ReloadInternalMagOperation op, Watch watch)
        {
            var a = op.FirearmsAnimator;
            var animator = a.Animator;
            var state = animator.GetCurrentAnimatorStateInfo(1);
            int loaded = op._magazine.Count + op.AmmoToLoadIntoMag;
            if (loaded != watch.Loaded)
            {
                watch.Loaded = loaded;
                watch.Stalled = 0;
            }
            bool pump = state.fullPathHash == animator.StringToHash("Hands.SA AMMO IN FIRST NO CATCH");
            watch.SawReload |= pump || state.fullPathHash == animator.StringToHash("Hands.RELOAD START") ||
                state.fullPathHash == animator.StringToHash("Hands.RELOAD IN") ||
                state.fullPathHash == animator.StringToHash("Hands.RELOAD END");
            if (pump && state.normalizedTime >= .55223882f && !op._addedAmmoToChamber &&
                Reloads.TryGetValue(op, out var phase) && phase.WaitingForPump)
            {
                op.OnAddAmmoInChamber();
                return ReferenceEquals(op.Controller.CurrentOperation, op);
            }
            bool returned = watch.SawReload && !animator.IsInTransition(1) &&
                state.fullPathHash == animator.StringToHash(a.FullIdleStateName);
            if (!returned && watch.Stalled < 5f) return true;

            // Commit only completed insertions and let EFT unlock the ammo pack.
            UnityEngine.Debug.LogWarning("[Hawks DP12] Interrupted reload, releasing ammo pack");
            Reloads.Remove(op);
            op.ReloadAborted = true;
            a.ResetReload();
            a.SetAmmoInChamber(op.Weapon.ChamberAmmoCount);
            if (!returned) animator.Play(a.FullIdleStateName, 1, 0f);
            op.SwitchToIdle();
            return false;
        }
    }
}
