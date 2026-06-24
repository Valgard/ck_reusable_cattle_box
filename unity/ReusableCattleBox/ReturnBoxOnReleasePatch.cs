using HarmonyLib;
using PlayerEquipment;
using UnityEngine;

namespace ReusableCattleBox
{
    /// <summary>
    /// Spike: prove a postfix on PlaceObjectSlot.PlaceItem binds and fires when
    /// the player places an item. Real refund logic lands in Task 3. The
    /// overload is disambiguated by argumentTypes (see plan Task 2 Step 1).
    /// </summary>
    [HarmonyPatch]
    public static class ReturnBoxOnReleasePatch
    {
        // The target's first parameter is `in EquipmentUpdateAspect` (by-ref),
        // so argumentTypes alone won't resolve it — Harmony needs the matching
        // argumentVariations (Ref for the `in` param, Normal for the by-value
        // ones). Without this, the loader reports "Undefined target method".
        [HarmonyPatch(typeof(PlaceObjectSlot), "PlaceItem",
            new[] { typeof(EquipmentUpdateAspect), typeof(EquipmentUpdateSharedData), typeof(LookupEquipmentUpdateData) },
            new[] { ArgumentType.Ref, ArgumentType.Normal, ArgumentType.Normal })]
        [HarmonyPostfix]
        public static void AfterPlaceItem(in EquipmentUpdateAspect equipmentUpdateAspect)
        {
            Debug.Log("[ReusableCattleBox] PlaceItem postfix fired");
        }
    }
}
