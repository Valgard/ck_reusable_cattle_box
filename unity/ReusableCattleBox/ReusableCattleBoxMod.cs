using PugMod;
using UnityEngine;

namespace ReusableCattleBox
{
    /// <summary>
    /// Bootstrap. Harmony patch classes are auto-discovered by the loader, so
    /// Init does no manual PatchAll. BurstDisabler is intentionally NOT called
    /// yet — PlaceItem lives in the managed PlaceObjectSlot class, so the spike
    /// (Step 4) checks whether the postfix binds without it.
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
