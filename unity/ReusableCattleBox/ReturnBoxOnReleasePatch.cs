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
        [HarmonyPatch(typeof(PlaceObjectSlot), "PlaceItem",
            new[] { typeof(EquipmentUpdateAspect), typeof(EquipmentUpdateSharedData), typeof(LookupEquipmentUpdateData) },
            new[] { ArgumentType.Ref, ArgumentType.Normal, ArgumentType.Normal })]
        [HarmonyPostfix]
        public static void AfterPlaceItem(
            in EquipmentUpdateAspect equipmentUpdateAspect,
            EquipmentUpdateSharedData equipmentUpdateSharedData,
            LookupEquipmentUpdateData equipmentUpdateLookupData)
        {
            // Only act when the placed item is a boxed cattle.
            Entity equipmentPrefab = equipmentUpdateAspect.equippedObjectCD.ValueRO.equipmentPrefab;
            if (!equipmentUpdateLookupData.cattleLookup.HasComponent(equipmentPrefab))
            {
                return;
            }

            // PlaceItem early-returns at the top when placement is not allowed
            // (invalid tile, etc.). Gating on canPlaceObject filters those
            // attempt-only calls so we do not refund without an actual release.
            if (!equipmentUpdateAspect.placementCD.ValueRO.canPlaceObject)
            {
                return;
            }

            float3 position = equipmentUpdateLookupData.localTransformLookup[equipmentUpdateAspect.entity].Position;
            DynamicBuffer<InventoryChangeBuffer> buffer =
                equipmentUpdateLookupData.inventoryUpdateBuffer[equipmentUpdateSharedData.inventoryUpdateBufferEntity];
            buffer.Add(new InventoryChangeBuffer
            {
                inventoryChangeData = Create.CreateItem(
                    equipmentUpdateAspect.entity, 0, ObjectID.CattleCage, 1, position, 0),
                playerEntity = equipmentUpdateAspect.entity
            });
        }
    }
}
