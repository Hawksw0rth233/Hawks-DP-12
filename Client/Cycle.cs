using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using FC = EFT.Player.FirearmController;
using Shot = EFT.Player.FirearmController.FireOperationBase.SingleShotData;

namespace Hawks.DP12
{
    [BepInPlugin("team.aminus.dp12.cycle", "Hawks DP12 cycle", "0.1.1")]
    public sealed partial class Cycle : BaseUnityPlugin
    {
        const string Id = "6d1212000000000000000001";
        static bool Match(Weapon w) => w != null && (w.TemplateId == Id || w.TemplateId == "6d1212000000000000000003") && w.Chambers.Length == 2;
        // WeaponTemplate.ShotgunDispersion is int. Use the float shot cache only
        // for this trigger event and preserve the native attachment multiplier.
        const float Pattern = 0.554f;
        static float PelletCone(float accuracyDelta) => Math.Max(0.01f, Pattern * (1f + accuracyDelta));
        static bool loggedPattern;
        sealed class Phase { public int Barrel; public bool Pump, Fed, Ejected; }
        static readonly ConditionalWeakTable<FC.FireOperation, Phase> Shots = new();
        void Awake()
        {
            var h = new Harmony("team.aminus.dp12.cycle");
            try { h.PatchAll(typeof(Cycle).Assembly); Logger.LogInfo("DP-12 twin chamber cycle ready (fast pair)"); }
            catch { h.UnpatchSelf(); throw; }
        }

        static Ammo Feed(Weapon w, Player p, int index)
        {
            var mag = w.GetCurrentMagazine();
            var slot = w.Chambers[index];
            if (slot.ContainedItem != null || mag == null || mag.Count == 0 || !mag.IsAmmoCompatible(w.Chambers)) return null;
            var move = mag.Cartridges.PopTo(p.InventoryController, slot.CreateItemAddress());
            return move.Succeeded ? move.Value.ResultItem as Ammo : null;
        }
        // Leave the donor draw parameters intact. Only skip its final eager
        // magazine transfer for healthy twin chambers.
        [HarmonyPatch(typeof(FC.SpawnOperation), "Start", new Type[] { typeof(Action) })]
        static class Draw
        {
            // EFT skips SetFireMode on single-mode weapons. The donor SPAWN
            // state needs a valid mode before it can select a charging clip.
            static bool Defer(FC.SpawnOperation op)
            {
                if (!Match(op.Weapon)) return false;
                op.FirearmsAnimator.SetFireMode(Weapon.EFireMode.semiauto, skipAnimation: true);
                return op.Weapon.MalfState.State == Weapon.EMalfunctionState.None;
            }

            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
            {
                var code = new List<CodeInstruction>(instructions);
                int start = code.FindIndex(i => i.operand is MethodInfo m && m.Name == "SetAmmoCompatible");
                int pop = code.FindIndex(i => i.operand is MethodInfo m && m.Name == "PopTo");
                if (start < 0 || pop <= start || code[code.Count - 1].opcode != OpCodes.Ret)
                    throw new InvalidOperationException("Unexpected EFT draw sequence");
                var done = generator.DefineLabel();
                code[code.Count - 1].labels.Add(done);
                code.InsertRange(start + 1, new[] {
                    new CodeInstruction(OpCodes.Ldarg_0),
                    new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Draw), nameof(Defer))),
                    new CodeInstruction(OpCodes.Brtrue,done)
                });
                return code;
            }
        }
        [HarmonyPatch(typeof(FC.SpawnOperation), "OnAddAmmoInChamber")]
        static class ChargeDraw
        {
            static bool Prefix(FC.SpawnOperation __instance)
            {
                var op = __instance;
                if (!Match(op.Weapon) || op._ammoFromMagToChamber != null ||
                    op.Weapon.MalfState.State != Weapon.EMalfunctionState.None) return true;
                if (!op._ammoCompatible || op.Controller.AmmoInChamberOnSpawn != 0 ||
                    op.Weapon.ChamberAmmoCount != 0 || op._currentMagazine != op.Weapon.GetCurrentMagazine()) return false;
                var left = Feed(op.Weapon, op.Player, 0);
                if (left == null) return false;
                var right = Feed(op.Weapon, op.Player, 1);
                op.Firearms.RemoveAllShells();
                op.Player.UpdatePhones();
                op.Firearms.SetRoundIntoWeapon(left, 0);
                if (right != null) op.Firearms.SetRoundIntoWeapon(right, 1);
                op.FirearmsAnimator.SetAmmoOnMag(op.Weapon.GetCurrentMagazineCount());
                op.FirearmsAnimator.SetAmmoInChamber(op.Weapon.ChamberAmmoCount);
                return false;
            }
        }
        // Normal DP-12 reload: fill the tube first, then charge on pump return.
        // The donor's regular nonempty tube loop remains in charge of topping off.
        sealed class TubePhase { public bool WaitingForPump; }
        static readonly ConditionalWeakTable<FC.ReloadInternalMagOperation, TubePhase> Reloads = new();

        [HarmonyPatch(typeof(FC.ReloadInternalMagOperation), "Prepare")]
        static class StartTube
        {
            static bool Prefix(FC.ReloadInternalMagOperation __instance)
            {
                var op = __instance;
                Reloads.Remove(op);
                if (!Match(op.Weapon) || op.Weapon.MalfState.State != Weapon.EMalfunctionState.None) return true;
                Track(op);
                if (op.Weapon.ChamberAmmoCount != 0) return true;
                Reloads.Add(op, new TubePhase());
                op.FirearmsAnimator.SetAmmoInChamber(0);
                op.FirearmsAnimator.SetAmmoOnMag(op._magazine.Count);
                return false;
            }
        }

        static void CloseLoop(FC.ReloadInternalMagOperation op, TubePhase phase)
        {
            if (op._magazine.Count == 0)
            {
                Reloads.Remove(op);
                op.ReloadAborted = true;
                op.SwitchToIdle();
                return;
            }
            phase.WaitingForPump = true;
            op.FirearmsAnimator.SetCanReload(false);
        }

        [HarmonyPatch(typeof(FC.ReloadInternalMagBase), "SetTriggerPressed")]
        static class StopTube
        {
            static void Postfix(FC.ReloadInternalMagBase __instance)
            {
                if (__instance is FC.ReloadInternalMagOperation op && op.ReloadAborted &&
                    Reloads.TryGetValue(op, out var phase) && !phase.WaitingForPump &&
                    op._magazine.Count > 0) CloseLoop(op, phase);
            }
        }

        [HarmonyPatch(typeof(FC.ReloadInternalMagOperation), "AddAmmoToMag")]
        static class InsertShell
        {
            static bool Prefix(FC.ReloadInternalMagOperation __instance)
            {
                var op = __instance;
                if (!Reloads.TryGetValue(op, out var phase)) return true;
                if (phase.WaitingForPump) return false;
                op.CanAbort = true;
                if (op.ReloadAborted || !op.CanReload())
                {
                    CloseLoop(op, phase);
                    return false;
                }
                var inv = op.Player.InventoryController;
                // Commit exactly this insertion. Leave AmmoToLoadIntoMag at zero
                // so the stock final Commit cannot charge the pack a second time.
                var result = op._ammoPack.LoadAmmo(inv, inv, op._magazine.Cartridges.CreateItemAddress());
                if (!result.Succeeded)
                {
                    op.ReloadAborted = true;
                    CloseLoop(op, phase);
                    return false;
                }
                result.Value.RaiseEvents(inv, CommandStatus.Begin);
                result.Value.RaiseEvents(inv, CommandStatus.Succeed);
                op.FirearmsAnimator.SetAmmoOnMag(op._magazine.Count);
                op.Player.ExecuteSkill(() => op.Player.Skills.RaidLoadedAmmoAction.Complete());
                if (op._magazine.Count >= 2 || !op.CanReload() || op.ReloadAborted)
                    CloseLoop(op, phase);
                return false;
            }
        }

        [HarmonyPatch(typeof(FC.ReloadInternalMagOperation), "OnAddAmmoInChamber")]
        static class ChargeTube
        {
            static bool Prefix(FC.ReloadInternalMagOperation __instance)
            {
                var op = __instance;
                if (!Reloads.TryGetValue(op, out var phase)) return true;
                if (!phase.WaitingForPump || op._addedAmmoToChamber) return false;
                Reloads.Remove(op);
                op._addedAmmoToChamber = true;
                var w = op.Weapon;
                if (op._magazine != w.GetCurrentMagazine() || w.ChamberAmmoCount != 0 ||
                    w.MalfState.State != Weapon.EMalfunctionState.None)
                {
                    op.ReloadAborted = true;
                    op.SwitchToIdle();
                    return false;
                }
                var first = Feed(w, op.Player, 0);
                if (first != null)
                {
                    var second = Feed(w, op.Player, 1);
                    op.Firearms.RemoveAllShells();
                    op.Firearms.SetRoundIntoWeapon(first, 0);
                    if (second != null) op.Firearms.SetRoundIntoWeapon(second, 1);
                    op.Player.ExecuteSkill(() => op.Player.Skills.WeaponChamberAction.Complete(w));
                }
                else op.ReloadAborted = true;
                op.FirearmsAnimator.SetAmmoOnMag(op._magazine.Count);
                op.FirearmsAnimator.SetAmmoInChamber(w.ChamberAmmoCount);
                if (op.ReloadAborted || !op.CanReload()) op.SwitchToIdle();
                else op.FirearmsAnimator.SetCanReload(true);
                return false;
            }
        }

        [HarmonyPatch(typeof(FC.FireOperationBase), "GetAmmoForSingleShot")]
        static class SelectAmmo
        {
            static void Postfix(FC.FireOperationBase __instance, ref Ammo ammoToFire, ref Ammo ammoToChamber)
            {
                var w = __instance.Weapon;
                if (!Match(w)) return;
                if (ammoToFire == null || ammoToFire.IsUsed) ammoToFire = w.Chambers[1].ContainedItem as Ammo;
                if (w.ChamberAmmoCount == 2) ammoToChamber = null;
            }
        }
        [HarmonyPatch(typeof(FC.FireOperationBase), "ProcessInventoryOperationsForSingleShot")]
        static class Inventory
        {
            static bool Prefix(FC.FireOperationBase __instance, Weapon.EMalfunctionState malfState, ref Shot __result)
            {
                var w = __instance.Weapon;
                if (!Match(w) || !(__instance is FC.FireOperation op)) return true;
                var phase = Shots.GetValue(op, _ => new Phase());
                phase.Barrel = w.Chambers[0].ContainedItem is Ammo first && !first.IsUsed ? 0 : 1;
                phase.Pump = w.ChamberAmmoCount == 1;
                phase.Fed = phase.Ejected = false;
                op.Controller.CurrentChamberIndex = phase.Barrel;
                if (malfState != Weapon.EMalfunctionState.None && phase.Barrel == 0) return true;
                var slot = w.Chambers[phase.Barrel];
                var ammo = slot.ContainedItem as Ammo;
                var mag = w.GetCurrentMagazine();
                var data = new Shot
                {
                    AmmoCountInChamberBeforeShot = w.ChamberAmmoCount,
                    AmmoCountInMagBeforeShot = w.GetCurrentMagazineCount(),
                    IsAmmoCompatible = mag == null || mag.IsAmmoCompatible(w.Chambers),
                    AmmoToFire = ammo
                };
                if (ammo == null || ammo.IsUsed || !slot.RemoveItem().Succeeded)
                    throw new InvalidOperationException("DP-12 chamber unavailable");
                ammo.IsUsed = true;
                data.AmmoCountInChamberAfterShot = w.ChamberAmmoCount;
                data.AmmoCountInMagAfterShot = w.GetCurrentMagazineCount();
                __result = data;
                return false;
            }
        }
        [HarmonyPatch(typeof(FC.FireOperation), "StartFireAnimation")]
        static class Animate
        {
            static bool Prefix(FC.FireOperation __instance)
            {
                if (!Match(__instance.Weapon) || __instance.Weapon.MalfState.State != Weapon.EMalfunctionState.None ||
                    !Shots.TryGetValue(__instance, out var phase)) return true;
                // Release at the actual DP-12 event, independent of the donor RPM.
                __instance._canQueueSecondShot = !phase.Pump;
                __instance._singleFireCooldownTime = 0f;
                Track(__instance);
                var a = __instance.FirearmsAnimator;
                a.Animator.Play(phase.Pump ? a.FullFireStateName : a.FullSemiFireStateName, 1, 0f);
                return false;
            }
        }
        [HarmonyPatch(typeof(FC.FireOperation), "OnFireEvent")]
        static class Fire
        {
            static bool Prefix(FC.FireOperation __instance)
            {
                var op = __instance;
                if (!Match(op.Weapon) || !Shots.TryGetValue(op, out var phase)) return true;
                if (op._isShotFired) return false;
                op._isShotFired = true;
                var ammo = op._singleShotData.AmmoToFire;
                if (ammo.ProjectileCount > 1)
                {
                    var controller = op.Controller;
                    float previous = controller.float_4;
                    float cone = PelletCone(op.Weapon.CenterOfImpactDelta);
                    try
                    {
                        controller.float_4 = cone;
                        op.MakeShot(ammo, phase.Barrel);
                    }
                    finally
                    {
                        controller.float_4 = previous;
                    }
                    if (!loggedPattern)
                    {
                        loggedPattern = true;
                        UnityEngine.Debug.Log($"[Hawks DP12] pellets={ammo.ProjectileCount} previous={previous:F4} requested={cone:F4} actual={ammo.buckshotDispersion:F4}");
                    }
                }
                else op.MakeShot(ammo, phase.Barrel);
                op.Firearms.MoveAmmoFromChamberToShellPort(true, phase.Barrel);
                op.Controller.IsTriggerPressed = false;
                op.FirearmsAnimator.SetFire(false);
                if (op.Weapon.MalfState.State != Weapon.EMalfunctionState.None)
                {
                    op.Player.InventoryController.ExamineMalfunction(op.Weapon, true);
                    op.SwitchToMalfunction();
                }
                if (op.Controller.CanShowFastWeaponSwitchAbilityNotification())
                    op.Player.InventoryController.ProcessFastWeaponSwitchAvailability();
                return false;
            }
        }
        [HarmonyPatch(typeof(FC.FireOperation), "RemoveAmmoFromChamber")]
        static class Retain
        {
            static bool Prefix(FC.FireOperation __instance)
            {
                if (!Match(__instance.Weapon) || __instance.Weapon.MalfState.State != Weapon.EMalfunctionState.None || !Shots.TryGetValue(__instance, out var phase)) return true;
                __instance.FirearmsAnimator.SetAmmoInChamber(__instance.Weapon.ChamberAmmoCount);
                return false;
            }
        }
        [HarmonyPatch(typeof(FC.FireOperation), "OnShellEjectEvent")]
        static class Eject
        {
            static bool Prefix(FC.FireOperation __instance)
            {
                if (!Match(__instance.Weapon) || !Shots.TryGetValue(__instance, out var phase)) return true;
                if (phase.Pump && __instance._isShotFired && !phase.Ejected)
                {
                    phase.Ejected = true;
                    __instance.Firearms.StartSpawnAllShells(__instance.Player.Velocity * .66f);
                }
                return false;
            }
        }
        [HarmonyPatch(typeof(FC.FireOperation), "OnAddAmmoInChamber")]
        static class ShowRight
        {
            static bool Prefix(FC.FireOperation __instance)
            {
                var op = __instance;
                var w = op.Weapon;
                if (!Match(w) || w.MalfState.State != Weapon.EMalfunctionState.None ||
                    !Shots.TryGetValue(op, out var phase)) return true;
                if (!phase.Pump || phase.Fed || !op._isShotFired || w.ChamberAmmoCount != 0) return false;
                phase.Fed = true;
                if (!phase.Ejected) op.OnShellEjectEvent();
                var left = Feed(w, op.Player, 0);
                if (left != null)
                {
                    Feed(w, op.Player, 1);
                    op.UncheckOnShot();
                    // FIRE: feed at pump home (frame 13/20). Accept a fresh
                    // click until stock Update exits, never synthesize a press.
                    op._canQueueSecondShot = true;
                }
                op._singleShotData.AmmoWillBeLoadedToChamber = left;
                op._singleShotData.AmmoCountInChamberAfterShot = w.ChamberAmmoCount;
                op._singleShotData.AmmoCountInMagAfterShot = w.GetCurrentMagazineCount();
                return true;
            }
            static void Postfix(FC.FireOperation __instance)
            {
                if (Match(__instance.Weapon) && __instance.Weapon.Chambers[1].ContainedItem is Ammo a &&
                    !__instance.Firearms.HasPatronInWeapon(1)) __instance.Firearms.SetRoundIntoWeapon(a, 1);
            }
        }
    }
}
