using ModSettingsMenu.Settings;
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

        public void Init()
        {
            ModSettings.Section(this)
                .Toggle(out var en, "enabled", true)
                .Build();
            ModConfig.Instance.Bind(en);
            Debug.Log($"[ReusableCattleBox] Init - enabled={ModConfig.Instance.enabled}");
        }

        public void ModObjectLoaded(Object obj) { }
        public void Shutdown() { }
        public void Update() { }
    }
}
