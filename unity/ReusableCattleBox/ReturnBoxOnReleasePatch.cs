using HarmonyLib;
using Inventory;
using PlayerEquipment;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace ReusableCattleBox
{
    /// <summary>
    /// Returns one empty Cattle Transport Box (ObjectID.CattleCage) to the
    /// player's inventory when a boxed animal is released by placing it back
    /// into the world. The vanilla placement consumes the cattle creature item;
    /// this postfix additively gives the box back — the original consume is left
    /// untouched.
    ///
    /// The target PlaceObjectSlot.PlaceItem is reached only from the Burst-
    /// compiled job of EquipmentUpdateSystem, so this postfix binds but does not
    /// fire unless ReusableCattleBoxMod.Init un-Bursts that system first — the
    /// reasoning is on those calls.
    ///
    /// Two things the [HarmonyPatch] attribute below needs, both easy to lose in
    /// a refactor. PlaceItem's first parameter is `in EquipmentUpdateAspect`
    /// (by-ref), so it takes argumentVariations [Ref, Normal, Normal] to resolve
    /// — without them the loader reports "Undefined target method". And the
    /// typeof(PlaceObjectSlot) is doing real work: BucketSlot and PaintToolSlot
    /// each declare their own private static PlaceItem with a byte-identical
    /// signature, so name and parameters alone do not identify a method. Note
    /// that dropping the type does not report an ambiguity — AccessTools returns
    /// null for a null declaringType and Harmony raises the very same "Undefined
    /// target method" as a missing argumentVariations, so the two mistakes are
    /// easy to confuse from the log alone.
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

            // The one line that turns this mod's failure mode from invisible into obvious. 1.1.0
            // was inert for five weeks precisely because a refund that never happens looks exactly
            // like a release that was not a cattle release; the only way to tell them apart was to
            // watch the inventory. Cheap to leave in: releasing a boxed animal is a rare, deliberate
            // action, not a per-frame one.
            //
            // Do NOT read the line count as a refund count. A server logs exactly one per release,
            // and that is the authoritative add. A client logs several, because NetCode re-predicts
            // the tick from the last confirmed snapshot and this gate ("timer started THIS tick")
            // is true on every replay of it — so the count follows latency, not behaviour. Measured
            // 2026-08-22: host 2 per release, and 2 per release again on a client attached to a
            // dedicated server that logged 1 — which also shows the count is not "predicted plus
            // server pass", since that client had no local ServerWorld at all. One box is correct
            // however many lines appear.
            Debug.Log($"[ReusableCattleBox] Refunded one CattleCage at ({position.x:F0}, {position.z:F0}).");
        }
    }
}
