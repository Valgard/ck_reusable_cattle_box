using PugMod;
using UnityEngine;

namespace ReusableCattleBox
{
    /// <summary>
    /// Bootstrap. Harmony patch classes are auto-discovered by the loader, so
    /// Init does no manual PatchAll. No BurstDisabler is needed — the patch
    /// target PlaceObjectSlot.PlaceItem is a managed method, so the postfix
    /// binds directly.
    /// </summary>
    public class ReusableCattleBoxMod : IMod
    {
        public void EarlyInit() { }
        public void Init() { Debug.Log("[ReusableCattleBox] Init"); }
        public void ModObjectLoaded(Object obj) { }
        public void Shutdown() { }
        public void Update() { }
    }
}
