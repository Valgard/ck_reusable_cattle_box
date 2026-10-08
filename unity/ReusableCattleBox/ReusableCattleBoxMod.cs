using ModSettingsMenu.Settings;
using PlayerEquipment;
using PugMod;
using Unity.Entities;
using UnityEngine;

namespace ReusableCattleBox
{
    /// <summary>
    /// Bootstrap. Harmony patch classes are auto-discovered by the loader, so
    /// Init does no manual PatchAll — but it does have to un-Burst
    /// EquipmentUpdateSystem, without which ReturnBoxOnReleasePatch binds and
    /// never fires. The comments on those two calls carry the reasoning.
    /// </summary>
    public class ReusableCattleBoxMod : IMod
    {
        public void EarlyInit() { }

        public void Init()
        {
            // Line numbers below are the CLIENT decompile of Pug.Other from CK 1.3.0.2-182b. The
            // server decompile numbers the same code differently (that call site is :433198 there),
            // and a game update shifts both — so when a number stops matching, grep the symbol name
            // beside it rather than assuming the claim rotted.
            //
            // ReturnBoxOnReleasePatch targets PlaceObjectSlot.PlaceItem, declared at :321986. It is
            // private static with exactly one call site, :321982, inside PlaceObjectSlot
            // .UpdateEquipment (declared :321960) — and that method in turn has exactly one call
            // site, :437886, inside the nested UpdateJob of EquipmentUpdateSystem (job declared
            // :437757, system :437752). Both carry [BurstCompile], so the job executes native code
            // in which the IL patch does not exist: the postfix binds cleanly and never runs.
            // Un-Bursting is what makes it live.
            //
            // It must be the AndJobs variant, and the reason is mechanical rather than a matter of
            // thoroughness. The bypass is a *window*: DisableBurstForSystemPatch brackets
            // WorldUnmanagedImpl.UpdateSystem and flips BurstCompiler.Options.EnableBurstCompilation
            // off for the duration of this system's update. But OnUpdate (declared :438556) only
            // *schedules* the job: `state.Dependency = __ScheduleViaJobChunkExtension_0(…)` at
            // :438561, and that helper resolves to `.Schedule(ref job, query, dependency)` at
            // :438664 — Schedule, not .Run(). So the job body executes after the window has closed
            // and Burst is back on. For an unmanaged ISystem like this one the plain
            // DisableBurstForSystem adds no Harmony patch whatsoever (it still registers the type
            // and flips the SystemBaseRegistry flag, which is what un-Bursts the OnUpdate shell —
            // enough when the target is that shell, useless when it is the job); AndJobs adds
            // exactly one thing, a postfix on OnUpdate calling state.Dependency.Complete(), which
            // drags that execution back inside the window.
            //
            // The test for any future system is therefore about the *patch target*, not about what
            // OnUpdate schedules: does the target execute during the OnUpdate call, or only later,
            // out of a scheduled job? Patching OnUpdate itself always falls in the first group and
            // needs only the plain call — which is what the siblings DisableDurability,
            // FasterTalents and FasterPetTalents do, even though all three of their systems assign
            // state.Dependency from a Schedule() exactly like this one does. That is the trap: the
            // Schedule line explains why the second case fails, but it is not the test. This mod
            // patches into the job body, so it is the second case. Consistent with AutoRailBridges'
            // in-game finding on this very system (2026-08-08: no hook fired with the plain call).
            BurstDisabler.DisableBurstForSystemAndJobs<EquipmentUpdateSystem>();

            // ...and that registration only reaches worlds BurstDisabler.AddWorld has already seen.
            // Its sole caller is ECSManager.StartEcs, which snapshots whatever is registered at that
            // moment, and through 1.2 a dedicated server ran IMod.Init() *after* StartEcs — so without
            // this pass the snapshot was empty there, the job stayed Bursted, and the refund silently
            // never happened on a dedicated server while working fine in singleplayer. requiredOn: 3
            // makes that a real case for this mod. A fresh 1.3.0.5 server (one start, 2026-10-08) ran
            // Init() before the conversion callback that arms the worlds, and since 1.3 that callback
            // calls ResetWorlds() before its own AddWorld loop, so there this pass is wiped and the
            // worlds are re-armed by the game. It stays because the SDK promises no ordering and the
            // mod is still tagged for 1.2. Harmless on the client, but not because the registry is a
            // set: AddWorld only inserts a handle for a world that contains the system, and at Init()
            // time World.All holds leftover conversion worlds, not the ones StartEcs later arms.
            // EarlyInit is not an alternative: DisableBurstForSystemInternal — which both variants
            // funnel into — calls TypeManager.IsSystemType as its very first statement, and
            // TypeManager is not initialised that early, so it throws NullReferenceException.
            //
            // Do not read the loader's "BurstDisabler: Patched OnUpdate on EquipmentUpdateSystem for
            // job burst disabling" line as proof that any of this took effect. It is emitted where
            // the dependency postfix is applied — by the call above — and says nothing about whether
            // AddWorld ever ran, yet AddWorld is what fills SystemHandlesToDisableBurstFor, the set
            // the window's prefix actually tests. So that line appears verbatim on a dedicated
            // server whose bypass is dead. This mod's whole failure history is "the log looked
            // perfect"; do not let it happen through the one diagnostic that looks like a check.
            //
            // AddWorld has three silent no-op paths — an empty type registry, a world without the
            // system, and no worlds at all — and logs on none of them, so count what this pass
            // actually reached. The GetExistingSystem(Type) overload is the constraint-free one; the
            // generic GetExistingSystem<T>() requires ComponentSystemBase and will not take an
            // ISystem struct.
            int worlds = 0;
            int armed = 0;
            foreach (var world in World.All)
            {
                BurstDisabler.AddWorld(world);
                worlds++;
                if (world.GetExistingSystem(typeof(EquipmentUpdateSystem)) != SystemHandle.Null)
                    armed++;
            }

            ModSettings.Section(this).Toggle(out var en, "enabled", true).Build();
            ModConfig.Instance.Bind(en);

            // Report the count, do NOT judge it — no unhealthy state is observable here, and an
            // earlier revision of this line shipped a warning that said so anyway. Measured on a
            // 1.2.1.5 client and again on 1.3.0.2: "0/6". Init runs while six leftover authoring-conversion worlds are
            // alive and ECSManager has not yet built ServerWorld/ClientWorld0; it does that after
            // every mod's Init and arms them itself, by which point this mod's type is registered.
            // So armed == 0 means "client ordering, the loader will arm it", armed >= 1 means "a world
            // carrying the system already existed at Init()" — both healthy. The count cannot tell who
            // armed that world: on a 1.2.1.5 dedicated server (1/12) this pass was the only thing that
            // did; on a 1.3.0.5 one (also 1/12) the game's own ResetWorlds + AddWorld overwrites it.
            // The proof that the whole chain works is not here; it is the refund line in
            // ReturnBoxOnReleasePatch.
            Debug.Log($"[ReusableCattleBox] Init - enabled={ModConfig.Instance.enabled}, burst bypass armed by this pass in {armed}/{worlds} live world(s)");
        }

        public void ModObjectLoaded(Object obj) { }

        public void Shutdown() { }

        public void Update() { }
    }
}
