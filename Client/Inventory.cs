using System.Linq;
using System.Collections.Generic;
using System.Reflection.Emit;
using System;
using Diz.LanguageExtensions;
using Comfort.Common;
using EFT;
using EFT.UI;
using System.Threading.Tasks;
using EFT.InventoryLogic;
using EFT.InventoryLogic.Operations;
using EFT.UI.DragAndDrop;
using HarmonyLib;

namespace Hawks.DP12
{
    public sealed partial class Cycle
    {
        // Preserve the native Apply checks. Only fall through to EFT's existing
        // internal-magazine branch when both DP-12 chambers contain live rounds.
        [HarmonyPatch(typeof(Weapon), nameof(Weapon.Apply), new[] { typeof(ItemController), typeof(Item), typeof(int), typeof(bool) })]
        static class TubeAcceptance
        {
            static bool ChambersOnly(Weapon gun)
            {
                if (!gun.IsMultiBarrel) return false;
                if (!Match(gun) || gun.ChamberAmmoCount != 2) return true;
                var tube = gun.GetCurrentMagazine();
                return tube == null || tube.Count >= tube.MaxCount;
            }

            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var code = instructions.ToList();
                var getter = AccessTools.PropertyGetter(typeof(Weapon), nameof(Weapon.IsMultiBarrel));
                var sites = code.Where(i => i.Calls(getter)).ToList();
                if (sites.Count != 1) throw new InvalidOperationException("Unexpected DP-12 drop validation site");
                sites[0].opcode = OpCodes.Call;
                sites[0].operand = AccessTools.Method(typeof(TubeAcceptance), nameof(ChambersOnly));
                return code;
            }
        }

        static int LooseAndLoaded(InventoryController owner, HashSet<string> kinds)
        {
            int Count(CompoundItem root) => root == null ? 0 : root.GetAllItems()
                .OfType<Ammo>().Where(a => !a.IsUsed && kinds.Contains(a.TemplateId)).Sum(a => a.StackObjectsCount);
            return Count(owner.Inventory.Equipment) + Count(owner.Inventory.Stash);
        }

        // Keep the original busy/permission checks. Only correct the empty-tube verdict.
        [HarmonyPatch(typeof(ItemContextInteractionsSwitcher), nameof(ItemContextInteractionsSwitcher.IsInteractive))]
        static class ChamberOnly
        {
            static void Postfix(ItemContextInteractionsSwitcher __instance, EItemInfoButton button, ref IResult __result)
            {
                if (button != EItemInfoButton.UnloadAmmo || __result == null || !__result.Failed ||
                    __result.Error?.ToString() != "InventoryError/You can't unload from this item") return;
                var gun = __instance.Weapon;
                if (Match(gun) && gun.ChamberAmmoCount > 0 && !__instance.PlayerBusy)
                    __result = SuccessfulResult.New;
            }
        }

        // Take over only the DP-12 command, before UIFixes schedules its single-slot follow-up.
        [HarmonyPatch(typeof(EFT.UI.BaseItemContextInteractions), "UnloadAmmo")]
        static class UnloadPair
        {
            static readonly System.Collections.Generic.Dictionary<Weapon, Task> Pending = new();
            static readonly AccessTools.FieldRef<EFT.UI.ItemUiContext, InventoryController> Controller =
                AccessTools.FieldRefAccess<EFT.UI.ItemUiContext, InventoryController>("_inventoryController");

            static bool Prefix(EFT.UI.BaseItemContextInteractions __instance, ref Task __result)
            {
                if (!(__instance.ItemContext.Item is Weapon gun) || !Match(gun)) return true;
                var inventory = Controller(__instance.ItemUiContext);
                if (inventory == null) return true;
                var blocked = __instance.ItemContext.ViewType == EItemViewType.InventoryDuringMatching;
                __instance._onCloseAction?.Invoke();
                if (Pending.TryGetValue(gun, out var active)) { __result = active; return false; }
                var completion = new TaskCompletionSource<bool>();
                Pending.Add(gun, completion.Task);
                __result = completion.Task;
                _ = Run(__instance, inventory, gun, blocked, completion);
                return false;
            }

            static async Task Run(EFT.UI.BaseItemContextInteractions menu, InventoryController inventory,
                Weapon gun, bool blocked, TaskCompletionSource<bool> completion)
            {
                try
                {
                    var tube = gun.GetCurrentMagazine();
                    var kinds = new HashSet<string>(gun.GetAllItems().OfType<Ammo>().Where(a => !a.IsUsed).Select(a => (string)a.TemplateId));
                    int before = LooseAndLoaded(inventory, kinds);
                    int start = gun.ChamberAmmoCount + (tube?.Count ?? 0);
                    try
                    {
                        // Drain the second chamber first; no single-chamber follow-up
                        // is scheduled by ItemUiContext while the tube is being emptied.
                        for (int i = gun.Chambers.Length - 1; i >= 0; --i)
                        {
                            var chamber = gun.Chambers[i];
                            if (!(chamber.ContainedItem is Ammo round) || round.IsUsed) continue;
                            await UnloadOne(chamber, inventory, blocked);
                            if (chamber.ContainedItem != null)
                            {
                                EFT.Communications.NotificationManager.DisplayWarningNotification("DP-12: chamber unload stopped");
                                return;
                            }
                        }
                        if (tube != null && tube.Count > 0 && gun.GetCurrentMagazine() == tube)
                        {
                            var moved = await inventory.UnloadMagazine(tube, blocked);
                            if (moved.Failed)
                                EFT.Communications.NotificationManager.DisplayWarningNotification(moved.Error.ToString());
                        }
                    }
                    finally
                    {
                        int after = LooseAndLoaded(inventory, kinds);
                        int left = gun.ChamberAmmoCount + (tube?.Count ?? 0);
                        UnityEngine.Debug.Log($"[Hawks DP12] unload gun {start}->{left}, equipment+stash {before}->{after}");
                        if (before != after || left != 0)
                            UnityEngine.Debug.LogWarning("[Hawks DP12] incomplete unload or inventory count changed");
                    }
                }
                catch (Exception error) { completion.TrySetException(error); }
                finally
                {
                    Pending.Remove(gun);
                    try { menu.RequestRedrawForItem(); }
                    catch (Exception error) { completion.TrySetException(error); }
                    completion.TrySetResult(true);
                }
            }

            static readonly Func<Slot, InventoryController, bool, Task> UnloadOne = Resolve();
            static Func<Slot, InventoryController, bool, Task> Resolve()
            {
                var type = Type.GetType("UIFixes.BarrelOnlyPatches+UnloadAmmoPatch, Tyfon.UIFixes", false);
                var method = type?.GetMethod("UnloadChamber", new[] { typeof(Slot), typeof(InventoryController), typeof(bool) });
                if (method == null || !method.IsStatic || method.ReturnType != typeof(Task)) return Native;
                return (Func<Slot, InventoryController, bool, Task>)Delegate.CreateDelegate(
                    typeof(Func<Slot, InventoryController, bool, Task>), method);
            }

            static async Task Native(Slot slot, InventoryController controller, bool blocked)
            {
                var targets = new System.Collections.Generic.List<CompoundItem>();
                if (!blocked) targets.Add(controller.Inventory.Equipment);
                if (controller.Inventory.Stash != null) targets.Add(controller.Inventory.Stash);
                var op = ItemManipulator.QuickFindAppropriatePlace(slot.ContainedItem, controller, targets,
                    (ItemManipulator.EMoveItemOrder)15, simulate: true);
                if (op.Succeeded) await controller.TryRunNetworkTransaction(op);
            }
        }
        // A completely full tube would bypass LoadWeaponWithAmmo in the stash grid.
        [HarmonyPatch(typeof(GridView), nameof(GridView.AcceptItem))]
        static class FullTubeDrop
        {
            static bool Prefix(GridView __instance, DragItemContext itemContext, ItemContext targetItemContext,
                ItemController ____itemController, ref Task __result)
            {
                if (!(itemContext.Item is Ammo ammo) || !(__instance.GetTargetItem(targetItemContext) is Weapon gun)
                    || !Match(gun) || gun.FreeChamberSlotsCount == 0 ||
                    ____itemController is Player.PlayerInventoryController) return true;
                var tube = gun.GetCurrentMagazine();
                if (tube != null && tube.Count < tube.MaxCount) return true;
                __result = LoadPair.Load(____itemController, gun, ammo, 0);
                return false;
            }
        }

        // The in-hand reload override keeps its animation events. This is the inventory path.
        [HarmonyPatch(typeof(ItemController), nameof(ItemController.LoadWeaponWithAmmo))]
        static class LoadPair
        {
            static bool Prefix(ItemController __instance, Weapon weapon, Ammo ammo,
                int ammoCount, ref Task<IResult> __result)
            {
                if (!Match(weapon) || ammo == null || ammoCount <= 0 ||
                    weapon.GetCurrentMagazine() == null) return true;
                __result = Load(__instance, weapon, ammo, ammoCount);
                return false;
            }

            internal static async Task<IResult> Load(ItemController inventory, Weapon gun, Ammo ammo, int tubeLimit)
            {
                var tube = gun.GetCurrentMagazine();
                int remaining = ammo.StackObjectsCount;
                int start = remaining;
                int prior = gun.ChamberAmmoCount + (tube?.Count ?? 0);
                IResult result = null;
                for (int i = 0; i < gun.Chambers.Length && remaining > 0; ++i)
                {
                    if (gun.Chambers[i].ContainedItem != null) continue;
                    int before = gun.ChamberAmmoCount;
                    if (!gun.Chambers[i].CanAccept(ammo)) return result ?? new FailedResult("DP-12: incompatible ammo");
                    var target = gun.Chambers[i].CreateItemAddress();
                    OperationResult move;
                    if (ammo.StackObjectsCount == 1)
                        move = ItemManipulator.Move(ammo, target, inventory, simulate: true);
                    else
                        move = ItemManipulator.SplitMax(ammo, 1, target, inventory, inventory, simulate: true);
                    if (!move.Succeeded || move.Value is IMagOperationResult)
                        return result ?? new FailedResult("DP-12: chamber unavailable");
                    result = await inventory.TryRunNetworkTransaction(move);
                    if (!result.Succeed) return result;
                    if (gun.ChamberAmmoCount != before + 1 || gun.Chambers[i].ContainedItem == null)
                        return new FailedResult("DP-12: chamber transfer not confirmed");
                    remaining = Math.Min(remaining - 1, ammo.StackObjectsCount);
                }
                int needed = tube == null ? 0 : Math.Min(remaining, tube.MaxCount - tube.Count);
                if (inventory is Player.PlayerInventoryController)
                    needed = Math.Min(needed, tubeLimit);
                while (needed > 0 && gun.GetCurrentMagazine() == tube)
                {
                    int before = tube.Count;
                    if (inventory is Player.PlayerInventoryController)
                        return await inventory.LoadMagazine(ammo, tube, needed, ignoreRestrictions: true);
                    var transfer = tube.ApplyWithoutRestrictions(inventory, ammo, needed, simulate: true);
                    if (!transfer.Succeeded) return transfer.ToResult();
                    result = await inventory.TryRunNetworkTransaction(transfer);
                    if (!result.Succeed) return result;
                    int moved = tube.Count - before;
                    if (moved <= 0 || moved > needed)
                        return new FailedResult("DP-12: tube transfer not confirmed");
                    remaining -= moved;
                    needed -= moved;
                    if (remaining > 0 && ammo.StackObjectsCount != remaining)
                        return new FailedResult("DP-12: ammo stack changed during transfer");
                }
                int now = gun.ChamberAmmoCount + (tube?.Count ?? 0);
                UnityEngine.Debug.Log($"[Hawks DP12] load stack {start}->{remaining}, gun {prior}->{now}");
                if (now - prior != start - remaining || needed != 0)
                    return new FailedResult("DP-12: incomplete ammo transfer");
                return result ?? new FailedResult("DP-12: no space");
            }
        }
    }
}
