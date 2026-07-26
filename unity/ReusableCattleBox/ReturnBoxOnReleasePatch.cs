using HarmonyLib;
using Inventory;
using PlayerEquipment;
using Unity.Entities;
using Unity.Mathematics;

namespace ReusableCattleBox
{
    /// <summary>
    /// Returns one empty Cattle Transport Box (ObjectID.CattleCage) to the
    /// player's inventory when a boxed animal is released by placing it back
    /// into the world. The vanilla placement consumes the cattle creature item;
    /// this postfix additively gives the box back — the original consume is left
    /// untouched.
    ///
    /// The target PlaceObjectSlot.PlaceItem is a managed method (binds without
    /// BurstDisabler). Its first parameter is `in EquipmentUpdateAspect`
    /// (by-ref), so the patch needs argumentVariations [Ref, Normal, Normal] to
    /// resolve — without it the loader reports "Undefined target method".
    ///
    /// The inventory add goes through the same InventoryChangeBuffer the vanilla
    /// consume uses, so the host's predicted + server passes reconcile to a
    /// single net item (matching how the vanilla consume nets one).
    /// </summary>
    [HarmonyPatch]
    public static class ReturnBoxOnReleasePatch
    {
        // A timer started THIS tick reads ~0s elapsed; any earlier tick is at
        // least one tick (~16 ms at 60 Hz). This threshold sits far below one
        // tick, so it matches only a placement committed in this very call.
        private const float StartedThisTickThreshold = 0.0001f;

        [HarmonyPatch(
            typeof(PlaceObjectSlot),
            "PlaceItem",
            new[] { typeof(EquipmentUpdateAspect), typeof(EquipmentUpdateSharedData), typeof(LookupEquipmentUpdateData) },
            new[] { ArgumentType.Ref, ArgumentType.Normal, ArgumentType.Normal }
        )]
        [HarmonyPostfix]
        public static void AfterPlaceItem(
            in EquipmentUpdateAspect equipmentUpdateAspect,
            EquipmentUpdateSharedData equipmentUpdateSharedData,
            LookupEquipmentUpdateData equipmentUpdateLookupData
        )
        {
            if (!ModConfig.Instance.enabled)
                return;

            // Only act when the placed item is a boxed cattle.
            Entity equipmentPrefab = equipmentUpdateAspect.equippedObjectCD.ValueRO.equipmentPrefab;
            if (!equipmentUpdateLookupData.cattleLookup.HasComponent(equipmentPrefab))
            {
                return;
            }

            // PlaceItem has several early-returns BEFORE it commits a placement
            // (canPlaceObject, CanPlaceItem collision check, and the "same tile
            // within 1s" cooldown guard). A postfix fires after all of them, so
            // gating on any single one leaks spurious refunds. Instead, key off
            // the one signal reached only on a committed placement: PlaceItem
            // calls timeSincePlaced.Start(currentTick) just past those guards
            // (for non-critter placeables, which includes cattle). So "the timer
            // was (re)started THIS tick" == "a placement committed this call".
            // The cooldown guard returns before that Start, leaving an older,
            // non-zero elapsed — which this check rejects.
            var placement = equipmentUpdateAspect.placementCD.ValueRO;
            if (
                !placement.timeSincePlaced.isRunning
                || placement.timeSincePlaced.GetElapsedSeconds(equipmentUpdateSharedData.currentTick, equipmentUpdateSharedData.tickRate)
                    >= StartedThisTickThreshold
            )
            {
                return;
            }

            float3 position = equipmentUpdateLookupData.localTransformLookup[equipmentUpdateAspect.entity].Position;
            DynamicBuffer<InventoryChangeBuffer> buffer = equipmentUpdateLookupData.inventoryUpdateBuffer[
                equipmentUpdateSharedData.inventoryUpdateBufferEntity
            ];
            buffer.Add(
                new InventoryChangeBuffer
                {
                    // index 0 = start the free-slot search at slot 0; CreateObject
                    // walks from there and falls back to dropping at `position` if
                    // the inventory is full. (The brief's tentative -1 was not a
                    // valid free-slot sentinel here; 0 is, verified in-game.)
                    inventoryChangeData = Create.CreateItem(equipmentUpdateAspect.entity, 0, ObjectID.CattleCage, 1, position, 0),
                    playerEntity = equipmentUpdateAspect.entity,
                }
            );
        }
    }
}
